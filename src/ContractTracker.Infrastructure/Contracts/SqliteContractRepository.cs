using ContractTracker.Infrastructure.Localization;
using System.Globalization;
using ContractTracker.Application.Contracts;
using ContractTracker.Domain.Contracts;
using ContractTracker.Domain.Costs;
using ContractTracker.Infrastructure.Workspaces;
using Microsoft.Data.Sqlite;

namespace ContractTracker.Infrastructure.Contracts;

/// <summary>
/// Speichert Verträge und Badges im verschlüsselten Arbeitsbereich. Beide teilen eine
/// Verbindung und deshalb eine Sperre. Datumswerte stehen als
/// ISO-8601-Text, Beträge als kulturunabhängiger Dezimaltext und Aufzählungen als Namen in
/// der Datenbank, damit gespeicherte Werte nicht von Sprache oder Reihenfolge abhängen.
/// </summary>
internal sealed class SqliteContractRepository : IContractRepository, ICategoryRepository
{
    private const string TargetType = ChangeLogWriter.ContractTarget;

    // Das Änderungsprotokoll speichert Feldnamen und Werte stets deutsch; übersetzt wird
    // erst bei der Anzeige. So bleibt die Historie unabhängig von der gewählten Sprache.
    private static readonly System.Globalization.CultureInfo LogCulture = ContractTracker.Domain.Localization.TextCulture.German;
    private const string DateFormat = "yyyy-MM-dd";

    private readonly SqliteConnection _connection;
    private readonly TimeProvider _timeProvider;
    private readonly string _computerName;
    private readonly SqliteGate _gate;

    public SqliteContractRepository(
        SqliteConnection connection,
        SqliteGate gate,
        TimeProvider timeProvider,
        string computerName)
    {
        _connection = connection;
        _gate = gate;
        _timeProvider = timeProvider;
        _computerName = computerName;
    }

    public async Task<IReadOnlyList<Contract>> ListAsync(CancellationToken cancellationToken = default)
    {
        return await RunAsync(async () =>
        {
            var contracts = await ReadContractsAsync(null, null, cancellationToken);
            return (IReadOnlyList<Contract>)contracts;
        });
    }

    public async Task<Contract?> GetAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return await RunAsync(async () =>
        {
            var contracts = await ReadContractsAsync(id, null, cancellationToken);
            return contracts.SingleOrDefault();
        });
    }

    public async Task SaveAsync(Contract contract, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(contract);

        var errors = contract.Validate();
        if (errors.Count > 0)
        {
            throw new ContractValidationException(errors);
        }

        _gate.EnsureWritable();
        await RunAsync(async () =>
        {
            var nowUtc = _timeProvider.GetUtcNow().ToString("O", CultureInfo.InvariantCulture);
            await using var transaction = (SqliteTransaction)await _connection.BeginTransactionAsync(cancellationToken);

            var existing = (await ReadContractsAsync(contract.Id, transaction, cancellationToken)).SingleOrDefault();
            var partnerId = await GetOrCreatePartnerAsync(contract.PartnerName.Trim(), nowUtc, transaction, cancellationToken);

            if (existing is null)
            {
                await InsertContractAsync(contract, partnerId, nowUtc, transaction, cancellationToken);
                await WriteChangeLogAsync(contract.Id, nowUtc, "Erstellt", null, null, null, null, transaction, cancellationToken);
            }
            else
            {
                await UpdateContractAsync(contract, partnerId, nowUtc, transaction, cancellationToken);
                foreach (var change in DescribeChanges(existing, contract))
                {
                    await WriteChangeLogAsync(
                        contract.Id,
                        nowUtc,
                        "Geändert",
                        change.Field,
                        change.OldValue,
                        change.NewValue,
                        change.Reason,
                        transaction,
                        cancellationToken);
                }
            }

            await ReplaceCostItemsAsync(contract, transaction, cancellationToken);
            await ReplaceContractCategoriesAsync(contract, transaction, cancellationToken);
            await ReplaceWarrantyEntriesAsync(contract, transaction, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return true;
        });
    }

    public async Task<IReadOnlyList<ChangeLogEntry>> GetChangeLogAsync(
        Guid contractId,
        CancellationToken cancellationToken = default)
    {
        return await RunAsync(async () =>
        {
            await using var command = _connection.CreateCommand();
            command.CommandText = """
                SELECT timestamp_utc, action, field, old_value, new_value, computer_name, reason
                FROM change_log
                WHERE target_type = $targetType AND target_id = $targetId
                ORDER BY id;
                """;
            command.Parameters.AddWithValue("$targetType", TargetType);
            command.Parameters.AddWithValue("$targetId", contractId.ToString("D"));

            var entries = new List<ChangeLogEntry>();
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                entries.Add(new ChangeLogEntry(
                    DateTimeOffset.Parse(reader.GetString(0), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind),
                    reader.GetString(1),
                    GetNullableString(reader, 2),
                    GetNullableString(reader, 3),
                    GetNullableString(reader, 4),
                    reader.GetString(5),
                    GetNullableString(reader, 6)));
            }

            return (IReadOnlyList<ChangeLogEntry>)entries;
        });
    }

    async Task<IReadOnlyList<Category>> ICategoryRepository.ListAsync(CancellationToken cancellationToken)
    {
        return await RunAsync(async () =>
        {
            await using var command = _connection.CreateCommand();
            command.CommandText = "SELECT id, name, color FROM categories ORDER BY name COLLATE NOCASE;";
            var categories = new List<Category>();
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                categories.Add(Category.Create(
                    Guid.Parse(reader.GetString(0)),
                    reader.GetString(1),
                    Enum.TryParse<CategoryColor>(reader.GetString(2), out var color) ? color : CategoryColor.Slate));
            }

            return (IReadOnlyList<Category>)categories;
        });
    }

    async Task ICategoryRepository.SaveAsync(Category category, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(category);

        _gate.EnsureWritable();
        await RunAsync(async () =>
        {
            await using (var duplicate = _connection.CreateCommand())
            {
                duplicate.CommandText = "SELECT COUNT(*) FROM categories WHERE name = $name COLLATE NOCASE AND id <> $id;";
                duplicate.Parameters.AddWithValue("$name", category.Name);
                duplicate.Parameters.AddWithValue("$id", category.Id.ToString("D"));
                if (Convert.ToInt64(await duplicate.ExecuteScalarAsync(cancellationToken), CultureInfo.InvariantCulture) > 0)
                {
                    throw new ContractValidationException([InfrastructureTexts.Format("Category.Error.Duplicate", category.Name)]);
                }
            }

            await using var command = _connection.CreateCommand();
            command.CommandText = """
                INSERT INTO categories(id, name, color, created_utc) VALUES ($id, $name, $color, $now)
                ON CONFLICT(id) DO UPDATE SET name = excluded.name, color = excluded.color;
                """;
            command.Parameters.AddWithValue("$id", category.Id.ToString("D"));
            command.Parameters.AddWithValue("$name", category.Name);
            command.Parameters.AddWithValue("$color", category.Color.ToString());
            command.Parameters.AddWithValue("$now", _timeProvider.GetUtcNow().ToString("O", CultureInfo.InvariantCulture));
            await command.ExecuteNonQueryAsync(cancellationToken);
            return true;
        });
    }

    async Task ICategoryRepository.DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        _gate.EnsureWritable();
        await RunAsync(async () =>
        {
            await using var command = _connection.CreateCommand();
            command.CommandText = "DELETE FROM categories WHERE id = $id;";
            command.Parameters.AddWithValue("$id", id.ToString("D"));
            await command.ExecuteNonQueryAsync(cancellationToken);
            return true;
        });
    }

    private async Task<Dictionary<Guid, List<Guid>>> ReadContractCategoryIdsAsync(
        Guid? contractId,
        SqliteTransaction? transaction,
        CancellationToken cancellationToken)
    {
        await using var command = _connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            SELECT cc.contract_id, cc.category_id
            FROM contract_categories cc
            JOIN categories c ON c.id = cc.category_id
            WHERE $id IS NULL OR cc.contract_id = $id
            ORDER BY c.name COLLATE NOCASE;
            """;
        command.Parameters.AddWithValue("$id", contractId.HasValue ? contractId.Value.ToString("D") : DBNull.Value);

        var result = new Dictionary<Guid, List<Guid>>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            var id = Guid.Parse(reader.GetString(0));
            if (!result.TryGetValue(id, out var ids))
            {
                ids = [];
                result[id] = ids;
            }

            ids.Add(Guid.Parse(reader.GetString(1)));
        }

        return result;
    }

    private async Task ReplaceContractCategoriesAsync(
        Contract contract,
        SqliteTransaction transaction,
        CancellationToken cancellationToken)
    {
        await using (var delete = _connection.CreateCommand())
        {
            delete.Transaction = transaction;
            delete.CommandText = "DELETE FROM contract_categories WHERE contract_id = $id;";
            delete.Parameters.AddWithValue("$id", contract.Id.ToString("D"));
            await delete.ExecuteNonQueryAsync(cancellationToken);
        }

        foreach (var categoryId in contract.CategoryIds.Distinct())
        {
            await using var insert = _connection.CreateCommand();
            insert.Transaction = transaction;
            // Nur bestehende Badges zuordnen; ein zwischenzeitlich gelöschtes wird übergangen.
            insert.CommandText = """
                INSERT INTO contract_categories(contract_id, category_id)
                SELECT $contractId, id FROM categories WHERE id = $categoryId;
                """;
            insert.Parameters.AddWithValue("$contractId", contract.Id.ToString("D"));
            insert.Parameters.AddWithValue("$categoryId", categoryId.ToString("D"));
            await insert.ExecuteNonQueryAsync(cancellationToken);
        }
    }

    private Task<T> RunAsync<T>(Func<Task<T>> action) => _gate.RunAsync(action);

    private async Task<List<Contract>> ReadContractsAsync(
        Guid? id,
        SqliteTransaction? transaction,
        CancellationToken cancellationToken)
    {
        var contracts = new List<Contract>();
        await using (var command = _connection.CreateCommand())
        {
            command.Transaction = transaction;
            command.CommandText = """
                SELECT c.id, p.display_name, c.title, c.subject, c.contract_number, c.status,
                       c.term_start, c.term_end, c.is_open_ended,
                       c.notice_value, c.notice_unit, c.notice_reference, c.notice_reference_date,
                       c.renewal_type, c.renewal_value, c.renewal_unit,
                       c.manual_notice_deadline, c.manual_notice_reason, c.notes,
                       c.warranty_start, c.warranty_end, c.payment_method, c.payment_note,
                       c.card_brand, c.card_holder, c.card_last4, c.card_expiry_month, c.card_expiry_year
                FROM contracts c
                JOIN partners p ON p.id = c.partner_id
                WHERE $id IS NULL OR c.id = $id
                ORDER BY p.display_name COLLATE NOCASE, c.title COLLATE NOCASE;
                """;
            command.Parameters.AddWithValue("$id", id.HasValue ? id.Value.ToString("D") : DBNull.Value);

            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                contracts.Add(new Contract
                {
                    Id = Guid.Parse(reader.GetString(0)),
                    PartnerName = reader.GetString(1),
                    Title = reader.GetString(2),
                    Subject = GetNullableString(reader, 3),
                    ContractNumber = GetNullableString(reader, 4),
                    Status = Enum.Parse<ContractStatus>(reader.GetString(5)),
                    TermStart = GetNullableDate(reader, 6),
                    TermEnd = GetNullableDate(reader, 7),
                    IsOpenEnded = reader.GetInt64(8) != 0,
                    NoticePeriod = GetNullableDuration(reader, 9, 10),
                    NoticeReference = GetNullableEnum<NoticeReference>(reader, 11),
                    NoticeReferenceDate = GetNullableDate(reader, 12),
                    RenewalType = GetNullableEnum<RenewalType>(reader, 13),
                    RenewalPeriod = GetNullableDuration(reader, 14, 15),
                    ManualNoticeDeadline = GetNullableDate(reader, 16),
                    ManualNoticeReason = GetNullableString(reader, 17),
                    Notes = GetNullableString(reader, 18),
                    WarrantyStart = GetNullableDate(reader, 19),
                    WarrantyEnd = GetNullableDate(reader, 20),
                    PaymentMethod = GetNullableEnum<PaymentMethod>(reader, 21),
                    PaymentNote = GetNullableString(reader, 22),
                    Card = ReadCard(reader, 23),
                });
            }
        }

        if (contracts.Count == 0)
        {
            return contracts;
        }

        var costItems = await ReadCostItemsAsync(id, transaction, cancellationToken);
        var categoryIds = await ReadContractCategoryIdsAsync(id, transaction, cancellationToken);
        var warrantyEntries = await ReadWarrantyEntriesAsync(id, transaction, cancellationToken);
        return contracts
            .Select(contract => contract with
            {
                CostItems = costItems.TryGetValue(contract.Id, out var items) ? items : [],
                CategoryIds = categoryIds.TryGetValue(contract.Id, out var ids) ? ids.ToArray() : [],
                WarrantyEntries = warrantyEntries.TryGetValue(contract.Id, out var entries) ? entries.ToArray() : [],
            })
            .ToList();
    }

    private static PaymentCard? ReadCard(SqliteDataReader reader, int first)
    {
        var card = new PaymentCard(
            GetNullableString(reader, first),
            GetNullableString(reader, first + 1),
            GetNullableString(reader, first + 2),
            reader.IsDBNull(first + 3) ? null : reader.GetInt32(first + 3),
            reader.IsDBNull(first + 4) ? null : reader.GetInt32(first + 4));
        return card.IsEmpty ? null : card;
    }

    private async Task<Dictionary<Guid, List<WarrantyEntry>>> ReadWarrantyEntriesAsync(
        Guid? contractId,
        SqliteTransaction? transaction,
        CancellationToken cancellationToken)
    {
        await using var command = _connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            SELECT contract_id, id, entry_date, description, is_resolved
            FROM warranty_entries
            WHERE $id IS NULL OR contract_id = $id
            ORDER BY contract_id, position;
            """;
        command.Parameters.AddWithValue("$id", contractId.HasValue ? contractId.Value.ToString("D") : DBNull.Value);

        var result = new Dictionary<Guid, List<WarrantyEntry>>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            var key = Guid.Parse(reader.GetString(0));
            if (!result.TryGetValue(key, out var entries))
            {
                entries = [];
                result[key] = entries;
            }

            entries.Add(new WarrantyEntry(
                Guid.Parse(reader.GetString(1)),
                DateOnly.ParseExact(reader.GetString(2), DateFormat, CultureInfo.InvariantCulture),
                reader.GetString(3),
                reader.GetInt64(4) != 0));
        }

        return result;
    }

    private async Task ReplaceWarrantyEntriesAsync(
        Contract contract,
        SqliteTransaction transaction,
        CancellationToken cancellationToken)
    {
        await using (var delete = _connection.CreateCommand())
        {
            delete.Transaction = transaction;
            delete.CommandText = "DELETE FROM warranty_entries WHERE contract_id = $id;";
            delete.Parameters.AddWithValue("$id", contract.Id.ToString("D"));
            await delete.ExecuteNonQueryAsync(cancellationToken);
        }

        for (var position = 0; position < contract.WarrantyEntries.Count; position++)
        {
            var entry = contract.WarrantyEntries[position];
            await using var insert = _connection.CreateCommand();
            insert.Transaction = transaction;
            insert.CommandText = """
                INSERT INTO warranty_entries(id, contract_id, position, entry_date, description, is_resolved)
                VALUES ($id, $contractId, $position, $date, $description, $resolved);
                """;
            insert.Parameters.AddWithValue("$id", entry.Id.ToString("D"));
            insert.Parameters.AddWithValue("$contractId", contract.Id.ToString("D"));
            insert.Parameters.AddWithValue("$position", position);
            insert.Parameters.AddWithValue("$date", entry.Date.ToString(DateFormat, CultureInfo.InvariantCulture));
            insert.Parameters.AddWithValue("$description", entry.Description);
            insert.Parameters.AddWithValue("$resolved", entry.IsResolved ? 1 : 0);
            await insert.ExecuteNonQueryAsync(cancellationToken);
        }
    }

    private async Task<Dictionary<Guid, List<CostItem>>> ReadCostItemsAsync(
        Guid? contractId,
        SqliteTransaction? transaction,
        CancellationToken cancellationToken)
    {
        await using var command = _connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            SELECT contract_id, description, amount, currency_code, tax_treatment, billing_interval
            FROM contract_cost_items
            WHERE $id IS NULL OR contract_id = $id
            ORDER BY contract_id, position;
            """;
        command.Parameters.AddWithValue("$id", contractId.HasValue ? contractId.Value.ToString("D") : DBNull.Value);

        var result = new Dictionary<Guid, List<CostItem>>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            var id = Guid.Parse(reader.GetString(0));
            if (!result.TryGetValue(id, out var items))
            {
                items = [];
                result[id] = items;
            }

            items.Add(CostItem.Create(
                reader.GetString(1),
                decimal.Parse(reader.GetString(2), NumberStyles.Number, CultureInfo.InvariantCulture),
                reader.GetString(3),
                Enum.Parse<TaxTreatment>(reader.GetString(4)),
                Enum.Parse<BillingInterval>(reader.GetString(5))));
        }

        return result;
    }

    private async Task<string> GetOrCreatePartnerAsync(
        string displayName,
        string nowUtc,
        SqliteTransaction transaction,
        CancellationToken cancellationToken)
    {
        await using (var find = _connection.CreateCommand())
        {
            find.Transaction = transaction;
            find.CommandText = "SELECT id FROM partners WHERE display_name = $name COLLATE NOCASE;";
            find.Parameters.AddWithValue("$name", displayName);
            if (await find.ExecuteScalarAsync(cancellationToken) is string existingId)
            {
                return existingId;
            }
        }

        var id = Guid.NewGuid().ToString("D");
        await using var insert = _connection.CreateCommand();
        insert.Transaction = transaction;
        insert.CommandText = "INSERT INTO partners(id, display_name, created_utc) VALUES ($id, $name, $now);";
        insert.Parameters.AddWithValue("$id", id);
        insert.Parameters.AddWithValue("$name", displayName);
        insert.Parameters.AddWithValue("$now", nowUtc);
        await insert.ExecuteNonQueryAsync(cancellationToken);
        return id;
    }

    private async Task InsertContractAsync(
        Contract contract,
        string partnerId,
        string nowUtc,
        SqliteTransaction transaction,
        CancellationToken cancellationToken)
    {
        await using var command = _connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT INTO contracts(
                id, partner_id, title, subject, contract_number, status,
                term_start, term_end, is_open_ended,
                notice_value, notice_unit, notice_reference, notice_reference_date,
                renewal_type, renewal_value, renewal_unit,
                manual_notice_deadline, manual_notice_reason, notes,
                warranty_start, warranty_end, payment_method, payment_note,
                card_brand, card_holder, card_last4, card_expiry_month, card_expiry_year,
                created_utc, modified_utc)
            VALUES (
                $id, $partnerId, $title, $subject, $contractNumber, $status,
                $termStart, $termEnd, $isOpenEnded,
                $noticeValue, $noticeUnit, $noticeReference, $noticeReferenceDate,
                $renewalType, $renewalValue, $renewalUnit,
                $manualNoticeDeadline, $manualNoticeReason, $notes,
                $warrantyStart, $warrantyEnd, $paymentMethod, $paymentNote,
                $cardBrand, $cardHolder, $cardLast4, $cardExpiryMonth, $cardExpiryYear,
                $now, $now);
            """;
        AddContractParameters(command, contract, partnerId, nowUtc);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private async Task UpdateContractAsync(
        Contract contract,
        string partnerId,
        string nowUtc,
        SqliteTransaction transaction,
        CancellationToken cancellationToken)
    {
        await using var command = _connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            UPDATE contracts SET
                partner_id = $partnerId, title = $title, subject = $subject,
                contract_number = $contractNumber, status = $status,
                term_start = $termStart, term_end = $termEnd, is_open_ended = $isOpenEnded,
                notice_value = $noticeValue, notice_unit = $noticeUnit,
                notice_reference = $noticeReference, notice_reference_date = $noticeReferenceDate,
                renewal_type = $renewalType, renewal_value = $renewalValue, renewal_unit = $renewalUnit,
                manual_notice_deadline = $manualNoticeDeadline, manual_notice_reason = $manualNoticeReason,
                notes = $notes,
                warranty_start = $warrantyStart, warranty_end = $warrantyEnd,
                payment_method = $paymentMethod, payment_note = $paymentNote,
                card_brand = $cardBrand, card_holder = $cardHolder, card_last4 = $cardLast4,
                card_expiry_month = $cardExpiryMonth, card_expiry_year = $cardExpiryYear,
                modified_utc = $now
            WHERE id = $id;
            """;
        AddContractParameters(command, contract, partnerId, nowUtc);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static void AddContractParameters(
        SqliteCommand command,
        Contract contract,
        string partnerId,
        string nowUtc)
    {
        command.Parameters.AddWithValue("$id", contract.Id.ToString("D"));
        command.Parameters.AddWithValue("$partnerId", partnerId);
        command.Parameters.AddWithValue("$title", contract.Title.Trim());
        command.Parameters.AddWithValue("$subject", DbValue(contract.Subject));
        command.Parameters.AddWithValue("$contractNumber", DbValue(contract.ContractNumber));
        command.Parameters.AddWithValue("$status", contract.Status.ToString());
        command.Parameters.AddWithValue("$termStart", DbValue(contract.TermStart));
        command.Parameters.AddWithValue("$termEnd", DbValue(contract.TermEnd));
        command.Parameters.AddWithValue("$isOpenEnded", contract.IsOpenEnded ? 1 : 0);
        command.Parameters.AddWithValue("$noticeValue", contract.NoticePeriod is { } notice ? notice.Value : DBNull.Value);
        command.Parameters.AddWithValue("$noticeUnit", contract.NoticePeriod is { } noticeUnit ? noticeUnit.Unit.ToString() : DBNull.Value);
        command.Parameters.AddWithValue("$noticeReference", contract.NoticeReference?.ToString() ?? (object)DBNull.Value);
        command.Parameters.AddWithValue("$noticeReferenceDate", DbValue(contract.NoticeReferenceDate));
        command.Parameters.AddWithValue("$renewalType", contract.RenewalType?.ToString() ?? (object)DBNull.Value);
        command.Parameters.AddWithValue("$renewalValue", contract.RenewalPeriod is { } renewal ? renewal.Value : DBNull.Value);
        command.Parameters.AddWithValue("$renewalUnit", contract.RenewalPeriod is { } renewalUnit ? renewalUnit.Unit.ToString() : DBNull.Value);
        command.Parameters.AddWithValue("$manualNoticeDeadline", DbValue(contract.ManualNoticeDeadline));
        command.Parameters.AddWithValue("$manualNoticeReason", DbValue(contract.ManualNoticeReason));
        command.Parameters.AddWithValue("$warrantyStart", DbValue(contract.WarrantyStart));
        command.Parameters.AddWithValue("$warrantyEnd", DbValue(contract.WarrantyEnd));
        command.Parameters.AddWithValue("$paymentMethod", contract.PaymentMethod?.ToString() ?? (object)DBNull.Value);
        command.Parameters.AddWithValue("$paymentNote", DbValue(contract.PaymentNote));
        command.Parameters.AddWithValue("$cardBrand", DbValue(contract.Card?.Brand));
        command.Parameters.AddWithValue("$cardHolder", DbValue(contract.Card?.Holder));
        command.Parameters.AddWithValue("$cardLast4", DbValue(contract.Card?.LastFourDigits));
        command.Parameters.AddWithValue("$cardExpiryMonth", contract.Card?.ExpiryMonth is { } month ? month : DBNull.Value);
        command.Parameters.AddWithValue("$cardExpiryYear", contract.Card?.ExpiryYear is { } year ? year : DBNull.Value);
        command.Parameters.AddWithValue("$notes", DbValue(contract.Notes));
        command.Parameters.AddWithValue("$now", nowUtc);
    }

    private async Task ReplaceCostItemsAsync(
        Contract contract,
        SqliteTransaction transaction,
        CancellationToken cancellationToken)
    {
        await using (var delete = _connection.CreateCommand())
        {
            delete.Transaction = transaction;
            delete.CommandText = "DELETE FROM contract_cost_items WHERE contract_id = $id;";
            delete.Parameters.AddWithValue("$id", contract.Id.ToString("D"));
            await delete.ExecuteNonQueryAsync(cancellationToken);
        }

        for (var position = 0; position < contract.CostItems.Count; position++)
        {
            var item = contract.CostItems[position];
            await using var insert = _connection.CreateCommand();
            insert.Transaction = transaction;
            insert.CommandText = """
                INSERT INTO contract_cost_items(
                    contract_id, position, description, amount, currency_code, tax_treatment, billing_interval)
                VALUES ($contractId, $position, $description, $amount, $currency, $tax, $interval);
                """;
            insert.Parameters.AddWithValue("$contractId", contract.Id.ToString("D"));
            insert.Parameters.AddWithValue("$position", position);
            insert.Parameters.AddWithValue("$description", item.Description);
            insert.Parameters.AddWithValue("$amount", item.Amount.ToString(CultureInfo.InvariantCulture));
            insert.Parameters.AddWithValue("$currency", item.CurrencyCode);
            insert.Parameters.AddWithValue("$tax", item.TaxTreatment.ToString());
            insert.Parameters.AddWithValue("$interval", item.BillingInterval.ToString());
            await insert.ExecuteNonQueryAsync(cancellationToken);
        }
    }

    private Task WriteChangeLogAsync(
        Guid contractId,
        string nowUtc,
        string action,
        string? field,
        string? oldValue,
        string? newValue,
        string? reason,
        SqliteTransaction transaction,
        CancellationToken cancellationToken) =>
        ChangeLogWriter.WriteAsync(
            _connection, transaction, contractId, nowUtc, action, field, oldValue, newValue,
            _computerName, reason, cancellationToken);

    /// <summary>
    /// Fristrelevante Felder und Status, deren Änderung protokolliert wird (PRD 9.7, 10.2).
    /// </summary>
    private static IEnumerable<(string Field, string? OldValue, string? NewValue, string? Reason)> DescribeChanges(
        Contract before,
        Contract after)
    {
        var manualReason = after.ManualNoticeDeadline.HasValue ? after.ManualNoticeReason : null;
        var fields = new (string Field, string? Before, string? After, string? Reason)[]
        {
            ("Status", before.Status.ToString(), after.Status.ToString(), null),
            ("Laufzeitbeginn", Text(before.TermStart), Text(after.TermStart), null),
            ("Laufzeitende", Text(before.TermEnd), Text(after.TermEnd), null),
            ("Unbefristet", before.IsOpenEnded ? "ja" : "nein", after.IsOpenEnded ? "ja" : "nein", null),
            ("Kündigungsfrist", before.NoticePeriod?.ToText(LogCulture), after.NoticePeriod?.ToText(LogCulture), null),
            ("Bezug der Kündigungsfrist", before.NoticeReference?.ToString(), after.NoticeReference?.ToString(), null),
            ("Bezugsdatum", Text(before.NoticeReferenceDate), Text(after.NoticeReferenceDate), null),
            ("Verlängerungsart", before.RenewalType?.ToString(), after.RenewalType?.ToString(), null),
            ("Verlängerungsdauer", before.RenewalPeriod?.ToText(LogCulture), after.RenewalPeriod?.ToText(LogCulture), null),
            ("Manueller Kündigungstermin", Text(before.ManualNoticeDeadline), Text(after.ManualNoticeDeadline), manualReason),
            ("Begründung manueller Termin", before.ManualNoticeReason, after.ManualNoticeReason, null),
            ("Garantiebeginn", Text(before.WarrantyStart), Text(after.WarrantyStart), null),
            ("Garantieende", Text(before.WarrantyEnd), Text(after.WarrantyEnd), null),
            ("Zahlungsart", before.PaymentMethod?.ToString(), after.PaymentMethod?.ToString(), null),
            ("Karte", before.Card?.DisplayIn(LogCulture), after.Card?.DisplayIn(LogCulture), null),
        };

        return fields
            .Where(field => !string.Equals(field.Before, field.After, StringComparison.Ordinal))
            .Select(field => (field.Field, field.Before, field.After, field.Reason));
    }

    private static string? Text(DateOnly? date) => date?.ToString(DateFormat, CultureInfo.InvariantCulture);

    private static object DbValue(string? value) =>
        string.IsNullOrWhiteSpace(value) ? DBNull.Value : value.Trim();

    private static object DbValue(DateOnly? value) =>
        value.HasValue ? value.Value.ToString(DateFormat, CultureInfo.InvariantCulture) : DBNull.Value;

    private static string? GetNullableString(SqliteDataReader reader, int ordinal) =>
        reader.IsDBNull(ordinal) ? null : reader.GetString(ordinal);

    private static DateOnly? GetNullableDate(SqliteDataReader reader, int ordinal) =>
        reader.IsDBNull(ordinal)
            ? null
            : DateOnly.ParseExact(reader.GetString(ordinal), DateFormat, CultureInfo.InvariantCulture);

    private static TEnum? GetNullableEnum<TEnum>(SqliteDataReader reader, int ordinal)
        where TEnum : struct, Enum =>
        reader.IsDBNull(ordinal) ? null : Enum.Parse<TEnum>(reader.GetString(ordinal));

    private static Duration? GetNullableDuration(SqliteDataReader reader, int valueOrdinal, int unitOrdinal) =>
        reader.IsDBNull(valueOrdinal) || reader.IsDBNull(unitOrdinal)
            ? null
            : new Duration(reader.GetInt32(valueOrdinal), Enum.Parse<TimeUnit>(reader.GetString(unitOrdinal)));
}

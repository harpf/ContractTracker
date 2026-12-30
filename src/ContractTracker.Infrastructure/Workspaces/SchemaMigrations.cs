using System.Globalization;
using Microsoft.Data.Sqlite;

namespace ContractTracker.Infrastructure.Workspaces;

/// <summary>
/// Schema-Migrationen. Jede Stufe läuft in einer eigenen Transaktion zusammen mit dem
/// Setzen von <c>user_version</c>; bricht sie ab, bleibt die vorherige Version erhalten.
/// Bestehende Stufen werden nie verändert, nur neue angehängt.
/// </summary>
internal static class SchemaMigrations
{
    private static readonly string[] Steps =
    [
        // Version 1: Metadaten
        """
        CREATE TABLE app_metadata (
            key TEXT PRIMARY KEY NOT NULL,
            value TEXT NOT NULL
        );
        INSERT INTO app_metadata(key, value) VALUES ('created_utc', $nowUtc);
        """,

        // Version 2: Partner, Verträge, Kostenpositionen, Änderungsprotokoll
        """
        CREATE TABLE partners (
            id TEXT PRIMARY KEY NOT NULL,
            display_name TEXT NOT NULL,
            created_utc TEXT NOT NULL
        );
        CREATE UNIQUE INDEX ix_partners_display_name ON partners(display_name COLLATE NOCASE);

        CREATE TABLE contracts (
            id TEXT PRIMARY KEY NOT NULL,
            partner_id TEXT NOT NULL REFERENCES partners(id),
            title TEXT NOT NULL,
            subject TEXT NULL,
            contract_number TEXT NULL,
            status TEXT NOT NULL,
            term_start TEXT NULL,
            term_end TEXT NULL,
            is_open_ended INTEGER NOT NULL,
            notice_value INTEGER NULL,
            notice_unit TEXT NULL,
            notice_reference TEXT NULL,
            notice_reference_date TEXT NULL,
            renewal_type TEXT NULL,
            renewal_value INTEGER NULL,
            renewal_unit TEXT NULL,
            manual_notice_deadline TEXT NULL,
            manual_notice_reason TEXT NULL,
            notes TEXT NULL,
            created_utc TEXT NOT NULL,
            modified_utc TEXT NOT NULL
        );
        CREATE INDEX ix_contracts_partner ON contracts(partner_id);

        CREATE TABLE contract_cost_items (
            id INTEGER PRIMARY KEY AUTOINCREMENT,
            contract_id TEXT NOT NULL REFERENCES contracts(id) ON DELETE CASCADE,
            position INTEGER NOT NULL,
            description TEXT NOT NULL,
            amount TEXT NOT NULL,
            currency_code TEXT NOT NULL,
            tax_treatment TEXT NOT NULL,
            billing_interval TEXT NOT NULL
        );
        CREATE INDEX ix_contract_cost_items_contract ON contract_cost_items(contract_id);

        CREATE TABLE change_log (
            id INTEGER PRIMARY KEY AUTOINCREMENT,
            target_type TEXT NOT NULL,
            target_id TEXT NOT NULL,
            timestamp_utc TEXT NOT NULL,
            action TEXT NOT NULL,
            field TEXT NULL,
            old_value TEXT NULL,
            new_value TEXT NULL,
            computer_name TEXT NOT NULL,
            reason TEXT NULL
        );
        CREATE INDEX ix_change_log_target ON change_log(target_type, target_id);
        """,

        // Version 3: Kategorien als Badges, mehrere je Vertrag
        """
        CREATE TABLE categories (
            id TEXT PRIMARY KEY NOT NULL,
            name TEXT NOT NULL,
            color TEXT NOT NULL,
            created_utc TEXT NOT NULL
        );
        CREATE UNIQUE INDEX ix_categories_name ON categories(name COLLATE NOCASE);

        CREATE TABLE contract_categories (
            contract_id TEXT NOT NULL REFERENCES contracts(id) ON DELETE CASCADE,
            category_id TEXT NOT NULL REFERENCES categories(id) ON DELETE CASCADE,
            PRIMARY KEY (contract_id, category_id)
        );
        CREATE INDEX ix_contract_categories_category ON contract_categories(category_id);
        """,

        // Version 4: verschlüsselte Dateianhänge im Unterordner „Anhaenge"
        """
        CREATE TABLE attachments (
            id TEXT PRIMARY KEY NOT NULL,
            contract_id TEXT NOT NULL REFERENCES contracts(id) ON DELETE CASCADE,
            file_name TEXT NOT NULL,
            size_bytes INTEGER NOT NULL,
            sha256 TEXT NOT NULL,
            added_utc TEXT NOT NULL
        );
        CREATE INDEX ix_attachments_contract ON attachments(contract_id);
        """,

        // Version 5: Garantie mit Verlauf, Zahlungsart und Kartenangaben (ohne volle Nummer)
        """
        ALTER TABLE contracts ADD COLUMN warranty_start TEXT NULL;
        ALTER TABLE contracts ADD COLUMN warranty_end TEXT NULL;
        ALTER TABLE contracts ADD COLUMN payment_method TEXT NULL;
        ALTER TABLE contracts ADD COLUMN payment_note TEXT NULL;
        ALTER TABLE contracts ADD COLUMN card_brand TEXT NULL;
        ALTER TABLE contracts ADD COLUMN card_holder TEXT NULL;
        ALTER TABLE contracts ADD COLUMN card_last4 TEXT NULL;
        ALTER TABLE contracts ADD COLUMN card_expiry_month INTEGER NULL;
        ALTER TABLE contracts ADD COLUMN card_expiry_year INTEGER NULL;

        CREATE TABLE warranty_entries (
            id TEXT PRIMARY KEY NOT NULL,
            contract_id TEXT NOT NULL REFERENCES contracts(id) ON DELETE CASCADE,
            position INTEGER NOT NULL,
            entry_date TEXT NOT NULL,
            description TEXT NOT NULL,
            is_resolved INTEGER NOT NULL
        );
        CREATE INDEX ix_warranty_entries_contract ON warranty_entries(contract_id);
        """,
    ];

    public static int CurrentVersion => Steps.Length;

    public static async Task MigrateAsync(
        SqliteConnection connection,
        int fromVersion,
        TimeProvider timeProvider,
        CancellationToken cancellationToken)
    {
        for (var version = fromVersion + 1; version <= CurrentVersion; version++)
        {
            await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync(cancellationToken);
            await using (var command = connection.CreateCommand())
            {
                command.Transaction = transaction;
                command.CommandText = Steps[version - 1]
                    + $"\nPRAGMA user_version = {version.ToString(CultureInfo.InvariantCulture)};";
                if (command.CommandText.Contains("$nowUtc", StringComparison.Ordinal))
                {
                    command.Parameters.AddWithValue("$nowUtc", timeProvider.GetUtcNow().ToString("O", CultureInfo.InvariantCulture));
                }

                await command.ExecuteNonQueryAsync(cancellationToken);
            }

            await transaction.CommitAsync(cancellationToken);
        }
    }
}

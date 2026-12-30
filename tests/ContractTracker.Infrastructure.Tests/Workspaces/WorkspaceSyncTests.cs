using ContractTracker.Application.Workspaces;
using ContractTracker.Domain.Contracts;
using ContractTracker.Infrastructure.Workspaces;

namespace ContractTracker.Infrastructure.Tests.Workspaces;

/// <summary>
/// Schutz gegen gleichzeitige Nutzung (ADR 0002, PRD 7.2–7.4). Zwei „Computer" sind zwei
/// Datenbank-Instanzen mit verschiedenen Namen auf demselben Ordner.
/// </summary>
public sealed class WorkspaceSyncTests : IDisposable
{
    private const string Password = "correct horse battery staple";

    private readonly string _directory = Path.Combine(Path.GetTempPath(), "ContractTracker.Tests", Guid.NewGuid().ToString("N"));
    private readonly AdjustableTime _time = new(new DateTimeOffset(2026, 12, 30, 9, 0, 0, TimeSpan.Zero));

    private SqlCipherWorkspaceDatabase ComputerA => TestWorkspace.NewDatabase("ERFUNDENER-RECHNER-A", _time);

    private SqlCipherWorkspaceDatabase ComputerB => TestWorkspace.NewDatabase("ERFUNDENER-RECHNER-B", _time);

    private string Canonical => Path.Combine(_directory, "contracttracker.db");

    private static Contract NewContract(string title) => Contract.CreateNew("Erfundener Partner AG", title);

    [Fact]
    public async Task Save_IsWrittenBackToTheWorkspaceImmediately()
    {
        await using var session = await ComputerA.CreateAsync(_directory, Password);

        await session.Contracts.SaveAsync(NewContract("Erfundener Vertrag"));

        Assert.Equal("1", await CanonicalScalarAsync("SELECT count(*) FROM contracts;"));
        Assert.NotNull(session.LastSavedUtc);
        Assert.True(File.Exists(Path.Combine(_directory, WorkspaceLock.FileName)));
    }

    [Fact]
    public async Task SecondComputer_CanOpenReadOnly_ButNotWrite()
    {
        await using var first = await ComputerA.CreateAsync(_directory, Password);
        await first.Contracts.SaveAsync(NewContract("Erfundener Vertrag"));

        await using var second = await ComputerB.OpenAsync(_directory, Password, WorkspaceOpenMode.ReadOnly);

        Assert.Equal(ReadOnlyReason.InUseElsewhere, second.ReadOnlyReason);
        Assert.Equal("ERFUNDENER-RECHNER-A", second.OtherUsage?.ComputerName);
        Assert.Single(await second.Contracts.ListAsync());
        await Assert.ThrowsAsync<WorkspaceReadOnlyException>(() => second.Contracts.SaveAsync(NewContract("Erfundener Zweitvertrag")));

        // Der erste Computer arbeitet ungestört weiter.
        await first.Contracts.SaveAsync(NewContract("Erfundener Drittvertrag"));
        Assert.Equal("2", await CanonicalScalarAsync("SELECT count(*) FROM contracts;"));
    }

    [Fact]
    public async Task ReadOnlySession_DoesNotCreateAttachmentFiles()
    {
        await using (var first = await ComputerA.CreateAsync(_directory, Password))
        {
            await first.Contracts.SaveAsync(NewContract("Erfundener Vertrag"));
        }

        await using var holder = await ComputerA.OpenAsync(_directory, Password);
        await using var reader = await ComputerB.OpenAsync(_directory, Password, WorkspaceOpenMode.ReadOnly);
        var contract = (await reader.Contracts.ListAsync()).Single();
        var source = Path.Combine(_directory, "erfunden.txt");
        await File.WriteAllTextAsync(source, "Erfundener Inhalt");

        await Assert.ThrowsAsync<WorkspaceReadOnlyException>(() => reader.Attachments.AddAsync(contract.Id, source));
        Assert.False(Directory.Exists(Path.Combine(_directory, "Anhaenge")) && Directory.EnumerateFiles(Path.Combine(_directory, "Anhaenge")).Any());
    }

    [Fact]
    public async Task ClosingReleasesTheWorkspace()
    {
        await (await ComputerA.CreateAsync(_directory, Password)).DisposeAsync();

        await using var second = await ComputerB.OpenAsync(_directory, Password);

        Assert.False(second.IsReadOnly);
    }

    [Fact]
    public async Task StaleUsage_RequiresTakeOver_ActiveUsageCannotBeTakenOver()
    {
        await (await ComputerA.CreateAsync(_directory, Password)).DisposeAsync();

        // Meldung eines Computers, auf dem ContractTracker noch läuft oder abgestürzt ist.
        new WorkspaceLock("ERFUNDENER-RECHNER-A", Guid.NewGuid(), _time.GetUtcNow(), _time.GetUtcNow()).Write(_directory);

        var active = await Assert.ThrowsAsync<WorkspaceInUseException>(() => ComputerB.OpenAsync(_directory, Password, WorkspaceOpenMode.TakeOver));
        Assert.False(active.Usage.IsStale);

        _time.Advance(TimeSpan.FromMinutes(16));
        var stale = await Assert.ThrowsAsync<WorkspaceInUseException>(() => ComputerB.OpenAsync(_directory, Password));
        Assert.True(stale.Usage.IsStale);

        await using var takenOver = await ComputerB.OpenAsync(_directory, Password, WorkspaceOpenMode.TakeOver);
        Assert.False(takenOver.IsReadOnly);
        Assert.Equal("ERFUNDENER-RECHNER-B", WorkspaceLock.Read(_directory)?.ComputerName);
    }

    [Fact]
    public async Task UsageFromThisComputer_WithEndedProcess_IsStaleImmediately()
    {
        await (await ComputerA.CreateAsync(_directory, Password)).DisposeAsync();

        // Absturz auf diesem Computer: Prozess existiert nicht mehr.
        new WorkspaceLock("ERFUNDENER-RECHNER-A", Guid.NewGuid(), _time.GetUtcNow(), _time.GetUtcNow(), ProcessId: int.MaxValue).Write(_directory);

        var exception = await Assert.ThrowsAsync<WorkspaceInUseException>(() => ComputerA.OpenAsync(_directory, Password));
        Assert.True(exception.Usage.IsStale);

        // Auf einem anderen Computer ist dieselbe Meldung frisch, denn dort lässt sich der Prozess nicht prüfen.
        var elsewhere = await Assert.ThrowsAsync<WorkspaceInUseException>(() => ComputerB.OpenAsync(_directory, Password));
        Assert.False(elsewhere.Usage.IsStale);

        await using var takenOver = await ComputerA.OpenAsync(_directory, Password, WorkspaceOpenMode.TakeOver);
        Assert.False(takenOver.IsReadOnly);
    }

    [Fact]
    public async Task ReadOnlySession_SwitchesToWritable_OnceTheOtherComputerHasClosed()
    {
        var first = await ComputerA.CreateAsync(_directory, Password);
        await using var second = await ComputerB.OpenAsync(_directory, Password, WorkspaceOpenMode.ReadOnly);

        var stillInUse = await Assert.ThrowsAsync<WorkspaceInUseException>(() => second.SwitchToWritableAsync());
        Assert.False(stillInUse.Usage.IsStale);
        Assert.True(second.IsReadOnly);

        await first.Contracts.SaveAsync(NewContract("Erfundener Vertrag von A"));
        await first.DisposeAsync();

        Assert.True(await second.SwitchToWritableAsync());

        Assert.False(second.IsReadOnly);
        Assert.Equal("ERFUNDENER-RECHNER-B", WorkspaceLock.Read(_directory)?.ComputerName);
        Assert.Contains(await second.Contracts.ListAsync(), contract => contract.Title == "Erfundener Vertrag von A");
        await second.Contracts.SaveAsync(NewContract("Erfundener Vertrag von B"));
        Assert.Equal("2", await CanonicalScalarAsync("SELECT count(*) FROM contracts;"));
    }

    [Fact]
    public async Task ReadOnlySession_TakesOverStaleUsage_OnlyWhenConfirmed()
    {
        await (await ComputerA.CreateAsync(_directory, Password)).DisposeAsync();
        new WorkspaceLock("ERFUNDENER-RECHNER-A", Guid.NewGuid(), _time.GetUtcNow(), _time.GetUtcNow()).Write(_directory);
        await using var second = await ComputerB.OpenAsync(_directory, Password, WorkspaceOpenMode.ReadOnly);
        _time.Advance(TimeSpan.FromMinutes(16));

        var stale = await Assert.ThrowsAsync<WorkspaceInUseException>(() => second.SwitchToWritableAsync());
        Assert.True(stale.Usage.IsStale);

        Assert.True(await second.SwitchToWritableAsync(takeOverStale: true));
        Assert.False(second.IsReadOnly);
    }

    [Fact]
    public async Task ChangedElsewhere_ProducesConflict_NothingIsOverwritten()
    {
        await using var session = await ComputerA.CreateAsync(_directory, Password);
        await session.Contracts.SaveAsync(NewContract("Erfundener Vertrag"));

        await ChangeCanonicalElsewhereAsync();
        var before = File.ReadAllBytes(Canonical);

        await Assert.ThrowsAsync<WorkspaceConflictException>(() => session.Contracts.SaveAsync(NewContract("Erfundene lokale Änderung")));

        Assert.True(session.HasConflict);
        Assert.Equal(before, File.ReadAllBytes(Canonical));
        await Assert.ThrowsAsync<WorkspaceConflictException>(() => session.Contracts.SaveAsync(NewContract("Noch eine")));
    }

    [Fact]
    public async Task Conflict_KeepWorkspace_ReloadsWorkspaceAndKeepsMineAsConflictCopy()
    {
        await using var session = await ComputerA.CreateAsync(_directory, Password);
        await session.Contracts.SaveAsync(NewContract("Erfundener Vertrag"));
        await ChangeCanonicalElsewhereAsync();
        await Assert.ThrowsAsync<WorkspaceConflictException>(() => session.Contracts.SaveAsync(NewContract("Erfundene lokale Änderung")));

        var conflictCopy = await session.ResolveConflictAsync(ConflictChoice.KeepWorkspace);

        Assert.False(session.HasConflict);
        Assert.True(File.Exists(conflictCopy));
        Assert.StartsWith(Path.Combine(_directory, "Konflikte"), conflictCopy, StringComparison.Ordinal);
        Assert.DoesNotContain(await session.Contracts.ListAsync(), contract => contract.Title == "Erfundene lokale Änderung");
        Assert.Contains(await session.Backups.ListAsync(), backup => backup.Reason == BackupReason.BeforeConflictResolution);

        // Danach normal weiterarbeiten.
        await session.Contracts.SaveAsync(NewContract("Erfundener Vertrag nach Konflikt"));
        Assert.Equal("2", await CanonicalScalarAsync("SELECT count(*) FROM contracts;"));
    }

    [Fact]
    public async Task Conflict_KeepMine_WritesMineAndKeepsWorkspaceAsConflictCopy()
    {
        await using var session = await ComputerA.CreateAsync(_directory, Password);
        await session.Contracts.SaveAsync(NewContract("Erfundener Vertrag"));
        await ChangeCanonicalElsewhereAsync();
        await Assert.ThrowsAsync<WorkspaceConflictException>(() => session.Contracts.SaveAsync(NewContract("Erfundene lokale Änderung")));

        var conflictCopy = await session.ResolveConflictAsync(ConflictChoice.KeepMine);

        Assert.False(session.HasConflict);
        Assert.True(File.Exists(conflictCopy));
        Assert.Equal("2", await CanonicalScalarAsync("SELECT count(*) FROM contracts;"));
        Assert.Null(await CanonicalScalarAsync("SELECT value FROM app_metadata WHERE key = 'anderswo';"));
    }

    [Fact]
    public async Task UsageTakenOverDuringSession_SessionBecomesReadOnly()
    {
        await using var session = await ComputerA.CreateAsync(_directory, Password);
        var raised = false;
        session.StateChanged += (_, _) => raised = true;

        new WorkspaceLock("ERFUNDENER-RECHNER-B", Guid.NewGuid(), _time.GetUtcNow(), _time.GetUtcNow()).Write(_directory);
        await ((SqlCipherWorkspaceSession)session).RenewAsync();

        Assert.True(raised);
        Assert.Equal(ReadOnlyReason.UsageLost, session.ReadOnlyReason);
        Assert.Equal("ERFUNDENER-RECHNER-B", session.OtherUsage?.ComputerName);
        await Assert.ThrowsAsync<WorkspaceReadOnlyException>(() => session.Contracts.SaveAsync(NewContract("Erfundener Vertrag")));
    }

    [Fact]
    public async Task Renew_KeepsOwnUsageCurrent()
    {
        await using var session = await ComputerA.CreateAsync(_directory, Password);
        _time.Advance(TimeSpan.FromMinutes(10));

        await ((SqlCipherWorkspaceSession)session).RenewAsync();

        Assert.Equal(_time.GetUtcNow(), WorkspaceLock.Read(_directory)?.RenewedUtc);
        Assert.False(session.IsReadOnly);
    }

    [Fact]
    public async Task OlderThanLastKnownOnThisComputer_OpensReadOnly()
    {
        await (await ComputerA.CreateAsync(_directory, Password)).DisposeAsync();
        var older = Path.Combine(Path.GetTempPath(), "ContractTracker.Tests", Guid.NewGuid().ToString("N") + ".db");
        File.Copy(Canonical, older);

        await using (var session = await ComputerA.OpenAsync(_directory, Password))
        {
            await session.Contracts.SaveAsync(NewContract("Erfundener Vertrag"));
        }

        // Sync liefert (noch) den alten Stand.
        File.Copy(older, Canonical, overwrite: true);
        File.Delete(older);

        await using var reopened = await ComputerA.OpenAsync(_directory, Password);

        Assert.Equal(ReadOnlyReason.OlderThanKnown, reopened.ReadOnlyReason);
        Assert.Null(WorkspaceLock.Read(_directory));
    }

    [Fact]
    public async Task WrongPassword_LeavesNoUsageNoticeBehind()
    {
        await (await ComputerA.CreateAsync(_directory, Password)).DisposeAsync();

        await Assert.ThrowsAsync<WorkspaceAuthenticationException>(() => ComputerB.OpenAsync(_directory, "falsches erfundenes Passwort"));

        Assert.Null(WorkspaceLock.Read(_directory));
    }

    /// <summary>Ein anderer Computer ändert die Datei (wie nach einer Synchronisation).</summary>
    private async Task ChangeCanonicalElsewhereAsync()
    {
        await using var connection = SqlCipherWorkspaceDatabase.OpenConnection(_directory, Password);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = "INSERT INTO app_metadata(key, value) VALUES ('anderswo', 'erfunden');";
        await command.ExecuteNonQueryAsync();
    }

    private async Task<string?> CanonicalScalarAsync(string sql)
    {
        await using var connection = SqlCipherWorkspaceDatabase.OpenConnection(_directory, Password);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        var value = await command.ExecuteScalarAsync();
        return value is null ? null : Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture);
    }

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }
}

/// <summary>Uhr, die der Test vorstellen kann; Zeitgeber laufen weiter mit der echten Zeit.</summary>
internal sealed class AdjustableTime(DateTimeOffset start) : TimeProvider
{
    private DateTimeOffset _now = start;

    public override DateTimeOffset GetUtcNow() => _now;

    public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;

    public void Advance(TimeSpan span) => _now += span;
}

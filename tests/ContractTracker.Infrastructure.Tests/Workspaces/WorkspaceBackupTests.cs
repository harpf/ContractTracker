using ContractTracker.Application.Workspaces;
using ContractTracker.Domain.Contracts;
using ContractTracker.Infrastructure.Workspaces;

namespace ContractTracker.Infrastructure.Tests.Workspaces;

/// <summary>Sicherungen nach docs/03-betrieb.md; nur erfundene Daten.</summary>
public sealed class WorkspaceBackupTests : IDisposable
{
    private const string Password = "correct horse battery staple";

    private readonly string _root = Path.Combine(Path.GetTempPath(), "ContractTracker.Tests", Guid.NewGuid().ToString("N"));
    private readonly AdjustableTime _time = new(new DateTimeOffset(2026, 12, 30, 9, 0, 0, TimeSpan.Zero));

    private string Workspace => Path.Combine(_root, "arbeitsbereich");

    private SqlCipherWorkspaceDatabase Database => TestWorkspace.NewDatabase("ERFUNDENER-RECHNER", _time);

    private static Contract NewContract(string title) => Contract.CreateNew("Erfundener Partner AG", title);

    [Fact]
    public async Task FirstChangeOfTheDay_CreatesOneVerifiedBackup()
    {
        await using var session = await Database.CreateAsync(Workspace, Password);

        await session.Contracts.SaveAsync(NewContract("Erfundener Vertrag"));
        await session.Contracts.SaveAsync(NewContract("Erfundener Zweitvertrag"));

        var backup = Assert.Single(await session.Backups.ListAsync());
        Assert.Equal(BackupReason.Daily, backup.Reason);
        Assert.True(File.Exists(backup.Path));
        Assert.True(File.Exists(backup.Path + ".json"));
        Assert.Equal(WorkspaceCoordinator.HashFile(backup.Path), backup.Sha256);
        Assert.Equal(5, backup.SchemaVersion);
        Assert.Null(session.Backups.LastAutomaticError);

        _time.Advance(TimeSpan.FromDays(1));
        await session.Contracts.SaveAsync(NewContract("Erfundener Drittvertrag"));
        Assert.Equal(2, (await session.Backups.ListAsync()).Count);
    }

    [Fact]
    public async Task Backup_IsEncrypted_NoReadableContractData()
    {
        await using var session = await Database.CreateAsync(Workspace, Password);
        await session.Contracts.SaveAsync(NewContract("Erfundener Klartexttitel"));

        var backup = (await session.Backups.ListAsync()).Single();
        var bytes = await File.ReadAllBytesAsync(backup.Path);

        Assert.DoesNotContain("Erfundener Klartexttitel", System.Text.Encoding.UTF8.GetString(bytes), StringComparison.Ordinal);
        Assert.DoesNotContain("SQLite format 3", System.Text.Encoding.ASCII.GetString(bytes, 0, 16), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Retention_ByCount_KeepsTheNewest()
    {
        await using var session = await Database.CreateAsync(Workspace, Password);
        await session.Backups.SaveRetentionAsync(new BackupRetention(KeepCount: 2, KeepDays: 30));

        for (var i = 0; i < 4; i++)
        {
            _time.Advance(TimeSpan.FromMinutes(1));
            await session.Backups.CreateAsync(BackupReason.Manual);
        }

        var backups = await session.Backups.ListAsync();
        Assert.Equal(2, backups.Count);
        Assert.Equal(_time.GetUtcNow(), backups[0].CreatedUtc);
        Assert.Equal(new BackupRetention(2, 30), await session.Backups.GetRetentionAsync());
    }

    [Fact]
    public async Task Retention_ByAge_RemovesOld_ButNeverTheNewest()
    {
        await using var session = await Database.CreateAsync(Workspace, Password);
        await session.Backups.SaveRetentionAsync(new BackupRetention(KeepCount: 50, KeepDays: 7));
        await session.Backups.CreateAsync(BackupReason.Manual);

        _time.Advance(TimeSpan.FromDays(8));
        await session.Backups.CreateAsync(BackupReason.Manual);

        var remaining = Assert.Single(await session.Backups.ListAsync());
        Assert.Equal(_time.GetUtcNow(), remaining.CreatedUtc);
    }

    [Fact]
    public async Task Retention_RejectsInvalidValues()
    {
        await using var session = await Database.CreateAsync(Workspace, Password);

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => session.Backups.SaveRetentionAsync(new BackupRetention(0, 7)));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => session.Backups.SaveRetentionAsync(new BackupRetention(5, 0)));
        Assert.Equal(BackupRetention.Default, await session.Backups.GetRetentionAsync());
    }

    [Fact]
    public async Task Retention_IsStoredInTheWorkspace_ForAllComputers()
    {
        await using (var session = await Database.CreateAsync(Workspace, Password))
        {
            await session.Backups.SaveRetentionAsync(new BackupRetention(3, 14));
        }

        await using var other = await TestWorkspace.NewDatabase("ERFUNDENER-RECHNER-B", _time).OpenAsync(Workspace, Password);
        Assert.Equal(new BackupRetention(3, 14), await other.Backups.GetRetentionAsync());
    }

    [Fact]
    public async Task AdditionalLocation_ReceivesBackupAndAttachments()
    {
        var additional = Path.Combine(_root, "zusatz");
        Directory.CreateDirectory(additional);
        await using var session = await Database.CreateAsync(Workspace, Password);
        var contract = NewContract("Erfundener Vertrag");
        await session.Contracts.SaveAsync(contract);
        var source = Path.Combine(_root, "erfunden.txt");
        await File.WriteAllTextAsync(source, "Erfundener Inhalt");
        await session.Attachments.AddAsync(contract.Id, source);

        session.Backups.AdditionalLocation = additional;
        await session.Backups.CreateAsync(BackupReason.Manual);

        var copies = (await session.Backups.ListAsync()).Where(backup => backup.IsAdditionalLocation).ToArray();
        var copy = Assert.Single(copies);
        Assert.StartsWith(additional, copy.Path, StringComparison.Ordinal);
        Assert.Equal(WorkspaceCoordinator.HashFile(copy.Path), copy.Sha256);
        var attachments = Path.Combine(Path.GetDirectoryName(Path.GetDirectoryName(copy.Path)!)!, "Anhaenge");
        Assert.Single(Directory.EnumerateFiles(attachments, "*.cta"));
        Assert.NotNull(session.Backups.AdditionalStatus.LastSuccessUtc);
        Assert.Null(session.Backups.AdditionalStatus.LastError);
    }

    [Fact]
    public async Task UnreachableAdditionalLocation_KeepsLocalBackup_AndReportsError()
    {
        await using var session = await Database.CreateAsync(Workspace, Password);
        session.Backups.AdditionalLocation = Path.Combine(_root, "gibt-es-nicht");

        var backup = await session.Backups.CreateAsync(BackupReason.Manual);

        Assert.True(File.Exists(backup.Path));
        Assert.NotNull(session.Backups.AdditionalStatus.LastError);
        Assert.Null(session.Backups.AdditionalStatus.LastSuccessUtc);
    }

    [Fact]
    public async Task Restore_IntoEmptyFolder_GivesAWorkingWorkspace()
    {
        await using var session = await Database.CreateAsync(Workspace, Password);
        var contract = NewContract("Erfundener Vertrag");
        await session.Contracts.SaveAsync(contract);
        var source = Path.Combine(_root, "erfunden.txt");
        await File.WriteAllTextAsync(source, "Erfundener Inhalt");
        await session.Attachments.AddAsync(contract.Id, source);
        var backup = await session.Backups.CreateAsync(BackupReason.Manual);

        var target = Path.Combine(_root, "wiederhergestellt");
        var result = await session.Backups.RestoreAsync(backup, target);

        Assert.Equal(1, result.ContractCount);
        Assert.Equal(1, result.AttachmentCount);
        Assert.Equal(0, result.MissingAttachmentCount);

        await using var restored = await TestWorkspace.NewDatabase("ERFUNDENER-RECHNER-B", _time).OpenAsync(target, Password);
        var restoredContract = Assert.Single(await restored.Contracts.ListAsync());
        Assert.Equal("Erfundener Vertrag", restoredContract.Title);
        var attachment = Assert.Single(await restored.Attachments.ListAsync(restoredContract.Id));
        await using var exported = new MemoryStream();
        await restored.Attachments.ExportAsync(attachment.Attachment.Id, exported);
        Assert.Equal("Erfundener Inhalt", System.Text.Encoding.UTF8.GetString(exported.ToArray()));
    }

    [Fact]
    public async Task Restore_RefusesNonEmptyFolder_AndDamagedBackup()
    {
        await using var session = await Database.CreateAsync(Workspace, Password);
        var backup = await session.Backups.CreateAsync(BackupReason.Manual);

        var occupied = Path.Combine(_root, "belegt");
        Directory.CreateDirectory(occupied);
        await File.WriteAllTextAsync(Path.Combine(occupied, "datei.txt"), "erfunden");
        await Assert.ThrowsAsync<WorkspaceException>(() => session.Backups.RestoreAsync(backup, occupied));

        await using (var stream = new FileStream(backup.Path, FileMode.Open, FileAccess.Write))
        {
            stream.Seek(5000, SeekOrigin.Begin);
            stream.WriteByte(0x42);
        }

        await Assert.ThrowsAsync<WorkspaceException>(() => session.Backups.RestoreAsync(backup, Path.Combine(_root, "leer")));
    }

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }
}

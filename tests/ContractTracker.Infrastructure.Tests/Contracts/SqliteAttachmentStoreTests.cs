using System.Text;
using ContractTracker.Application.Workspaces;
using ContractTracker.Domain.Contracts;
using ContractTracker.Infrastructure.Contracts;
using ContractTracker.Infrastructure.Workspaces;

namespace ContractTracker.Infrastructure.Tests.Contracts;

public sealed class SqliteAttachmentStoreTests : IAsyncLifetime
{
    private const string Password = "correct horse battery staple";
    private const string Marker = "ERFUNDENER-ANHANG-KLARTEXT-7c1e";

    private readonly string _root = Path.Combine(Path.GetTempPath(), "ContractTracker.Tests", Guid.NewGuid().ToString("N"));
    private readonly SqlCipherWorkspaceDatabase _database = new(TimeProvider.System, "ERFUNDENER-RECHNER");
    private IWorkspaceSession _session = null!;
    private Contract _contract = null!;

    private string Workspace => Path.Combine(_root, "ws");
    private string AttachmentFolder => Path.Combine(Workspace, SqliteAttachmentStore.FolderName);

    public async Task InitializeAsync()
    {
        _session = await _database.CreateAsync(Workspace, Password);
        _contract = Contract.CreateNew("Erfundener Partner AG", "Erfundener Vertrag");
        await _session.Contracts.SaveAsync(_contract);
    }

    public async Task DisposeAsync()
    {
        await _session.DisposeAsync();
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    private string CreateSourceFile(string name, string content)
    {
        var folder = Path.Combine(_root, "quelle");
        Directory.CreateDirectory(folder);
        var path = Path.Combine(folder, name);
        File.WriteAllText(path, content);
        return path;
    }

    [Fact]
    public async Task Add_StoresEncryptedCopyAndExportRestoresOriginal()
    {
        var source = CreateSourceFile("Erfundener Vertrag.pdf", $"%PDF-erfunden {Marker}");

        var attachment = await _session.Attachments.AddAsync(_contract.Id, source);

        var stored = Assert.Single(Directory.GetFiles(AttachmentFolder));
        Assert.DoesNotContain(Marker, Encoding.UTF8.GetString(await File.ReadAllBytesAsync(stored)), StringComparison.Ordinal);
        Assert.DoesNotContain("Erfundener Vertrag", Path.GetFileName(stored), StringComparison.Ordinal);

        using var exported = new MemoryStream();
        await _session.Attachments.ExportAsync(attachment.Id, exported);
        Assert.Equal(await File.ReadAllBytesAsync(source), exported.ToArray());
    }

    [Fact]
    public async Task List_ReturnsMetadataAndSurvivesNewSession()
    {
        var source = CreateSourceFile("Anhang.txt", "erfunden");
        var attachment = await _session.Attachments.AddAsync(_contract.Id, source);
        await _session.DisposeAsync();

        _session = await _database.OpenAsync(Workspace, Password);

        var listed = Assert.Single(await _session.Attachments.ListAsync(_contract.Id));
        Assert.Equal(attachment, listed.Attachment);
        Assert.False(listed.IsMissing);
        Assert.Equal("Anhang.txt", listed.Attachment.FileName);
        Assert.Equal(8, listed.Attachment.SizeBytes);

        using var exported = new MemoryStream();
        await _session.Attachments.ExportAsync(attachment.Id, exported);
        Assert.Equal("erfunden", Encoding.UTF8.GetString(exported.ToArray()));
    }

    [Fact]
    public async Task Export_TamperedFile_IsRejected()
    {
        var attachment = await _session.Attachments.AddAsync(_contract.Id, CreateSourceFile("a.txt", "erfundener Inhalt"));
        var stored = Assert.Single(Directory.GetFiles(AttachmentFolder));
        var bytes = await File.ReadAllBytesAsync(stored);
        bytes[^1] ^= 0xFF;
        await File.WriteAllBytesAsync(stored, bytes);

        var exception = await Assert.ThrowsAsync<WorkspaceException>(() =>
            _session.Attachments.ExportAsync(attachment.Id, Stream.Null));

        Assert.Contains("beschädigt", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task List_MissingFile_IsMarkedAndExportExplains()
    {
        var attachment = await _session.Attachments.AddAsync(_contract.Id, CreateSourceFile("a.txt", "erfunden"));
        File.Delete(Assert.Single(Directory.GetFiles(AttachmentFolder)));

        Assert.True(Assert.Single(await _session.Attachments.ListAsync(_contract.Id)).IsMissing);
        var exception = await Assert.ThrowsAsync<WorkspaceException>(() =>
            _session.Attachments.ExportAsync(attachment.Id, Stream.Null));
        Assert.Contains("fehlt", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Delete_RemovesFileAndRecordAndLogsBothActions()
    {
        var attachment = await _session.Attachments.AddAsync(_contract.Id, CreateSourceFile("Beleg.pdf", "erfunden"));

        await _session.Attachments.DeleteAsync(attachment.Id);

        Assert.Empty(await _session.Attachments.ListAsync(_contract.Id));
        Assert.Empty(Directory.GetFiles(AttachmentFolder));
        var log = await _session.Contracts.GetChangeLogAsync(_contract.Id);
        Assert.Contains(log, entry => entry.Action == "Datei hinzugefügt" && entry.NewValue == "Beleg.pdf");
        Assert.Contains(log, entry => entry.Action == "Datei entfernt" && entry.OldValue == "Beleg.pdf");
    }

    [Fact]
    public async Task Add_ToUnsavedContract_IsRejected()
    {
        var exception = await Assert.ThrowsAsync<WorkspaceException>(() =>
            _session.Attachments.AddAsync(Guid.NewGuid(), CreateSourceFile("a.txt", "erfunden")));

        Assert.Contains("zuerst speichern", exception.Message, StringComparison.Ordinal);
        Assert.False(Directory.Exists(AttachmentFolder) && Directory.GetFiles(AttachmentFolder).Length > 0);
    }

    [Fact]
    public async Task ExtractForViewing_WritesOriginalNameAndIsRemovedWithSession()
    {
        var attachment = await _session.Attachments.AddAsync(_contract.Id, CreateSourceFile("Ansicht.txt", "erfunden"));

        var path = await _session.Attachments.ExtractForViewingAsync(attachment.Id);

        Assert.Equal("Ansicht.txt", Path.GetFileName(path));
        Assert.Equal("erfunden", await File.ReadAllTextAsync(path));
        await _session.DisposeAsync();
        Assert.False(File.Exists(path));
        _session = await _database.OpenAsync(Workspace, Password);
    }

    [Theory]
    [InlineData("../../etc/passwd", "passwd")]
    [InlineData(@"C:\temp\Vertrag.pdf", "Vertrag.pdf")]
    [InlineData("a:b*c?.pdf", "a_b_c_.pdf")]
    [InlineData("C:Vertrag.pdf", "C_Vertrag.pdf")]
    [InlineData(@"\\server\freigabe\Beleg 2026.pdf", "Beleg 2026.pdf")]
    [InlineData("Mac-Datei: Version 2.pdf", "Mac-Datei_ Version 2.pdf")]
    [InlineData("...", "Anhang")]
    public void SafeFileName_RemovesPathsAndInvalidCharacters(string input, string expected)
    {
        Assert.Equal(expected, SqliteAttachmentStore.SafeFileName(input));
    }
}

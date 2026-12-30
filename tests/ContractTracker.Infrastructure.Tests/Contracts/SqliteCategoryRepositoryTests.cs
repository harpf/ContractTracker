using ContractTracker.Application.Contracts;
using ContractTracker.Application.Workspaces;
using ContractTracker.Domain.Contracts;
using ContractTracker.Infrastructure.Workspaces;

namespace ContractTracker.Infrastructure.Tests.Contracts;

public sealed class SqliteCategoryRepositoryTests : IAsyncLifetime
{
    private const string Password = "correct horse battery staple";

    private readonly string _directory = Path.Combine(
        Path.GetTempPath(),
        "ContractTracker.Tests",
        Guid.NewGuid().ToString("N"));

    private readonly SqlCipherWorkspaceDatabase _database = TestWorkspace.NewDatabase();
    private IWorkspaceSession _session = null!;

    public async Task InitializeAsync() => _session = await _database.CreateAsync(_directory, Password);

    public async Task DisposeAsync()
    {
        await _session.DisposeAsync();
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }

    [Fact]
    public async Task SaveAndList_RoundTripsNameAndColor()
    {
        var category = Category.Create(Guid.NewGuid(), "Erfundene Software", CategoryColor.Violet);

        await _session.Categories.SaveAsync(category);

        Assert.Equal(category, Assert.Single(await _session.Categories.ListAsync()));
    }

    [Fact]
    public async Task Save_ExistingId_UpdatesNameAndColor()
    {
        var id = Guid.NewGuid();
        await _session.Categories.SaveAsync(Category.Create(id, "Alt", CategoryColor.Teal));

        await _session.Categories.SaveAsync(Category.Create(id, "Neu", CategoryColor.Rose));

        var category = Assert.Single(await _session.Categories.ListAsync());
        Assert.Equal("Neu", category.Name);
        Assert.Equal(CategoryColor.Rose, category.Color);
    }

    [Fact]
    public async Task Save_DuplicateNameIgnoringCase_IsRejected()
    {
        await _session.Categories.SaveAsync(Category.Create(Guid.NewGuid(), "Erfundene Software", CategoryColor.Teal));

        await Assert.ThrowsAsync<ContractValidationException>(() =>
            _session.Categories.SaveAsync(Category.Create(Guid.NewGuid(), "erfundene software", CategoryColor.Blue)));
    }

    [Fact]
    public async Task Contract_KeepsAssignedBadgesAcrossSessions()
    {
        var software = Category.Create(Guid.NewGuid(), "Erfundene Software", CategoryColor.Blue);
        var facility = Category.Create(Guid.NewGuid(), "Erfundene Liegenschaft", CategoryColor.Amber);
        await _session.Categories.SaveAsync(software);
        await _session.Categories.SaveAsync(facility);
        var contract = Contract.CreateNew("Erfundener Partner AG", "Erfundener Vertrag") with
        {
            CategoryIds = [software.Id, facility.Id],
        };
        await _session.Contracts.SaveAsync(contract);
        await _session.DisposeAsync();

        _session = await _database.OpenAsync(_directory, Password);

        var loaded = Assert.Single(await _session.Contracts.ListAsync());
        Assert.Equal([facility.Id, software.Id], loaded.CategoryIds);
    }

    [Fact]
    public async Task SaveContract_WithDeletedBadge_SkipsItInsteadOfFailing()
    {
        var contract = Contract.CreateNew("Erfundener Partner AG", "Erfundener Vertrag") with
        {
            CategoryIds = [Guid.NewGuid()],
        };

        await _session.Contracts.SaveAsync(contract);

        Assert.Empty((await _session.Contracts.GetAsync(contract.Id))!.CategoryIds);
    }

    [Fact]
    public async Task Delete_RemovesBadgeFromContracts()
    {
        var software = Category.Create(Guid.NewGuid(), "Erfundene Software", CategoryColor.Blue);
        await _session.Categories.SaveAsync(software);
        var contract = Contract.CreateNew("Erfundener Partner AG", "Erfundener Vertrag") with { CategoryIds = [software.Id] };
        await _session.Contracts.SaveAsync(contract);

        await _session.Categories.DeleteAsync(software.Id);

        Assert.Empty(await _session.Categories.ListAsync());
        Assert.Empty((await _session.Contracts.GetAsync(contract.Id))!.CategoryIds);
    }
}

using ContractTracker.Domain.Contracts;

namespace ContractTracker.Domain.Tests.Contracts;

public sealed class CategoryTests
{
    [Fact]
    public void Create_TrimsName()
    {
        var category = Category.Create(Guid.NewGuid(), "  Erfundene Kategorie ", CategoryColor.Blue);

        Assert.Equal("Erfundene Kategorie", category.Name);
        Assert.Equal(CategoryColor.Blue, category.Color);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_RequiresName(string name)
    {
        Assert.Throws<ArgumentException>(() => Category.Create(Guid.NewGuid(), name, CategoryColor.Teal));
    }

    [Fact]
    public void Create_RejectsTooLongName()
    {
        Assert.Throws<ArgumentException>(() =>
            Category.Create(Guid.NewGuid(), new string('x', Category.MaxNameLength + 1), CategoryColor.Teal));
    }
}

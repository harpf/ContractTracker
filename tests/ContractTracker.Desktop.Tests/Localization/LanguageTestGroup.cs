using ContractTracker.Domain.Localization;

namespace ContractTracker.Desktop.Tests.Localization;

/// <summary>
/// Die App-Sprache ist global. Tests, die sie umstellen, laufen deshalb nacheinander und
/// stellen am Ende wieder Deutsch ein.
/// </summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class LanguageTestGroup
{
    public const string Name = "App-Sprache";
}

public abstract class LanguageTestBase : IDisposable
{
    public void Dispose()
    {
        TextCulture.Set(AppLanguage.German);
        GC.SuppressFinalize(this);
    }
}

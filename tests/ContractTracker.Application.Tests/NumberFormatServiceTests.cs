using ContractTracker.Application.Formatting;

namespace ContractTracker.Application.Tests;

public sealed class NumberFormatServiceTests
{
    [Fact]
    public void FormatMoney_UsesSwissFormat()
    {
        var result = NumberFormatService.FormatMoney(1234.50m, "CHF", NumberFormatPreference.Switzerland);

        Assert.Equal("CHF 1’234.50", result);
    }

    [Fact]
    public void FormatMoney_UsesGermanFormat()
    {
        var result = NumberFormatService.FormatMoney(1234.50m, "CHF", NumberFormatPreference.Germany);

        Assert.Equal("1.234,50 CHF", result);
    }

    [Theory]
    [InlineData("1’234.50", NumberFormatPreference.Switzerland, 1234.50)]
    [InlineData("1'234.50", NumberFormatPreference.Switzerland, 1234.50)]
    [InlineData("1234.50", NumberFormatPreference.Switzerland, 1234.50)]
    [InlineData("79.90", NumberFormatPreference.Switzerland, 79.90)]
    [InlineData(" 12 ", NumberFormatPreference.Switzerland, 12)]
    [InlineData("1’234’567", NumberFormatPreference.Switzerland, 1234567)]
    [InlineData("1.234,50", NumberFormatPreference.Germany, 1234.50)]
    [InlineData("1234,50", NumberFormatPreference.Germany, 1234.50)]
    [InlineData("79,90", NumberFormatPreference.Germany, 79.90)]
    [InlineData("1.234", NumberFormatPreference.Germany, 1234)]
    [InlineData("-5", NumberFormatPreference.Germany, -5)]
    public void TryParseDecimal_AcceptsValidInput(
        string input,
        NumberFormatPreference preference,
        decimal expected)
    {
        Assert.True(NumberFormatService.TryParseDecimal(input, preference, out var value));
        Assert.Equal(expected, value);
    }

    // Diese Eingaben wurden vorher still falsch gelesen, etwa „79.90" im deutschen
    // Format als 7990. Lieber ablehnen als einen falschen Betrag speichern.
    [Theory]
    [InlineData("79.90", NumberFormatPreference.Germany)]
    [InlineData("1.2.3,4", NumberFormatPreference.Germany)]
    [InlineData("1.23,4", NumberFormatPreference.Germany)]
    [InlineData("1234.50", NumberFormatPreference.Germany)]
    [InlineData("79,90", NumberFormatPreference.Switzerland)]
    [InlineData("1’23.50", NumberFormatPreference.Switzerland)]
    [InlineData("12’34’567", NumberFormatPreference.Switzerland)]
    [InlineData("", NumberFormatPreference.Switzerland)]
    [InlineData("   ", NumberFormatPreference.Germany)]
    [InlineData(null, NumberFormatPreference.Germany)]
    [InlineData("1e3", NumberFormatPreference.Switzerland)]
    [InlineData("CHF 12", NumberFormatPreference.Switzerland)]
    public void TryParseDecimal_RejectsAmbiguousOrInvalidInput(
        string? input,
        NumberFormatPreference preference)
    {
        Assert.False(NumberFormatService.TryParseDecimal(input, preference, out _));
    }
}

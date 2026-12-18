using System.Text;
using ContractTracker.Application.Calendar;
using ContractTracker.Infrastructure.Calendar;

namespace ContractTracker.Infrastructure.Tests.Calendar;

public sealed class IcsCalendarFileWriterTests
{
    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private static readonly IcsCalendarFileWriter Writer =
        new(new FixedTimeProvider(new DateTimeOffset(2026, 12, 8, 9, 30, 0, TimeSpan.FromHours(1))));

    [Fact]
    public void Write_CreatesAllDayEventWithUtcStamp()
    {
        var ics = Writer.Write([new CalendarEvent("abc@contracttracker", new DateOnly(2026, 9, 30), "Kündigungstermin: Erfundene Lizenz", "Erfundene Beschreibung")]);

        Assert.StartsWith("BEGIN:VCALENDAR\r\nVERSION:2.0\r\n", ics, StringComparison.Ordinal);
        Assert.EndsWith("END:VCALENDAR\r\n", ics, StringComparison.Ordinal);
        Assert.Contains("UID:abc@contracttracker\r\n", ics, StringComparison.Ordinal);
        Assert.Contains("DTSTART;VALUE=DATE:20260930\r\n", ics, StringComparison.Ordinal);
        Assert.Contains("DTEND;VALUE=DATE:20261001\r\n", ics, StringComparison.Ordinal);
        Assert.Contains("DTSTAMP:20261208T083000Z\r\n", ics, StringComparison.Ordinal);
        Assert.Contains("SUMMARY:Kündigungstermin: Erfundene Lizenz\r\n", ics, StringComparison.Ordinal);
    }

    [Fact]
    public void Write_UsesOnlyCrLfLineEndings()
    {
        var ics = Writer.Write([new CalendarEvent("a", new DateOnly(2026, 1, 1), "Titel", "Zeile 1\nZeile 2")]);

        Assert.DoesNotContain("\n", ics.Replace("\r\n", string.Empty, StringComparison.Ordinal), StringComparison.Ordinal);
        Assert.Contains(@"DESCRIPTION:Zeile 1\nZeile 2", ics, StringComparison.Ordinal);
    }

    [Fact]
    public void Write_EscapesSpecialCharacters()
    {
        var ics = Writer.Write([new CalendarEvent("a", new DateOnly(2026, 1, 1), @"A, B; C\D", "x")]);

        Assert.Contains(@"SUMMARY:A\, B\; C\\D", ics, StringComparison.Ordinal);
    }

    [Fact]
    public void Write_FoldsLongLinesAtSeventyFiveOctetsWithoutSplittingUmlauts()
    {
        var longTitle = string.Concat(Enumerable.Repeat("Kündigungsfrist äöü ", 10));
        var ics = Writer.Write([new CalendarEvent("a", new DateOnly(2026, 1, 1), longTitle, "x")]);

        var lines = ics.Split("\r\n");
        Assert.All(lines, line => Assert.True(Encoding.UTF8.GetByteCount(line) <= 75, $"Zeile zu lang: {line}"));

        var unfolded = ics.Replace("\r\n ", string.Empty, StringComparison.Ordinal);
        Assert.Contains($"SUMMARY:{longTitle}\r\n", unfolded, StringComparison.Ordinal);
    }

    [Fact]
    public void Write_SameInput_ProducesSameUid()
    {
        var calendarEvent = new CalendarEvent("stabil@contracttracker", new DateOnly(2026, 9, 30), "T", "D");

        var first = Writer.Write([calendarEvent]);
        var second = Writer.Write([calendarEvent]);

        Assert.Equal(first, second);
    }
}

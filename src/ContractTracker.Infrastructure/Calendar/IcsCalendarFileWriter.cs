using System.Globalization;
using System.Text;
using ContractTracker.Application.Calendar;

namespace ContractTracker.Infrastructure.Calendar;

/// <summary>
/// Schreibt Kalendereinträge als iCalendar (RFC 5545). Termine sind ganztägig
/// (<c>VALUE=DATE</c>) und damit unabhängig von Zeitzonen; der Zeitstempel steht in UTC.
/// </summary>
public sealed class IcsCalendarFileWriter : ICalendarFileWriter
{
    private const int MaxLineOctets = 75;

    private readonly TimeProvider _timeProvider;

    public IcsCalendarFileWriter()
        : this(TimeProvider.System)
    {
    }

    public IcsCalendarFileWriter(TimeProvider timeProvider)
    {
        _timeProvider = timeProvider;
    }

    public string FileExtension => "ics";

    public string Write(IEnumerable<CalendarEvent> events)
    {
        ArgumentNullException.ThrowIfNull(events);

        var stamp = _timeProvider.GetUtcNow().UtcDateTime.ToString("yyyyMMdd'T'HHmmss'Z'", CultureInfo.InvariantCulture);
        var builder = new StringBuilder();

        AppendLine(builder, "BEGIN:VCALENDAR");
        AppendLine(builder, "VERSION:2.0");
        AppendLine(builder, "PRODID:-//LevITec by Zauner//ContractTracker//DE");
        AppendLine(builder, "CALSCALE:GREGORIAN");
        AppendLine(builder, "METHOD:PUBLISH");

        foreach (var calendarEvent in events)
        {
            AppendLine(builder, "BEGIN:VEVENT");
            AppendLine(builder, $"UID:{Escape(calendarEvent.Uid)}");
            AppendLine(builder, $"DTSTAMP:{stamp}");
            AppendLine(builder, $"DTSTART;VALUE=DATE:{FormatDate(calendarEvent.Date)}");
            AppendLine(builder, $"DTEND;VALUE=DATE:{FormatDate(calendarEvent.Date.AddDays(1))}");
            AppendLine(builder, $"SUMMARY:{Escape(calendarEvent.Summary)}");
            AppendLine(builder, $"DESCRIPTION:{Escape(calendarEvent.Description)}");
            AppendLine(builder, "TRANSP:TRANSPARENT");
            AppendLine(builder, "END:VEVENT");
        }

        AppendLine(builder, "END:VCALENDAR");
        return builder.ToString();
    }

    private static string FormatDate(DateOnly date) =>
        date.ToString("yyyyMMdd", CultureInfo.InvariantCulture);

    // RFC 5545, 3.3.11: Backslash, Semikolon, Komma und Zeilenumbruch maskieren.
    private static string Escape(string value) => value
        .Replace("\\", "\\\\", StringComparison.Ordinal)
        .Replace(";", "\\;", StringComparison.Ordinal)
        .Replace(",", "\\,", StringComparison.Ordinal)
        .Replace("\r\n", "\\n", StringComparison.Ordinal)
        .Replace("\n", "\\n", StringComparison.Ordinal)
        .Replace("\r", "\\n", StringComparison.Ordinal);

    // RFC 5545, 3.1: Zeilen mit mehr als 75 Oktetten falten, ohne UTF-8-Zeichen zu trennen.
    private static void AppendLine(StringBuilder builder, string line)
    {
        var octets = 0;
        var limit = MaxLineOctets;
        var enumerator = StringInfo.GetTextElementEnumerator(line);
        while (enumerator.MoveNext())
        {
            var element = enumerator.GetTextElement();
            var size = Encoding.UTF8.GetByteCount(element);
            if (octets + size > limit)
            {
                builder.Append("\r\n ");
                octets = 0;
                limit = MaxLineOctets - 1;
            }

            builder.Append(element);
            octets += size;
        }

        builder.Append("\r\n");
    }
}

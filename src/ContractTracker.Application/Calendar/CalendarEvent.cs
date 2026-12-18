namespace ContractTracker.Application.Calendar;

/// <summary>
/// Ganztägiger Kalendereintrag. Die UID bleibt für denselben Termin stabil, damit ein
/// erneuter Export keinen zusätzlichen Termin vortäuscht.
/// </summary>
public sealed record CalendarEvent(
    string Uid,
    DateOnly Date,
    string Summary,
    string Description);

public interface ICalendarFileWriter
{
    string FileExtension { get; }

    string Write(IEnumerable<CalendarEvent> events);
}

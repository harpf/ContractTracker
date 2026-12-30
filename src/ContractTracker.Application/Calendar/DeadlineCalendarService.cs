using ContractTracker.Application.Localization;
using ContractTracker.Domain.Contracts;

namespace ContractTracker.Application.Calendar;

public static class DeadlineCalendarService
{
    /// <summary>
    /// Erstellt Kalendereinträge für Kündigungstermine. Verträge ohne gesicherten Termin
    /// werden ausgelassen. Titel und Beschreibung enthalten bewusst weder Partner noch
    /// Beträge (PRD 11.2).
    /// </summary>
    public static IReadOnlyList<CalendarEvent> CreateNoticeDeadlineEvents(IEnumerable<Contract> contracts)
    {
        return contracts
            .Select(contract => (Contract: contract, Result: NoticeDeadlineCalculator.Calculate(contract)))
            .Where(entry => entry.Result.Deadline.HasValue)
            .Select(entry => new CalendarEvent(
                $"{entry.Contract.Id:N}-kuendigung@contracttracker",
                entry.Result.Deadline!.Value,
                ApplicationTexts.Format("Calendar.Summary", entry.Contract.Title),
                entry.Result.Kind == NoticeDeadlineKind.Manual
                    ? ApplicationTexts.Get("Calendar.Description.Manual")
                    : ApplicationTexts.Get("Calendar.Description.Calculated")))
            .OrderBy(calendarEvent => calendarEvent.Date)
            .ToArray();
    }
}

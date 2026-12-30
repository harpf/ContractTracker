using ContractTracker.Application.Localization;
using ContractTracker.Domain.Contracts;

namespace ContractTracker.Application.Contracts;

public enum TimelineEntryState
{
    /// <summary>Laufzeitende bekannt und heute oder später.</summary>
    Running,

    /// <summary>Unbefristet; es gibt bewusst kein Ende.</summary>
    OpenEnded,

    /// <summary>Laufzeitende nicht erfasst; es wird kein Ende angenommen.</summary>
    EndUnknown,
}

/// <summary>
/// Eine Zeile der Timeline. Die Anteile beziehen sich auf den Zeitraum von heute bis
/// zum Ende des gewählten Ausschnitts (0 = heute, 1 = Ende des Ausschnitts).
/// </summary>
public sealed record TimelineEntry(
    Contract Contract,
    TimelineEntryState State,
    DateOnly? TermEnd,
    int? DaysRemaining,
    CalendarSpan? Remaining,
    double BarStart,
    double BarEnd,
    bool ContinuesBeyondRange,
    double? NoticeMarker,
    NoticeDeadlineResult Notice);

/// <summary>Gruppe je Badge; <see cref="Category"/> ist leer für Verträge ohne Badge.</summary>
public sealed record TimelineGroup(
    Category? Category,
    string Label,
    IReadOnlyList<TimelineEntry> Entries,
    DateOnly? NextTermEnd);

public sealed record TimelineTick(double Position, DateOnly Date);

public sealed record Timeline(
    DateOnly Today,
    DateOnly RangeEnd,
    IReadOnlyList<TimelineTick> Ticks,
    IReadOnlyList<TimelineGroup> Groups);

public static class ContractTimelineService
{
    public static string WithoutCategory => ApplicationTexts.Get("Timeline.WithoutCategory");

    /// <summary>
    /// Baut die Timeline der Verträge, die heute noch gelten. Ausgelaufene und
    /// archivierte Verträge sowie Verträge mit vergangenem Laufzeitende fehlen. Gekündigte
    /// Verträge bleiben bis zu ihrem Laufzeitende sichtbar. Ein Vertrag mit mehreren
    /// Badges erscheint in jeder dieser Gruppen.
    /// </summary>
    public static Timeline Create(
        IEnumerable<Contract> contracts,
        IEnumerable<Category> categories,
        DateOnly today,
        int rangeMonths)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(rangeMonths, 1);

        var rangeEnd = today.AddMonths(rangeMonths);
        var totalDays = (double)(rangeEnd.DayNumber - today.DayNumber);

        double Position(DateOnly date) =>
            Math.Clamp((date.DayNumber - today.DayNumber) / totalDays, 0d, 1d);

        var entries = new List<TimelineEntry>();
        foreach (var contract in contracts)
        {
            if (contract.Status is ContractStatus.Expired or ContractStatus.Archived)
            {
                continue;
            }

            if (contract.TermEnd is { } end && end < today && !contract.IsOpenEnded)
            {
                continue;
            }

            var notice = NoticeDeadlineCalculator.Calculate(contract);
            double? noticeMarker = notice.Deadline is { } deadline && deadline >= today && deadline <= rangeEnd
                ? Position(deadline)
                : null;
            var barStart = contract.TermStart is { } start && start > today ? Position(start) : 0d;

            if (contract.IsOpenEnded)
            {
                entries.Add(new TimelineEntry(contract, TimelineEntryState.OpenEnded, null, null, null,
                    barStart, 1d, true, noticeMarker, notice));
            }
            else if (contract.TermEnd is { } termEnd)
            {
                entries.Add(new TimelineEntry(contract, TimelineEntryState.Running, termEnd,
                    termEnd.DayNumber - today.DayNumber,
                    CalendarSpan.Between(today, termEnd),
                    barStart, Position(termEnd), termEnd > rangeEnd, noticeMarker, notice));
            }
            else
            {
                entries.Add(new TimelineEntry(contract, TimelineEntryState.EndUnknown, null, null, null,
                    0d, 0d, false, noticeMarker, notice));
            }
        }

        var knownCategories = categories.ToDictionary(category => category.Id);
        var groups = entries
            .SelectMany(entry =>
            {
                var assigned = entry.Contract.CategoryIds
                    .Where(knownCategories.ContainsKey)
                    .Distinct()
                    .Select(id => (Category?)knownCategories[id])
                    .ToList();
                return (assigned.Count == 0 ? [null] : assigned).Select(category => (Category: category, Entry: entry));
            })
            .GroupBy(pair => pair.Category?.Id)
            .Select(group =>
            {
                var category = group.First().Category;
                return new TimelineGroup(
                    category,
                    category?.Name ?? WithoutCategory,
                    group
                        .Select(pair => pair.Entry)
                        .OrderBy(entry => entry.State)
                        .ThenBy(entry => entry.TermEnd)
                        .ThenBy(entry => entry.Contract.Title, StringComparer.CurrentCultureIgnoreCase)
                        .ToArray(),
                    group.Where(pair => pair.Entry.TermEnd.HasValue).Select(pair => pair.Entry.TermEnd).Min());
            })
            // Badges mit dem nächsten Laufzeitende zuerst, „Ohne Kategorie" zuletzt.
            .OrderBy(group => group.Category is null ? 1 : 0)
            .ThenBy(group => group.NextTermEnd ?? DateOnly.MaxValue)
            .ThenBy(group => group.Label, StringComparer.CurrentCultureIgnoreCase)
            .ToArray();

        return new Timeline(today, rangeEnd, CreateTicks(today, rangeEnd, rangeMonths, Position), groups);
    }

    // Markierungen jeweils am Monatsersten; bei langen Ausschnitten nur jedes Quartal.
    private static List<TimelineTick> CreateTicks(
        DateOnly today,
        DateOnly rangeEnd,
        int rangeMonths,
        Func<DateOnly, double> position)
    {
        var step = rangeMonths > 18 ? 3 : 1;
        var ticks = new List<TimelineTick>();
        var date = new DateOnly(today.Year, today.Month, 1).AddMonths(1);
        if (step == 3)
        {
            while ((date.Month - 1) % 3 != 0)
            {
                date = date.AddMonths(1);
            }
        }

        for (; date <= rangeEnd; date = date.AddMonths(step))
        {
            ticks.Add(new TimelineTick(position(date), date));
        }

        return ticks;
    }
}

/// <summary>
/// Kalendarischer Abstand in ganzen Monaten und restlichen Tagen.
/// </summary>
public sealed record CalendarSpan(int Months, int Days)
{
    public static CalendarSpan Between(DateOnly from, DateOnly to)
    {
        if (to < from)
        {
            throw new ArgumentOutOfRangeException(nameof(to), "Das Ende liegt vor dem Beginn.");
        }

        var months = (to.Year - from.Year) * 12 + to.Month - from.Month;
        if (from.AddMonths(months) > to)
        {
            months--;
        }

        return new CalendarSpan(months, to.DayNumber - from.AddMonths(months).DayNumber);
    }
}

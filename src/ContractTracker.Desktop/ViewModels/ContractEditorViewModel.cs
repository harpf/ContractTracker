using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ContractTracker.Application.Contracts;
using ContractTracker.Application.Formatting;
using ContractTracker.Domain.Contracts;
using ContractTracker.Domain.Costs;

namespace ContractTracker.Desktop.ViewModels;

/// <summary>
/// Bearbeitungsmaske für einen Vertrag. Rechnet bei jeder Eingabe den Kündigungstermin
/// neu, damit der Rechenweg vor dem Speichern sichtbar ist.
/// </summary>
public partial class ContractEditorViewModel : ViewModelBase
{
    private readonly Guid _id;
    private readonly Func<NumberFormatPreference> _numberFormat;
    private readonly Func<DateOnly> _today;
    private bool _isLoading;

    // Inhalt beim Laden bzw. letzten Speichern; „ungespeichert" heisst: Inhalt weicht davon ab.
    private string _baseline = string.Empty;

    public ContractEditorViewModel(
        Contract contract,
        bool isNew,
        IReadOnlyList<Category> categories,
        Func<NumberFormatPreference> numberFormat,
        Func<DateOnly> today)
    {
        _id = contract.Id;
        _numberFormat = numberFormat;
        _today = today;

        _isLoading = true;
        IsNew = isNew;
        PartnerName = contract.PartnerName;
        Title = contract.Title;
        Subject = contract.Subject ?? string.Empty;
        ContractNumber = contract.ContractNumber ?? string.Empty;
        Status = StatusOptions.First(option => option.Value == contract.Status);
        TermStart = ToDateTime(contract.TermStart);
        TermEnd = ToDateTime(contract.TermEnd);
        IsOpenEnded = contract.IsOpenEnded;
        NoticeValue = contract.NoticePeriod?.Value;
        NoticeUnit = UnitOptions.First(option => option.Value == (contract.NoticePeriod?.Unit ?? TimeUnit.Months));
        NoticeReference = ReferenceOptions.First(option => option.Value == contract.NoticeReference);
        NoticeReferenceDate = ToDateTime(contract.NoticeReferenceDate);
        RenewalType = RenewalOptions.First(option => option.Value == contract.RenewalType);
        RenewalValue = contract.RenewalPeriod?.Value;
        RenewalUnit = UnitOptions.First(option => option.Value == (contract.RenewalPeriod?.Unit ?? TimeUnit.Years));
        ManualDeadline = ToDateTime(contract.ManualNoticeDeadline);
        ManualReason = contract.ManualNoticeReason ?? string.Empty;
        Notes = contract.Notes ?? string.Empty;
        foreach (var item in contract.CostItems)
        {
            AddCostRow(item);
        }

        foreach (var category in categories)
        {
            var badge = new BadgeViewModel(category, contract.CategoryIds.Contains(category.Id));
            badge.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName == nameof(BadgeViewModel.IsSelected) && !_isLoading)
                {
                    UpdateDirty();
                }
            };
            CategoryBadges.Add(badge);
        }

        _isLoading = false;
        _baseline = Snapshot();
        IsDirty = isNew;
        Recalculate();
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Heading), nameof(CanAttach))]
    public partial bool IsNew { get; set; }

    /// <summary>Dateien lassen sich erst an einen gespeicherten Vertrag anhängen.</summary>
    public bool CanAttach => !IsNew;

    public Guid ContractId => _id;

    public string Heading => IsNew ? "Neuer Vertrag" : "Vertrag bearbeiten";

    public IReadOnlyList<SelectionOption<ContractStatus>> StatusOptions { get; } = Labels.Options<ContractStatus>(Labels.Status);
    public IReadOnlyList<SelectionOption<TimeUnit>> UnitOptions { get; } = Labels.Options<TimeUnit>(Labels.Unit);
    public IReadOnlyList<SelectionOption<NoticeReference?>> ReferenceOptions { get; } = Labels.OptionalOptions<NoticeReference>(Labels.Reference);
    public IReadOnlyList<SelectionOption<RenewalType?>> RenewalOptions { get; } = Labels.OptionalOptions<RenewalType>(Labels.Renewal);
    public IReadOnlyList<SelectionOption<BillingInterval>> BillingIntervalOptions { get; } = Labels.Options<BillingInterval>(Labels.Interval);
    public IReadOnlyList<SelectionOption<TaxTreatment>> TaxTreatmentOptions { get; } = Labels.Options<TaxTreatment>(Labels.Tax);

    [ObservableProperty] public partial bool IsDirty { get; set; }

    [ObservableProperty] public partial string PartnerName { get; set; } = string.Empty;
    [ObservableProperty] public partial string Title { get; set; } = string.Empty;
    [ObservableProperty] public partial string Subject { get; set; } = string.Empty;
    [ObservableProperty] public partial string ContractNumber { get; set; } = string.Empty;
    [ObservableProperty] public partial SelectionOption<ContractStatus> Status { get; set; } = null!;

    [ObservableProperty] public partial DateTime? TermStart { get; set; }
    [ObservableProperty] public partial DateTime? TermEnd { get; set; }
    [ObservableProperty] public partial bool IsOpenEnded { get; set; }

    [ObservableProperty] public partial decimal? NoticeValue { get; set; }
    [ObservableProperty] public partial SelectionOption<TimeUnit> NoticeUnit { get; set; } = null!;
    [ObservableProperty] public partial SelectionOption<NoticeReference?> NoticeReference { get; set; } = null!;
    [ObservableProperty] public partial DateTime? NoticeReferenceDate { get; set; }

    [ObservableProperty] public partial SelectionOption<RenewalType?> RenewalType { get; set; } = null!;
    [ObservableProperty] public partial decimal? RenewalValue { get; set; }
    [ObservableProperty] public partial SelectionOption<TimeUnit> RenewalUnit { get; set; } = null!;

    [ObservableProperty] public partial DateTime? ManualDeadline { get; set; }
    [ObservableProperty] public partial string ManualReason { get; set; } = string.Empty;
    [ObservableProperty] public partial string Notes { get; set; } = string.Empty;

    // Neue Kostenposition
    [ObservableProperty] public partial string NewCostDescription { get; set; } = string.Empty;
    [ObservableProperty] public partial string NewCostAmount { get; set; } = string.Empty;
    public IReadOnlyList<SelectionOption<string>> CurrencyOptions { get; } = CurrencyCatalog.Options;

    [ObservableProperty] public partial SelectionOption<string> NewCostCurrency { get; set; } = CurrencyCatalog.Find("CHF");
    [ObservableProperty] public partial SelectionOption<BillingInterval> NewCostInterval { get; set; } =
        new(BillingInterval.Yearly, Labels.Interval(BillingInterval.Yearly));
    [ObservableProperty] public partial SelectionOption<TaxTreatment> NewCostTax { get; set; } =
        new(TaxTreatment.Unspecified, Labels.Tax(TaxTreatment.Unspecified));
    [ObservableProperty] public partial string CostMessage { get; set; } = string.Empty;

    // Vorschau
    [ObservableProperty] public partial string DeadlineHeadline { get; set; } = string.Empty;
    [ObservableProperty] public partial string RenewalText { get; set; } = string.Empty;
    [ObservableProperty] public partial bool CanApplyRenewal { get; set; }

    public bool IsReferenceDateVisible => NoticeReference?.Value == Domain.Contracts.NoticeReference.SpecificDate;
    public bool IsRenewalPeriodVisible => RenewalType?.Value == Domain.Contracts.RenewalType.Automatic;

    public ObservableCollection<string> DeadlineSteps { get; } = [];
    public ObservableCollection<string> DeadlineHints { get; } = [];
    public ObservableCollection<EditorCostRow> CostRows { get; } = [];
    public ObservableCollection<string> ChangeLog { get; } = [];
    public ObservableCollection<BadgeViewModel> CategoryBadges { get; } = [];
    public ObservableCollection<AttachmentRowViewModel> Attachments { get; } = [];

    public bool HasAttachments => Attachments.Count > 0;

    public bool HasNoCategories => CategoryBadges.Count == 0;

    public string AmountPlaceholder => _numberFormat() == NumberFormatPreference.Switzerland
        ? "z. B. 1'234.50"
        : "z. B. 1.234,50";

    /// <summary>
    /// Baut den Vertrag aus den Eingaben. Ungültige Zahlen werden als Fehler gemeldet,
    /// nie stillschweigend ersetzt.
    /// </summary>
    public (Contract? Contract, IReadOnlyList<string> Errors) Build()
    {
        var errors = new List<string>();
        var noticePeriod = ToDuration(NoticeValue, NoticeUnit.Value, "Kündigungsfrist", errors);
        var renewalPeriod = IsRenewalPeriodVisible
            ? ToDuration(RenewalValue, RenewalUnit.Value, "Verlängerungsdauer", errors)
            : null;

        var contract = new Contract
        {
            Id = _id,
            PartnerName = PartnerName.Trim(),
            Title = Title.Trim(),
            Subject = Optional(Subject),
            ContractNumber = Optional(ContractNumber),
            Status = Status.Value,
            TermStart = ToDateOnly(TermStart),
            TermEnd = ToDateOnly(TermEnd),
            IsOpenEnded = IsOpenEnded,
            NoticePeriod = noticePeriod,
            NoticeReference = NoticeReference.Value,
            NoticeReferenceDate = IsReferenceDateVisible ? ToDateOnly(NoticeReferenceDate) : null,
            RenewalType = RenewalType.Value,
            RenewalPeriod = renewalPeriod,
            ManualNoticeDeadline = ToDateOnly(ManualDeadline),
            ManualNoticeReason = ManualDeadline.HasValue ? Optional(ManualReason) : null,
            Notes = Optional(Notes),
            CostItems = CostRows.Select(row => row.Item).ToArray(),
            CategoryIds = CategoryBadges
                .Where(badge => badge.IsSelected)
                .Select(badge => badge.Category!.Id)
                .ToArray(),
        };

        errors.AddRange(contract.Validate());
        return (errors.Count == 0 ? contract : null, errors);
    }

    public void MarkSaved()
    {
        IsNew = false;
        _baseline = Snapshot();
        IsDirty = false;
    }

    /// <summary>
    /// Ungespeichert ist ein neuer Vertrag oder einer, dessen Inhalt vom geladenen Stand
    /// abweicht. Reine Benachrichtigungen der Oberfläche ohne Wertänderung zählen nicht.
    /// </summary>
    private void UpdateDirty() => IsDirty = IsNew || !string.Equals(Snapshot(), _baseline, StringComparison.Ordinal);

    /// <summary>Kulturunabhängige Darstellung aller gespeicherten Eingaben.</summary>
    private string Snapshot()
    {
        static string D(DateTime? value) => value.HasValue ? DateOnly.FromDateTime(value.Value).ToString("O", CultureInfo.InvariantCulture) : "-";
        static string N(decimal? value) => value?.ToString(CultureInfo.InvariantCulture) ?? "-";
        static string T(string? value) => string.IsNullOrWhiteSpace(value) ? "-" : value.Trim();

        var parts = new List<string>
        {
            T(PartnerName), T(Title), T(Subject), T(ContractNumber), Status.Value.ToString(),
            D(TermStart), D(TermEnd), IsOpenEnded.ToString(),
            N(NoticeValue), NoticeValue.HasValue ? NoticeUnit.Value.ToString() : "-",
            NoticeReference.Value?.ToString() ?? "-", IsReferenceDateVisible ? D(NoticeReferenceDate) : "-",
            RenewalType.Value?.ToString() ?? "-",
            IsRenewalPeriodVisible ? N(RenewalValue) : "-", IsRenewalPeriodVisible && RenewalValue.HasValue ? RenewalUnit.Value.ToString() : "-",
            D(ManualDeadline), ManualDeadline.HasValue ? T(ManualReason) : "-", T(Notes),
        };

        parts.AddRange(CostRows.Select(row =>
            $"{row.Item.Description}|{row.Item.Amount.ToString(CultureInfo.InvariantCulture)}|{row.Item.CurrencyCode}|{row.Item.TaxTreatment}|{row.Item.BillingInterval}"));
        parts.AddRange(CategoryBadges.Where(badge => badge.IsSelected).Select(badge => badge.Category!.Id.ToString("N")));

        return string.Join('\u001F', parts);
    }

    public void SetAttachments(IEnumerable<AttachmentRowViewModel> rows)
    {
        Attachments.Clear();
        foreach (var row in rows)
        {
            Attachments.Add(row);
        }

        OnPropertyChanged(nameof(HasAttachments));
    }

    public void SetChangeLog(IEnumerable<ChangeLogEntry> entries)
    {
        ChangeLog.Clear();
        foreach (var entry in entries.Reverse())
        {
            var time = entry.TimestampUtc.ToLocalTime().ToString("dd.MM.yyyy HH:mm", CultureInfo.GetCultureInfo("de-CH"));
            var text = entry.Field switch
            {
                null => $"{time} · {entry.Action}",
                "Datei" => $"{time} · {entry.Action}: {entry.NewValue ?? entry.OldValue}",
                _ => $"{time} · {entry.Field}: {DisplayLogValue(entry.OldValue)} → {DisplayLogValue(entry.NewValue)}",
            };
            text += $" · {entry.ComputerName}";
            if (!string.IsNullOrWhiteSpace(entry.Reason))
            {
                text += $" · Begründung: {entry.Reason}";
            }

            ChangeLog.Add(text);
        }
    }

    /// <summary>Für den Einzelexport: aktueller Stand der Eingaben, auch ungespeichert.</summary>
    public Contract? TryBuildForPreview()
    {
        var (contract, _) = Build();
        return contract;
    }

    protected override void OnPropertyChanged(PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);

        if (_isLoading || e.PropertyName is nameof(IsDirty) or nameof(IsNew) or nameof(Heading) or nameof(CanAttach)
            or nameof(HasAttachments) or nameof(DeadlineHeadline) or nameof(RenewalText)
            or nameof(CanApplyRenewal) or nameof(CostMessage) or nameof(IsReferenceDateVisible)
            or nameof(IsRenewalPeriodVisible) or nameof(AmountPlaceholder)
            || e.PropertyName?.StartsWith("NewCost", StringComparison.Ordinal) == true)
        {
            return;
        }

        if (e.PropertyName is nameof(NoticeReference))
        {
            OnPropertyChanged(nameof(IsReferenceDateVisible));
        }

        if (e.PropertyName is nameof(RenewalType))
        {
            OnPropertyChanged(nameof(IsRenewalPeriodVisible));
        }

        UpdateDirty();
        Recalculate();
    }

    [RelayCommand]
    private void AddCost()
    {
        if (string.IsNullOrWhiteSpace(NewCostDescription))
        {
            CostMessage = "Bitte eine Bezeichnung eingeben.";
            return;
        }

        if (!NumberFormatService.TryParseDecimal(NewCostAmount, _numberFormat(), out var amount) || amount < 0)
        {
            CostMessage = "Der Betrag passt nicht zum gewählten Zahlenformat.";
            return;
        }

        try
        {
            AddCostRow(CostItem.Create(NewCostDescription, amount, NewCostCurrency.Value, NewCostTax.Value, NewCostInterval.Value));
            NewCostDescription = string.Empty;
            NewCostAmount = string.Empty;
            CostMessage = string.Empty;
            UpdateDirty();
        }
        catch (ArgumentException exception)
        {
            CostMessage = exception.Message;
        }
    }

    [RelayCommand]
    private void ApplyRenewal()
    {
        var (contract, _) = Build();
        if (contract is null || RenewalCalculator.Propose(contract) is not { } proposal)
        {
            return;
        }

        TermStart = ToDateTime(proposal.NextTermStart);
        TermEnd = ToDateTime(proposal.NextTermEnd);
    }

    public void RefreshFormatting()
    {
        foreach (var row in CostRows)
        {
            row.Refresh(_numberFormat());
        }

        OnPropertyChanged(nameof(AmountPlaceholder));
    }

    private void AddCostRow(CostItem item)
    {
        EditorCostRow? row = null;
        row = new EditorCostRow(item, _numberFormat(), () =>
        {
            CostRows.Remove(row!);
            UpdateDirty();
        });
        CostRows.Add(row);
    }

    private void Recalculate()
    {
        DeadlineSteps.Clear();
        DeadlineHints.Clear();

        var errors = new List<string>();
        var draft = new Contract
        {
            Id = _id,
            PartnerName = PartnerName,
            Title = Title,
            Status = Status.Value,
            TermStart = ToDateOnly(TermStart),
            TermEnd = ToDateOnly(TermEnd),
            IsOpenEnded = IsOpenEnded,
            NoticePeriod = ToDuration(NoticeValue, NoticeUnit.Value, "Kündigungsfrist", errors),
            NoticeReference = NoticeReference.Value,
            NoticeReferenceDate = IsReferenceDateVisible ? ToDateOnly(NoticeReferenceDate) : null,
            RenewalType = RenewalType.Value,
            RenewalPeriod = IsRenewalPeriodVisible ? ToDuration(RenewalValue, RenewalUnit.Value, "Verlängerungsdauer", errors) : null,
            ManualNoticeDeadline = ToDateOnly(ManualDeadline),
            ManualNoticeReason = Optional(ManualReason),
        };

        var result = NoticeDeadlineCalculator.Calculate(draft);
        DeadlineHeadline = Labels.DeadlineSummary(result, _today());

        foreach (var step in result.Steps)
        {
            DeadlineSteps.Add(step);
        }

        foreach (var hint in errors.Concat(result.Hints))
        {
            DeadlineHints.Add(hint);
        }

        if (ManualDeadline.HasValue && string.IsNullOrWhiteSpace(ManualReason))
        {
            DeadlineHints.Add("Für den manuellen Termin fehlt noch die Begründung; ohne sie lässt sich nicht speichern.");
        }

        var proposal = RenewalCalculator.Propose(draft);
        CanApplyRenewal = proposal is not null;
        RenewalText = proposal is not null
            ? $"Nächste Laufzeit wäre {Labels.Date(proposal.NextTermStart)} bis {Labels.Date(proposal.NextTermEnd)}. Wird erst nach Bestätigung übernommen."
            : RenewalType.Value == Domain.Contracts.RenewalType.Automatic
                ? "Für einen Vorschlag fehlen Laufzeitende oder Verlängerungsdauer."
                : string.Empty;
    }

    private static Duration? ToDuration(decimal? value, TimeUnit unit, string label, List<string> errors)
    {
        if (value is null)
        {
            return null;
        }

        if (value <= 0 || value != decimal.Truncate(value.Value) || value > 1000)
        {
            errors.Add($"{label}: bitte eine ganze Zahl zwischen 1 und 1000 eingeben.");
            return null;
        }

        return new Duration((int)value.Value, unit);
    }

    /// <summary>
    /// Das Protokoll speichert stabile Werte (ISO-Datum, Enum-Namen); angezeigt werden sie
    /// in deutscher Form.
    /// </summary>
    private static string DisplayLogValue(string? value)
    {
        if (value is null)
        {
            return "leer";
        }

        if (DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
        {
            return Labels.Date(date);
        }

        // Enum.TryParse akzeptiert auch Zahlen; Protokollwerte sind aber immer Namen.
        if (value.Length == 0 || !char.IsLetter(value[0]))
        {
            return value;
        }

        if (Enum.TryParse<ContractStatus>(value, out var status) && Enum.IsDefined(status))
        {
            return Labels.Status(status);
        }

        if (Enum.TryParse<Domain.Contracts.NoticeReference>(value, out var reference) && Enum.IsDefined(reference))
        {
            return Labels.Reference(reference);
        }

        if (Enum.TryParse<Domain.Contracts.RenewalType>(value, out var renewal) && Enum.IsDefined(renewal))
        {
            return Labels.Renewal(renewal);
        }

        return value;
    }

    private static string? Optional(string value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static DateOnly? ToDateOnly(DateTime? value) => value.HasValue ? DateOnly.FromDateTime(value.Value) : null;

    private static DateTime? ToDateTime(DateOnly? value) => value?.ToDateTime(TimeOnly.MinValue);
}

public sealed partial class EditorCostRow : ObservableObject
{
    public EditorCostRow(CostItem item, NumberFormatPreference format, Action remove)
    {
        Item = item;
        RemoveCommand = new RelayCommand(remove);
        Refresh(format);
    }

    public CostItem Item { get; }

    public IRelayCommand RemoveCommand { get; }

    public string Description => Item.Description;

    public string Details => $"{Labels.Interval(Item.BillingInterval)} · {Labels.Tax(Item.TaxTreatment)}";

    [ObservableProperty] public partial string FormattedAmount { get; set; } = string.Empty;

    public void Refresh(NumberFormatPreference format)
    {
        FormattedAmount = NumberFormatService.FormatMoney(Item.Amount, Item.CurrencyCode, format);
    }
}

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
using ContractTracker.Desktop.Localization;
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
    private readonly Func<string, string, string, Task<bool>> _confirm;

    public ContractEditorViewModel(
        Contract contract,
        bool isNew,
        IReadOnlyList<Category> categories,
        Func<NumberFormatPreference> numberFormat,
        Func<DateOnly> today,
        Func<string, string, string, Task<bool>> confirm)
    {
        _id = contract.Id;
        _numberFormat = numberFormat;
        _today = today;
        _confirm = confirm;
        NewWarrantyDate = ToDateTime(today());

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
        WarrantyStart = ToDateTime(contract.WarrantyStart);
        WarrantyEnd = ToDateTime(contract.WarrantyEnd);
        PaymentMethod = PaymentMethodOptions.First(option => option.Value == contract.PaymentMethod);
        PaymentNote = contract.PaymentNote ?? string.Empty;
        CardBrand = contract.Card?.Brand ?? string.Empty;
        CardHolder = contract.Card?.Holder ?? string.Empty;
        CardLastFour = contract.Card?.LastFourDigits ?? string.Empty;
        CardExpiryMonth = contract.Card?.ExpiryMonth;
        CardExpiryYear = contract.Card?.ExpiryYear;
        foreach (var item in contract.CostItems)
        {
            AddCostRow(item);
        }

        foreach (var entry in contract.WarrantyEntries)
        {
            AddWarrantyRow(entry);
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

    private ChangeLogEntry[] _changeLogEntries = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Heading), nameof(CanAttach))]
    public partial bool IsNew { get; set; }

    /// <summary>Dateien lassen sich erst an einen gespeicherten Vertrag anhängen.</summary>
    public bool CanAttach => !IsNew;

    public Guid ContractId => _id;

    public string Heading => IsNew ? DesktopTexts.Get("Editor_HeadingNew") : DesktopTexts.Get("Editor_HeadingEdit");

    // Auswahllisten mit übersetzten Texten werden beim Sprachwechsel neu erzeugt (siehe RefreshLanguage).
    [ObservableProperty] public partial IReadOnlyList<SelectionOption<ContractStatus>> StatusOptions { get; set; } = Labels.Options<ContractStatus>(Labels.Status);
    [ObservableProperty] public partial IReadOnlyList<SelectionOption<TimeUnit>> UnitOptions { get; set; } = Labels.Options<TimeUnit>(Labels.Unit);
    [ObservableProperty] public partial IReadOnlyList<SelectionOption<NoticeReference?>> ReferenceOptions { get; set; } = Labels.OptionalOptions<NoticeReference>(Labels.Reference);
    [ObservableProperty] public partial IReadOnlyList<SelectionOption<RenewalType?>> RenewalOptions { get; set; } = Labels.OptionalOptions<RenewalType>(Labels.Renewal);
    [ObservableProperty] public partial IReadOnlyList<SelectionOption<BillingInterval>> BillingIntervalOptions { get; set; } = Labels.Options<BillingInterval>(Labels.Interval);
    [ObservableProperty] public partial IReadOnlyList<SelectionOption<TaxTreatment>> TaxTreatmentOptions { get; set; } = Labels.Options<TaxTreatment>(Labels.Tax);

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

    // Garantie
    [ObservableProperty] public partial DateTime? WarrantyStart { get; set; }
    [ObservableProperty] public partial DateTime? WarrantyEnd { get; set; }
    [ObservableProperty] public partial DateTime? NewWarrantyDate { get; set; }
    [ObservableProperty] public partial string NewWarrantyText { get; set; } = string.Empty;
    [ObservableProperty] public partial string WarrantyMessage { get; set; } = string.Empty;
    public ObservableCollection<WarrantyEntryRowViewModel> WarrantyEntries { get; } = [];

    // Zahlung
    [ObservableProperty]
    public partial IReadOnlyList<SelectionOption<PaymentMethod?>> PaymentMethodOptions { get; set; } =
        Labels.OptionalOptions<PaymentMethod>(Labels.Payment);

    [ObservableProperty] public partial SelectionOption<PaymentMethod?> PaymentMethod { get; set; } = null!;
    [ObservableProperty] public partial string PaymentNote { get; set; } = string.Empty;
    [ObservableProperty] public partial string CardBrand { get; set; } = string.Empty;
    [ObservableProperty] public partial string CardHolder { get; set; } = string.Empty;
    [ObservableProperty] public partial string CardLastFour { get; set; } = string.Empty;
    [ObservableProperty] public partial decimal? CardExpiryMonth { get; set; }
    [ObservableProperty] public partial decimal? CardExpiryYear { get; set; }

    /// <summary>Kartenfelder bei Kartenzahlung oder wenn bereits Kartenangaben vorhanden sind.</summary>
    public bool IsCardVisible =>
        PaymentMethod?.Value is Domain.Contracts.PaymentMethod.CreditCard or Domain.Contracts.PaymentMethod.DebitCard
        || !string.IsNullOrWhiteSpace(CardBrand) || !string.IsNullOrWhiteSpace(CardLastFour);

    // Neue Kostenposition
    [ObservableProperty] public partial string NewCostDescription { get; set; } = string.Empty;
    [ObservableProperty] public partial string NewCostAmount { get; set; } = string.Empty;
    [ObservableProperty] public partial IReadOnlyList<SelectionOption<string>> CurrencyOptions { get; set; } = CurrencyCatalog.Options;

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
        var noticePeriod = ToDuration(NoticeValue, NoticeUnit.Value, DesktopTexts.Get("Editor_FieldNoticePeriod"), errors);
        var renewalPeriod = IsRenewalPeriodVisible
            ? ToDuration(RenewalValue, RenewalUnit.Value, DesktopTexts.Get("Editor_FieldRenewalPeriod"), errors)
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
            WarrantyStart = ToDateOnly(WarrantyStart),
            WarrantyEnd = ToDateOnly(WarrantyEnd),
            WarrantyEntries = WarrantyEntries.Select(row => row.ToEntry()).ToArray(),
            PaymentMethod = PaymentMethod.Value,
            PaymentNote = Optional(PaymentNote),
            Card = BuildCard(errors),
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
        parts.AddRange([
            D(WarrantyStart), D(WarrantyEnd), PaymentMethod.Value?.ToString() ?? "-", T(PaymentNote),
            T(CardBrand), T(CardHolder), T(CardLastFour), N(CardExpiryMonth), N(CardExpiryYear),
        ]);
        parts.AddRange(WarrantyEntries.Select(row =>
            $"{D(row.Date)}|{row.Description}|{row.IsResolved}"));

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
        _changeLogEntries = entries.Reverse().ToArray();
        ChangeLog.Clear();
        foreach (var entry in _changeLogEntries)
        {
            ChangeLog.Add(ChangeLogText.Describe(entry));
        }
    }

    /// <summary>
    /// Baut nach einem Sprachwechsel Auswahllisten und berechnete Texte neu auf. Die
    /// Eingaben und der Zustand „ungespeichert" bleiben unverändert.
    /// </summary>
    public void RefreshLanguage()
    {
        _isLoading = true;
        try
        {
            var status = Status?.Value;
            var noticeUnit = NoticeUnit?.Value;
            var reference = NoticeReference?.Value;
            var renewal = RenewalType?.Value;
            var renewalUnit = RenewalUnit?.Value;
            var payment = PaymentMethod?.Value;
            var currency = NewCostCurrency?.Value ?? "CHF";
            var interval = NewCostInterval?.Value ?? BillingInterval.Yearly;
            var tax = NewCostTax?.Value ?? TaxTreatment.Unspecified;

            StatusOptions = Labels.Options<ContractStatus>(Labels.Status);
            UnitOptions = Labels.Options<TimeUnit>(Labels.Unit);
            ReferenceOptions = Labels.OptionalOptions<NoticeReference>(Labels.Reference);
            RenewalOptions = Labels.OptionalOptions<RenewalType>(Labels.Renewal);
            BillingIntervalOptions = Labels.Options<BillingInterval>(Labels.Interval);
            TaxTreatmentOptions = Labels.Options<TaxTreatment>(Labels.Tax);
            PaymentMethodOptions = Labels.OptionalOptions<PaymentMethod>(Labels.Payment);
            CurrencyOptions = CurrencyCatalog.Options;

            Status = StatusOptions.First(option => option.Value == status);
            NoticeUnit = UnitOptions.First(option => option.Value == (noticeUnit ?? TimeUnit.Months));
            NoticeReference = ReferenceOptions.First(option => option.Value == reference);
            RenewalType = RenewalOptions.First(option => option.Value == renewal);
            RenewalUnit = UnitOptions.First(option => option.Value == (renewalUnit ?? TimeUnit.Years));
            PaymentMethod = PaymentMethodOptions.First(option => option.Value == payment);
            NewCostCurrency = CurrencyCatalog.Find(currency);
            NewCostInterval = BillingIntervalOptions.First(option => option.Value == interval);
            NewCostTax = TaxTreatmentOptions.First(option => option.Value == tax);

            // CalendarDatePicker formatiert seinen Text nur bei einer Wertänderung neu.
            static void Reformat(Func<DateTime?> get, Action<DateTime?> set)
            {
                if (get() is { } value)
                {
                    set(null);
                    set(value);
                }
            }

            Reformat(() => TermStart, value => TermStart = value);
            Reformat(() => TermEnd, value => TermEnd = value);
            Reformat(() => NoticeReferenceDate, value => NoticeReferenceDate = value);
            Reformat(() => ManualDeadline, value => ManualDeadline = value);
            Reformat(() => WarrantyStart, value => WarrantyStart = value);
            Reformat(() => WarrantyEnd, value => WarrantyEnd = value);
            Reformat(() => NewWarrantyDate, value => NewWarrantyDate = value);
        }
        finally
        {
            _isLoading = false;
        }

        foreach (var row in CostRows)
        {
            row.RefreshLanguage();
        }

        foreach (var row in WarrantyEntries)
        {
            row.RefreshLanguage();
        }

        foreach (var row in Attachments)
        {
            row.RefreshLanguage();
        }

        CostMessage = string.Empty;
        WarrantyMessage = string.Empty;
        OnPropertyChanged(nameof(Heading));
        SetChangeLog(_changeLogEntries.Reverse());
        Recalculate();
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
            || e.PropertyName is nameof(WarrantyMessage) or nameof(IsCardVisible)
            || e.PropertyName?.StartsWith("NewCost", StringComparison.Ordinal) == true
            || e.PropertyName?.StartsWith("NewWarranty", StringComparison.Ordinal) == true)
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

        if (e.PropertyName is nameof(PaymentMethod) or nameof(CardBrand) or nameof(CardLastFour))
        {
            OnPropertyChanged(nameof(IsCardVisible));
        }

        UpdateDirty();
        Recalculate();
    }

    [RelayCommand]
    private void AddCost()
    {
        if (string.IsNullOrWhiteSpace(NewCostDescription))
        {
            CostMessage = DesktopTexts.Get("Editor_CostNeedsDescription");
            return;
        }

        if (!NumberFormatService.TryParseDecimal(NewCostAmount, _numberFormat(), out var amount) || amount < 0)
        {
            CostMessage = DesktopTexts.Get("Editor_CostAmountInvalid");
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
    private async Task ApplyRenewalAsync()
    {
        var (contract, _) = Build();
        if (contract is null || RenewalCalculator.Propose(contract) is not { } proposal)
        {
            return;
        }

        var confirmed = await _confirm(
            DesktopTexts.Get("Confirm_RenewalTitle"),
            DesktopTexts.Format("Confirm_RenewalMessage", Labels.Date(proposal.NextTermStart), Labels.Date(proposal.NextTermEnd)),
            DesktopTexts.Get("Confirm_RenewalAction"));
        if (!confirmed)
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
        row = new EditorCostRow(item, _numberFormat(), async () =>
        {
            if (await _confirm(DesktopTexts.Get("Confirm_RemoveCostTitle"), DesktopTexts.Format("Confirm_RemoveCostMessage", row!.Description), DesktopTexts.Get("Confirm_RemoveAction")))
            {
                CostRows.Remove(row);
                UpdateDirty();
            }
        });
        CostRows.Add(row);
    }

    [RelayCommand]
    private void AddWarrantyEntry()
    {
        if (NewWarrantyDate is null)
        {
            WarrantyMessage = DesktopTexts.Get("Editor_WarrantyNeedsDate");
            return;
        }

        try
        {
            AddWarrantyRow(WarrantyEntry.Create(DateOnly.FromDateTime(NewWarrantyDate.Value), NewWarrantyText));
            NewWarrantyText = string.Empty;
            WarrantyMessage = string.Empty;
            UpdateDirty();
        }
        catch (ArgumentException exception)
        {
            WarrantyMessage = exception.Message;
        }
    }

    private void AddWarrantyRow(WarrantyEntry entry)
    {
        WarrantyEntryRowViewModel? row = null;
        row = new WarrantyEntryRowViewModel(entry, async () =>
        {
            if (await _confirm(DesktopTexts.Get("Confirm_RemoveWarrantyTitle"), DesktopTexts.Format("Confirm_RemoveWarrantyMessage", row!.Description), DesktopTexts.Get("Confirm_RemoveAction")))
            {
                WarrantyEntries.Remove(row);
                UpdateDirty();
            }
        });
        row.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(WarrantyEntryRowViewModel.IsResolved) && !_isLoading)
            {
                UpdateDirty();
            }
        };
        WarrantyEntries.Add(row);
    }

    private PaymentCard? BuildCard(List<string> errors)
    {
        if (!IsCardVisible)
        {
            return null;
        }

        var month = ToWholeNumber(CardExpiryMonth, DesktopTexts.Get("Editor_FieldCardMonth"), errors);
        var year = ToWholeNumber(CardExpiryYear, DesktopTexts.Get("Editor_FieldCardYear"), errors);
        var card = new PaymentCard(Optional(CardBrand), Optional(CardHolder), Optional(CardLastFour), month, year);
        return card.IsEmpty ? null : card;
    }

    private static int? ToWholeNumber(decimal? value, string label, List<string> errors)
    {
        if (value is null)
        {
            return null;
        }

        if (value != decimal.Truncate(value.Value))
        {
            errors.Add(DesktopTexts.Format("Editor_WholeNumber", label));
            return null;
        }

        return (int)value.Value;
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
            NoticePeriod = ToDuration(NoticeValue, NoticeUnit.Value, DesktopTexts.Get("Editor_FieldNoticePeriod"), errors),
            NoticeReference = NoticeReference.Value,
            NoticeReferenceDate = IsReferenceDateVisible ? ToDateOnly(NoticeReferenceDate) : null,
            RenewalType = RenewalType.Value,
            RenewalPeriod = IsRenewalPeriodVisible ? ToDuration(RenewalValue, RenewalUnit.Value, DesktopTexts.Get("Editor_FieldRenewalPeriod"), errors) : null,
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
            DeadlineHints.Add(DesktopTexts.Get("Editor_ManualReasonMissing"));
        }

        var proposal = RenewalCalculator.Propose(draft);
        CanApplyRenewal = proposal is not null;
        RenewalText = proposal is not null
            ? DesktopTexts.Format("Editor_RenewalProposal", Labels.Date(proposal.NextTermStart), Labels.Date(proposal.NextTermEnd))
            : RenewalType.Value == Domain.Contracts.RenewalType.Automatic
                ? DesktopTexts.Get("Editor_RenewalMissing")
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
            errors.Add(DesktopTexts.Format("Editor_WholeNumberRange", label));
            return null;
        }

        return new Duration((int)value.Value, unit);
    }

    private static string? Optional(string value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static DateOnly? ToDateOnly(DateTime? value) => value.HasValue ? DateOnly.FromDateTime(value.Value) : null;

    private static DateTime? ToDateTime(DateOnly? value) => value?.ToDateTime(TimeOnly.MinValue);
}

public sealed partial class EditorCostRow : ObservableObject
{
    public EditorCostRow(CostItem item, NumberFormatPreference format, Func<Task> remove)
    {
        Item = item;
        RemoveCommand = new AsyncRelayCommand(remove);
        Refresh(format);
    }

    public CostItem Item { get; }

    public IAsyncRelayCommand RemoveCommand { get; }

    public string Description => Item.Description;

    public string Details => $"{Labels.Interval(Item.BillingInterval)} · {Labels.Tax(Item.TaxTreatment)}";

    public void RefreshLanguage() => OnPropertyChanged(nameof(Details));

    [ObservableProperty] public partial string FormattedAmount { get; set; } = string.Empty;

    public void Refresh(NumberFormatPreference format)
    {
        FormattedAmount = NumberFormatService.FormatMoney(Item.Amount, Item.CurrencyCode, format);
    }
}

/// <summary>Eintrag im Garantieverlauf; „erledigt" lässt sich direkt umschalten.</summary>
public sealed partial class WarrantyEntryRowViewModel : ObservableObject
{
    private readonly Guid _id;

    public WarrantyEntryRowViewModel(WarrantyEntry entry, Func<Task> remove)
    {
        _id = entry.Id;
        Date = entry.Date.ToDateTime(TimeOnly.MinValue);
        Description = entry.Description;
        IsResolved = entry.IsResolved;
        RemoveCommand = new AsyncRelayCommand(remove);
    }

    public DateTime Date { get; }

    public string Description { get; }

    public string DateText => Labels.Date(DateOnly.FromDateTime(Date));

    public void RefreshLanguage() => OnPropertyChanged(nameof(DateText));

    [ObservableProperty] public partial bool IsResolved { get; set; }

    public IAsyncRelayCommand RemoveCommand { get; }

    public WarrantyEntry ToEntry() => new(_id, DateOnly.FromDateTime(Date), Description, IsResolved);
}

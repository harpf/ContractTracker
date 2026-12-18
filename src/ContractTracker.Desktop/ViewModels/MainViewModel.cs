using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ContractTracker.Application.Calendar;
using ContractTracker.Application.Contracts;
using ContractTracker.Application.Costs;
using ContractTracker.Application.Formatting;
using ContractTracker.Application.Settings;
using ContractTracker.Application.Workspaces;
using ContractTracker.Desktop.Controls;
using ContractTracker.Desktop.Services;
using ContractTracker.Domain.Contracts;

namespace ContractTracker.Desktop.ViewModels;

public enum AppPage
{
    Overview,
    Contracts,
    Settings,
}

public partial class MainViewModel : ViewModelBase
{
    private readonly IWorkspaceDatabase _workspaceDatabase;
    private readonly IDeviceSettingsStore _deviceSettingsStore;
    private readonly ICalendarFileWriter _calendarWriter;
    private readonly IDialogService _dialogs;
    private readonly IUpdateService _updates;
    private readonly TimeProvider _timeProvider;
    private IWorkspaceSession? _session;
    private IReadOnlyList<Contract> _contracts = [];
    private IReadOnlyList<Category> _categories = [];
    private bool _isInitializing;
    private bool _suppressEditorOpen;

    public MainViewModel(
        IWorkspaceDatabase workspaceDatabase,
        IDeviceSettingsStore deviceSettingsStore,
        ICalendarFileWriter calendarWriter,
        IDialogService dialogs,
        IUpdateService updates,
        TimeProvider timeProvider)
    {
        _workspaceDatabase = workspaceDatabase;
        _deviceSettingsStore = deviceSettingsStore;
        _calendarWriter = calendarWriter;
        _dialogs = dialogs;
        _timeProvider = timeProvider;
        _updates = updates;
    }

    public IReadOnlyList<SelectionOption<NumberFormatPreference>> NumberFormatOptions { get; } =
    [
        new(NumberFormatPreference.Switzerland, "Schweiz (de-CH)"),
        new(NumberFormatPreference.Germany, "Deutschland (de-DE)"),
    ];

    // Navigation
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsOverviewPage), nameof(IsContractsPage), nameof(IsSettingsPage))]
    public partial AppPage CurrentPage { get; set; } = AppPage.Overview;

    public bool IsOverviewPage => CurrentPage == AppPage.Overview;
    public bool IsContractsPage => CurrentPage == AppPage.Contracts;
    public bool IsSettingsPage => CurrentPage == AppPage.Settings;

    // Einstellungen
    [ObservableProperty]
    public partial SelectionOption<NumberFormatPreference> SelectedNumberFormat { get; set; } =
        new(NumberFormatPreference.Switzerland, "Schweiz (de-CH)");

    public string NumberFormatPreview => NumberFormatService.FormatMoney(1234.50m, "CHF", CurrentNumberFormat);

    // Arbeitsbereich
    [ObservableProperty] public partial string WorkspacePath { get; set; } = string.Empty;
    [ObservableProperty] public partial string WorkspacePassword { get; set; } = string.Empty;

    /// <summary>Zeigt das Passwort im Klartext; wird nach jedem Entsperren wieder verborgen.</summary>
    [ObservableProperty] public partial bool IsPasswordRevealed { get; set; }
    [ObservableProperty] public partial string WorkspaceState { get; set; } = "Gesperrt";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsLocked))]
    public partial bool IsUnlocked { get; set; }

    public bool IsLocked => !IsUnlocked;

    [ObservableProperty] public partial bool IsBusy { get; set; }
    [ObservableProperty] public partial string StatusMessage { get; set; } = "Bereit.";

    // Übersicht
    [ObservableProperty] public partial int ContractCount { get; set; }
    [ObservableProperty] public partial int OverdueCount { get; set; }
    [ObservableProperty] public partial int IncompleteCount { get; set; }
    public ObservableCollection<DeadlineRowViewModel> Deadlines { get; } = [];
    public ObservableCollection<CostSummaryViewModel> Summaries { get; } = [];

    // Timeline
    public IReadOnlyList<SelectionOption<int>> TimelineRangeOptions { get; } =
    [
        new(6, "6 Monate"),
        new(12, "12 Monate"),
        new(24, "24 Monate"),
        new(36, "36 Monate"),
    ];

    [ObservableProperty]
    public partial SelectionOption<int> SelectedTimelineRange { get; set; } = new(12, "12 Monate");

    [ObservableProperty] public partial IReadOnlyList<TimelineAxisLabel> TimelineLabels { get; set; } = [];
    [ObservableProperty] public partial IReadOnlyList<double> TimelineGridLines { get; set; } = [];
    public ObservableCollection<TimelineGroupViewModel> TimelineGroups { get; } = [];

    // Kategorien (Badges)
    public ObservableCollection<BadgeViewModel> CategoryList { get; } = [];

    public IReadOnlyList<ColorOption> ColorOptions { get; } =
        Enum.GetValues<CategoryColor>().Select(color => new ColorOption(color, BadgePalette.Label(color))).ToArray();

    [ObservableProperty] public partial string NewCategoryName { get; set; } = string.Empty;

    [ObservableProperty]
    public partial ColorOption NewCategoryColor { get; set; } = new(CategoryColor.Teal, BadgePalette.Label(CategoryColor.Teal));

    // Verträge
    [ObservableProperty] public partial string SearchText { get; set; } = string.Empty;
    public ObservableCollection<ContractRowViewModel> ContractRows { get; } = [];

    public IReadOnlyList<SelectionOption<ContractListFilter>> ContractFilterOptions { get; } =
    [
        new(ContractListFilter.Current, "Aktuelle"),
        new(ContractListFilter.Historical, "Historische"),
        new(ContractListFilter.All, "Alle"),
    ];

    [ObservableProperty]
    public partial SelectionOption<ContractListFilter> SelectedContractFilter { get; set; } =
        new(ContractListFilter.Current, "Aktuelle");

    [ObservableProperty] public partial string ContractCountsText { get; set; } = string.Empty;

    [ObservableProperty] public partial ContractRowViewModel? SelectedContract { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasEditor), nameof(IsListEnabled))]
    public partial ContractEditorViewModel? Editor { get; set; }

    public bool HasEditor => Editor is not null;

    /// <summary>Während ungespeicherter Änderungen ist die Liste gesperrt, damit nichts verloren geht.</summary>
    public bool IsListEnabled => Editor is null || !Editor.IsDirty;

    private NumberFormatPreference CurrentNumberFormat => SelectedNumberFormat.Value;

    private DateOnly Today => DateOnly.FromDateTime(_timeProvider.GetLocalNow().DateTime);

    public async Task InitializeAsync()
    {
        _isInitializing = true;
        try
        {
            var settings = await _deviceSettingsStore.LoadAsync();
            SelectedNumberFormat = NumberFormatOptions.First(option => option.Value == settings.NumberFormat);
            WorkspacePath = settings.LastWorkspacePath ?? string.Empty;
            StatusMessage = "Lokale Einstellungen geladen. Bitte den Arbeitsbereich entsperren.";
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            StatusMessage = "Lokale Einstellungen konnten nicht gelesen werden; es gelten die Standardwerte.";
        }
        finally
        {
            _isInitializing = false;
        }

        if (string.IsNullOrWhiteSpace(WorkspacePath))
        {
            CurrentPage = AppPage.Settings;
        }

        // Stille Prüfung beim Start: meldet sich nur, wenn ein Update bereitsteht.
        _ = CheckForUpdatesAsync(silent: true);
    }

    // Version und Updates
    public string AppVersionText { get; } = $"Version {AppVersion.Current}";

    [ObservableProperty] public partial string UpdateStatus { get; set; } = "Noch nicht geprüft.";
    [ObservableProperty] public partial bool IsUpdateAvailable { get; set; }
    [ObservableProperty] public partial bool IsCheckingForUpdates { get; set; }

    [RelayCommand]
    private Task CheckForUpdatesNowAsync() => CheckForUpdatesAsync(silent: false);

    private async Task CheckForUpdatesAsync(bool silent)
    {
        if (IsCheckingForUpdates)
        {
            return;
        }

        IsCheckingForUpdates = true;
        try
        {
            var result = await _updates.CheckAsync();
            UpdateStatus = result.Message;
            IsUpdateAvailable = result.State == UpdateCheckState.Available;
            if (!silent || IsUpdateAvailable)
            {
                StatusMessage = result.Message;
            }
        }
        finally
        {
            IsCheckingForUpdates = false;
        }
    }

    [RelayCommand]
    private async Task InstallUpdateAsync()
    {
        if (Editor?.IsDirty == true)
        {
            StatusMessage = "Vor dem Update bitte die offenen Änderungen speichern oder verwerfen.";
            CurrentPage = AppPage.Contracts;
            return;
        }

        IsBusy = true;
        UpdateStatus = "Update wird heruntergeladen …";
        // Datenbank sauber schliessen; die App startet nach dem Update neu.
        await CloseSessionAsync();
        IsUnlocked = false;
        WorkspaceState = "Gesperrt";
        Editor = null;
        _contracts = [];
        RefreshViews();

        var message = await _updates.DownloadAndRestartAsync();
        UpdateStatus = message;
        StatusMessage = message;
        IsBusy = false;
    }

    public async ValueTask CloseSessionAsync()
    {
        if (_session is not null)
        {
            await _session.DisposeAsync();
            _session = null;
        }
    }

    [RelayCommand]
    private void Navigate(AppPage page) => CurrentPage = page;

    partial void OnSelectedNumberFormatChanged(SelectionOption<NumberFormatPreference> value)
    {
        OnPropertyChanged(nameof(NumberFormatPreview));
        Editor?.RefreshFormatting();
        RefreshViews();

        if (!_isInitializing)
        {
            StatusMessage = $"Zahlenformat auf {value.Label} umgestellt.";
            _ = SaveDeviceSettingsAsync();
        }
    }

    partial void OnSearchTextChanged(string value) => RefreshContractRows();

    partial void OnSelectedContractFilterChanged(SelectionOption<ContractListFilter> value) => RefreshContractRows();

    partial void OnSelectedTimelineRangeChanged(SelectionOption<int> value) => RefreshTimeline();

    partial void OnSelectedContractChanged(ContractRowViewModel? value)
    {
        if (value is null || _session is null || _suppressEditorOpen)
        {
            return;
        }

        _ = OpenEditorAsync(value.Contract, isNew: false);
    }

    partial void OnEditorChanged(ContractEditorViewModel? oldValue, ContractEditorViewModel? newValue)
    {
        if (oldValue is not null)
        {
            oldValue.PropertyChanged -= OnEditorPropertyChanged;
        }

        if (newValue is not null)
        {
            newValue.PropertyChanged += OnEditorPropertyChanged;
        }
    }

    private void OnEditorPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ContractEditorViewModel.IsDirty))
        {
            OnPropertyChanged(nameof(IsListEnabled));
        }
    }

    [RelayCommand]
    private async Task PickWorkspaceFolderAsync()
    {
        var folder = await _dialogs.PickFolderAsync("Ordner für den Arbeitsbereich wählen");
        if (folder is not null)
        {
            WorkspacePath = folder;
        }
    }

    [RelayCommand]
    private async Task CreateWorkspaceAsync()
    {
        await RunWorkspaceOperationAsync(() => _workspaceDatabase.CreateAsync(WorkspacePath, WorkspacePassword));
    }

    [RelayCommand]
    private async Task OpenWorkspaceAsync()
    {
        await RunWorkspaceOperationAsync(() => _workspaceDatabase.OpenAsync(WorkspacePath, WorkspacePassword));
    }

    [RelayCommand]
    private async Task LockWorkspaceAsync()
    {
        if (Editor?.IsDirty == true)
        {
            StatusMessage = "Es gibt ungespeicherte Änderungen. Bitte zuerst speichern oder verwerfen.";
            CurrentPage = AppPage.Contracts;
            return;
        }

        await CloseSessionAsync();
        IsUnlocked = false;
        WorkspaceState = "Gesperrt";
        Editor = null;
        SelectedContract = null;
        _contracts = [];
        _categories = [];
        RefreshViews();
        StatusMessage = "Arbeitsbereich gesperrt.";
    }

    [RelayCommand]
    private async Task NewContractAsync()
    {
        if (_session is null)
        {
            return;
        }

        SelectedContract = null;
        await OpenEditorAsync(Contract.CreateNew(string.Empty, string.Empty), isNew: true);
    }

    [RelayCommand]
    private async Task SaveContractAsync()
    {
        if (_session is null || Editor is null)
        {
            return;
        }

        var (contract, errors) = Editor.Build();
        if (contract is null)
        {
            StatusMessage = "Nicht gespeichert: " + string.Join(" ", errors);
            return;
        }

        try
        {
            await _session.Contracts.SaveAsync(contract);
            Editor.MarkSaved();
            Editor.SetChangeLog(await _session.Contracts.GetChangeLogAsync(contract.Id));
            await ReloadContractsAsync();
            OnPropertyChanged(nameof(IsListEnabled));
            StatusMessage = $"„{contract.Title}\" gespeichert.";
        }
        catch (ContractValidationException exception)
        {
            StatusMessage = "Nicht gespeichert: " + exception.Message;
        }
        catch (WorkspaceException exception)
        {
            StatusMessage = "Nicht gespeichert: " + exception.Message;
        }
    }

    [RelayCommand]
    private async Task DiscardChangesAsync()
    {
        if (Editor is null)
        {
            return;
        }

        var stored = _contracts.FirstOrDefault(contract => contract.Id == Editor.ContractId);
        if (Editor.IsNew || stored is null)
        {
            Editor = null;
        }
        else
        {
            await OpenEditorAsync(stored, isNew: false);
        }

        StatusMessage = "Änderungen verworfen.";
    }

    [RelayCommand]
    private async Task ExportAllDeadlinesAsync()
    {
        var events = DeadlineCalendarService.CreateNoticeDeadlineEvents(_contracts);
        if (events.Count == 0)
        {
            StatusMessage = "Keine Verträge mit gesichertem Kündigungstermin vorhanden.";
            return;
        }

        await ExportAsync(events, "contracttracker-kuendigungstermine");
    }

    [RelayCommand]
    private async Task ExportEditorDeadlineAsync()
    {
        if (Editor?.TryBuildForPreview() is not { } contract)
        {
            StatusMessage = "Der Vertrag ist noch nicht vollständig erfasst.";
            return;
        }

        if (Editor.IsDirty)
        {
            StatusMessage = "Bitte zuerst speichern, damit der Kalendereintrag dem gespeicherten Stand entspricht.";
            return;
        }

        var events = DeadlineCalendarService.CreateNoticeDeadlineEvents([contract]);
        if (events.Count == 0)
        {
            StatusMessage = "Für diesen Vertrag gibt es keinen gesicherten Kündigungstermin.";
            return;
        }

        await ExportAsync(events, "contracttracker-kuendigungstermin");
    }

    private async Task ExportAsync(IReadOnlyList<CalendarEvent> events, string fileName)
    {
        try
        {
            var saved = await _dialogs.SaveTextFileAsync(
                "Kündigungstermine als Kalenderdatei exportieren",
                $"{fileName}.{_calendarWriter.FileExtension}",
                _calendarWriter.FileExtension,
                "iCalendar-Datei",
                _calendarWriter.Write(events));

            StatusMessage = saved
                ? $"{events.Count} Termin(e) exportiert. Die Datei kann in Outlook oder Apple Kalender importiert werden."
                : "Export abgebrochen.";
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            StatusMessage = $"Export fehlgeschlagen: {exception.Message}";
        }
    }

    /// <summary>
    /// Wechselt aus der Übersicht zur Vertragsseite und öffnet den Vertrag. Ungespeicherte
    /// Änderungen in der Maske werden nie überschrieben.
    /// </summary>
    public void OpenContractFromOverview(Guid contractId)
    {
        CurrentPage = AppPage.Contracts;

        if (Editor?.IsDirty == true)
        {
            StatusMessage = Editor.ContractId == contractId
                ? "Dieser Vertrag ist bereits geöffnet und hat ungespeicherte Änderungen."
                : "Es gibt ungespeicherte Änderungen. Bitte zuerst speichern oder verwerfen.";
            return;
        }

        // Ein aktiver Suchbegriff oder Filter könnte den Vertrag ausblenden.
        var row = ContractRows.FirstOrDefault(candidate => candidate.Contract.Id == contractId);
        if (row is null)
        {
            SearchText = string.Empty;
            SelectedContractFilter = ContractFilterOptions.First(option => option.Value == ContractListFilter.All);
            row = ContractRows.FirstOrDefault(candidate => candidate.Contract.Id == contractId);
        }

        if (row is null)
        {
            StatusMessage = "Der Vertrag wurde nicht gefunden.";
            return;
        }

        if (SelectedContract?.Contract.Id == contractId && Editor?.ContractId == contractId)
        {
            return;
        }

        SelectedContract = row;
    }

    private async Task OpenEditorAsync(Contract contract, bool isNew)
    {
        if (Editor?.IsDirty == true)
        {
            StatusMessage = "Es gibt ungespeicherte Änderungen. Bitte zuerst speichern oder verwerfen.";
            return;
        }

        var editor = new ContractEditorViewModel(contract, isNew, _categories, () => CurrentNumberFormat, () => Today);
        Editor = editor;

        if (!isNew && _session is not null)
        {
            try
            {
                editor.SetChangeLog(await _session.Contracts.GetChangeLogAsync(contract.Id));
                await LoadAttachmentsAsync(editor);
            }
            catch (WorkspaceException exception)
            {
                StatusMessage = exception.Message;
            }
        }
    }

    private async Task LoadAttachmentsAsync(ContractEditorViewModel editor)
    {
        if (_session is null)
        {
            return;
        }

        var stored = await _session.Attachments.ListAsync(editor.ContractId);
        editor.SetAttachments(stored.Select(item =>
            new AttachmentRowViewModel(item, OpenAttachmentAsync, ExportAttachmentAsync, DeleteAttachmentAsync)));
    }

    [RelayCommand]
    private async Task AddAttachmentsAsync()
    {
        if (_session is null || Editor is not { CanAttach: true } editor)
        {
            StatusMessage = "Bitte den Vertrag zuerst speichern, bevor Dateien angehängt werden.";
            return;
        }

        var paths = await _dialogs.PickFilesAsync("Dateien an den Vertrag anhängen");
        if (paths.Count == 0)
        {
            return;
        }

        var added = 0;
        var errors = new List<string>();
        foreach (var path in paths)
        {
            try
            {
                await _session.Attachments.AddAsync(editor.ContractId, path);
                added++;
            }
            catch (Exception exception) when (exception is WorkspaceException or IOException or UnauthorizedAccessException)
            {
                errors.Add(exception.Message);
            }
        }

        await RefreshEditorAfterAttachmentChangeAsync(editor);
        StatusMessage = errors.Count == 0
            ? $"{added} Datei(en) verschlüsselt angehängt."
            : $"{added} Datei(en) angehängt. Nicht angehängt: {string.Join(" ", errors)}";
    }

    [RelayCommand]
    private async Task ExportAllAttachmentsAsync()
    {
        if (_session is null || Editor is not { } editor || editor.Attachments.Count == 0)
        {
            return;
        }

        var folder = await _dialogs.PickFolderAsync("Zielordner für die Dateien wählen");
        if (folder is null)
        {
            return;
        }

        var exported = 0;
        var errors = new List<string>();
        foreach (var row in editor.Attachments)
        {
            try
            {
                var target = UniquePath(folder, row.FileName);
                await using var stream = new FileStream(target, FileMode.CreateNew, FileAccess.Write);
                await _session.Attachments.ExportAsync(row.Attachment.Id, stream);
                exported++;
            }
            catch (Exception exception) when (exception is WorkspaceException or IOException or UnauthorizedAccessException)
            {
                errors.Add(exception.Message);
            }
        }

        StatusMessage = errors.Count == 0
            ? $"{exported} Datei(en) entschlüsselt nach {folder} exportiert."
            : $"{exported} Datei(en) exportiert. Fehler: {string.Join(" ", errors)}";
    }

    private async Task OpenAttachmentAsync(AttachmentRowViewModel row)
    {
        if (_session is null)
        {
            return;
        }

        try
        {
            var path = await _session.Attachments.ExtractForViewingAsync(row.Attachment.Id);
            StatusMessage = await _dialogs.LaunchFileAsync(path)
                ? $"„{row.FileName}\" geöffnet. Die entschlüsselte Ansichtskopie wird beim Sperren oder Beenden entfernt."
                : $"„{row.FileName}\" konnte nicht mit einem Programm geöffnet werden.";
        }
        catch (Exception exception) when (exception is WorkspaceException or IOException or UnauthorizedAccessException)
        {
            StatusMessage = exception.Message;
        }
    }

    private async Task ExportAttachmentAsync(AttachmentRowViewModel row)
    {
        if (_session is null)
        {
            return;
        }

        try
        {
            var saved = await _dialogs.SaveFileAsync(
                "Datei entschlüsselt exportieren",
                row.FileName,
                stream => _session.Attachments.ExportAsync(row.Attachment.Id, stream));
            StatusMessage = saved ? $"„{row.FileName}\" exportiert." : "Export abgebrochen.";
        }
        catch (Exception exception) when (exception is WorkspaceException or IOException or UnauthorizedAccessException)
        {
            StatusMessage = exception.Message;
        }
    }

    private async Task DeleteAttachmentAsync(AttachmentRowViewModel row)
    {
        if (_session is null || Editor is not { } editor)
        {
            return;
        }

        try
        {
            await _session.Attachments.DeleteAsync(row.Attachment.Id);
            await RefreshEditorAfterAttachmentChangeAsync(editor);
            StatusMessage = $"„{row.FileName}\" entfernt.";
        }
        catch (Exception exception) when (exception is WorkspaceException or IOException or UnauthorizedAccessException)
        {
            StatusMessage = exception.Message;
        }
    }

    private async Task RefreshEditorAfterAttachmentChangeAsync(ContractEditorViewModel editor)
    {
        if (_session is null)
        {
            return;
        }

        await LoadAttachmentsAsync(editor);
        editor.SetChangeLog(await _session.Contracts.GetChangeLogAsync(editor.ContractId));
    }

    /// <summary>Hängt bei vorhandenem Namen „(2)", „(3)" … an, statt zu überschreiben.</summary>
    private static string UniquePath(string folder, string fileName)
    {
        var name = Path.GetFileNameWithoutExtension(fileName);
        var extension = Path.GetExtension(fileName);
        var candidate = Path.Combine(folder, fileName);
        for (var counter = 2; File.Exists(candidate); counter++)
        {
            candidate = Path.Combine(folder, $"{name} ({counter}){extension}");
        }

        return candidate;
    }

    private async Task RunWorkspaceOperationAsync(Func<Task<IWorkspaceSession>> operation)
    {
        if (IsBusy)
        {
            return;
        }

        IsBusy = true;
        try
        {
            await CloseSessionAsync();
            IsUnlocked = false;

            _session = await operation();
            WorkspaceState = $"Entsperrt · Schema {_session.Info.SchemaVersion} · {_session.Info.EncryptionProvider}";
            IsUnlocked = true;
            await ReloadContractsAsync();
            StatusMessage = "Verschlüsselter Arbeitsbereich ist bereit.";
            CurrentPage = AppPage.Overview;
            await SaveDeviceSettingsAsync();
        }
        catch (ArgumentException exception)
        {
            StatusMessage = exception.Message;
        }
        catch (FileNotFoundException)
        {
            StatusMessage = "Im gewählten Ordner wurde kein Arbeitsbereich gefunden.";
        }
        catch (WorkspaceException exception)
        {
            StatusMessage = exception.Message;
        }
        catch (IOException exception)
        {
            StatusMessage = exception.Message;
        }
        catch (UnauthorizedAccessException)
        {
            StatusMessage = "Keine Berechtigung für den gewählten Ordner.";
        }
        finally
        {
            WorkspacePassword = string.Empty;
            IsPasswordRevealed = false;
            IsBusy = false;
        }
    }

    private async Task ReloadContractsAsync()
    {
        if (_session is null)
        {
            return;
        }

        var selectedId = Editor?.ContractId;
        _categories = await _session.Categories.ListAsync();
        _contracts = await _session.Contracts.ListAsync();
        RefreshViews();

        if (selectedId.HasValue)
        {
            // Auswahl ohne erneutes Laden der Maske wiederherstellen.
            SetSelectionSilently(ContractRows.FirstOrDefault(row => row.Contract.Id == selectedId.Value));
        }
    }

    private void SetSelectionSilently(ContractRowViewModel? row)
    {
        _suppressEditorOpen = true;
        try
        {
            SelectedContract = row;
        }
        finally
        {
            _suppressEditorOpen = false;
        }
    }

    private void RefreshViews()
    {
        var today = Today;
        var overview = DeadlineOverviewService.Create(_contracts, today);

        ContractCount = _contracts.Count;
        OverdueCount = overview.Count(item => item.IsOverdue);
        IncompleteCount = overview.Count(item => item.Result.Kind is NoticeDeadlineKind.Incomplete or NoticeDeadlineKind.Contradictory);

        Deadlines.Clear();
        foreach (var item in overview.Where(item => item.Result.Kind != NoticeDeadlineKind.NotApplicable))
        {
            Deadlines.Add(new DeadlineRowViewModel(
                item.Contract.Id,
                item.Contract.PartnerName,
                item.Contract.Title,
                Labels.DeadlineSummary(item.Result, today)));
        }

        Summaries.Clear();
        foreach (var summary in CostSummaryService.CreateSummaries(_contracts
            .Where(contract => contract.Status is not (ContractStatus.Terminated or ContractStatus.Expired or ContractStatus.Archived))
            .SelectMany(contract => contract.CostItems)))
        {
            Summaries.Add(new CostSummaryViewModel(
                $"{summary.CurrencyCode} · {Labels.Tax(summary.TaxTreatment)}",
                NumberFormatService.FormatMoney(summary.MonthlyAmount, summary.CurrencyCode, CurrentNumberFormat),
                NumberFormatService.FormatMoney(summary.YearlyAmount, summary.CurrencyCode, CurrentNumberFormat)));
        }

        RefreshCategoryList();
        RefreshTimeline();
        RefreshContractRows();
    }

    [RelayCommand]
    private async Task AddCategoryAsync()
    {
        if (_session is null)
        {
            return;
        }

        try
        {
            var category = Category.Create(Guid.NewGuid(), NewCategoryName, NewCategoryColor.Value);
            await _session.Categories.SaveAsync(category);
            NewCategoryName = string.Empty;
            await ReloadAfterCategoryChangeAsync();
            StatusMessage = $"Kategorie „{category.Name}\" angelegt.";
        }
        catch (ArgumentException exception)
        {
            StatusMessage = exception.Message;
        }
        catch (ContractValidationException exception)
        {
            StatusMessage = exception.Message;
        }
        catch (WorkspaceException exception)
        {
            StatusMessage = exception.Message;
        }
    }

    private async Task DeleteCategoryAsync(BadgeViewModel badge)
    {
        if (_session is null || badge.Category is null)
        {
            return;
        }

        try
        {
            await _session.Categories.DeleteAsync(badge.Category.Id);
            await ReloadAfterCategoryChangeAsync();
            StatusMessage = $"Kategorie „{badge.Name}\" gelöscht und von allen Verträgen entfernt.";
        }
        catch (WorkspaceException exception)
        {
            StatusMessage = exception.Message;
        }
    }

    private async Task ReloadAfterCategoryChangeAsync()
    {
        await ReloadContractsAsync();

        // Eine unveränderte Maske mit den aktuellen Badges neu aufbauen.
        if (Editor is { IsDirty: false, IsNew: false } editor
            && _contracts.FirstOrDefault(contract => contract.Id == editor.ContractId) is { } stored)
        {
            await OpenEditorAsync(stored, isNew: false);
        }
    }

    private void RefreshCategoryList()
    {
        CategoryList.Clear();
        foreach (var category in _categories)
        {
            BadgeViewModel? badge = null;
            badge = new BadgeViewModel(category)
            {
                DeleteCommand = new AsyncRelayCommand(() => DeleteCategoryAsync(badge!)),
            };
            CategoryList.Add(badge);
        }
    }

    private void RefreshTimeline()
    {
        var today = Today;
        var timeline = ContractTimelineService.Create(_contracts, _categories, today, SelectedTimelineRange.Value);
        var culture = System.Globalization.CultureInfo.GetCultureInfo("de-CH");

        TimelineLabels =
        [
            new TimelineAxisLabel(0, "Heute"),
            .. timeline.Ticks
                .Where(tick => tick.Position > 0.04)
                .Select(tick => new TimelineAxisLabel(tick.Position, tick.Date.ToString("MMM yy", culture))),
        ];
        TimelineGridLines = timeline.Ticks.Select(tick => tick.Position).ToArray();

        TimelineGroups.Clear();
        foreach (var group in timeline.Groups)
        {
            var badge = new BadgeViewModel(group.Category);
            var count = group.Entries.Count == 1 ? "1 Vertrag" : $"{group.Entries.Count} Verträge";
            var next = group.NextTermEnd is { } nextEnd
                ? $"nächstes Laufzeitende {RemainingPhrase(today, nextEnd)}"
                : "kein Laufzeitende erfasst";

            TimelineGroups.Add(new TimelineGroupViewModel(
                badge,
                $"{count} · {next}",
                group.Entries.Select(entry => new TimelineRowViewModel(
                    entry.Contract.Id,
                    entry.Contract.Title,
                    entry.Contract.PartnerName,
                    DescribeTerm(entry, today),
                    entry.Notice.Kind == NoticeDeadlineKind.NotApplicable
                        ? string.Empty
                        : $"Kündigung: {Labels.DeadlineSummary(entry.Notice, today)}",
                    entry.BarStart,
                    entry.BarEnd,
                    entry.ContinuesBeyondRange,
                    entry.State == TimelineEntryState.OpenEnded,
                    entry.NoticeMarker,
                    badge.Foreground,
                    TimelineGridLines)).ToArray()));
        }
    }

    private static string DescribeTerm(TimelineEntry entry, DateOnly today)
    {
        var text = entry.State switch
        {
            TimelineEntryState.OpenEnded => "Unbefristet",
            TimelineEntryState.EndUnknown => "⚠ Laufzeitende noch offen",
            _ => entry.TermEnd == today
                ? $"Endet heute ({Labels.Date(today)})"
                : $"Noch {SpanText(entry.Remaining!)} · bis {Labels.Date(entry.TermEnd!.Value)}",
        };

        if (entry.Contract.TermStart is { } start && start > today)
        {
            text += $" · beginnt {Labels.Date(start)}";
        }

        if (entry.Contract.Status == ContractStatus.Terminated)
        {
            text += " · gekündigt";
        }
        else if (entry.Contract.RenewalType == RenewalType.Automatic && entry.State == TimelineEntryState.Running)
        {
            text += " · ↻ verlängert sich automatisch";
        }

        return text;
    }

    private static string RemainingPhrase(DateOnly today, DateOnly end) =>
        end == today ? "heute" : $"in {SpanText(CalendarSpan.Between(today, end))} ({Labels.Date(end)})";

    private static string SpanText(CalendarSpan span)
    {
        var years = span.Months / 12;
        var months = span.Months % 12;
        var parts = new List<string>();
        if (years > 0)
        {
            parts.Add(years == 1 ? "1 Jahr" : $"{years} Jahre");
        }

        if (months > 0)
        {
            parts.Add(months == 1 ? "1 Monat" : $"{months} Monate");
        }

        if (span.Days > 0 || parts.Count == 0)
        {
            parts.Add(span.Days == 1 ? "1 Tag" : $"{span.Days} Tage");
        }

        return string.Join(" ", parts);
    }

    private void RefreshContractRows()
    {
        var today = Today;
        var search = SearchText.Trim();
        var selectedId = SelectedContract?.Contract.Id;

        var historicalCount = _contracts.Count(contract => ContractLifecycle.IsHistorical(contract, today));
        ContractCountsText = $"{_contracts.Count - historicalCount} aktuell · {historicalCount} historisch";

        ContractRows.Clear();
        foreach (var item in DeadlineOverviewService.Create(_contracts, today))
        {
            if (!ContractLifecycle.Matches(item.Contract, SelectedContractFilter.Value, today))
            {
                continue;
            }

            var badges = _categories
                .Where(category => item.Contract.CategoryIds.Contains(category.Id))
                .Select(category => new BadgeViewModel(category))
                .ToArray();

            if (search.Length > 0
                && !item.Contract.PartnerName.Contains(search, StringComparison.CurrentCultureIgnoreCase)
                && !item.Contract.Title.Contains(search, StringComparison.CurrentCultureIgnoreCase)
                && !badges.Any(badge => badge.Name.Contains(search, StringComparison.CurrentCultureIgnoreCase)))
            {
                continue;
            }

            ContractRows.Add(new ContractRowViewModel(
                item.Contract,
                $"{item.Contract.PartnerName} · {Labels.Status(item.Contract.Status)}",
                Labels.DeadlineSummary(item.Result, today),
                badges));
        }

        if (selectedId.HasValue)
        {
            SetSelectionSilently(ContractRows.FirstOrDefault(row => row.Contract.Id == selectedId.Value));
        }
    }

    private async Task SaveDeviceSettingsAsync()
    {
        try
        {
            await _deviceSettingsStore.SaveAsync(new DeviceSettings(CurrentNumberFormat, WorkspacePath));
        }
        catch (IOException)
        {
            StatusMessage = "Lokale Einstellungen konnten nicht gespeichert werden.";
        }
        catch (UnauthorizedAccessException)
        {
            StatusMessage = "Keine Berechtigung zum Speichern der lokalen Einstellungen.";
        }
    }
}

public sealed record ContractRowViewModel(
    Contract Contract,
    string Subtitle,
    string DeadlineText,
    IReadOnlyList<BadgeViewModel> Badges)
{
    public string Title => Contract.Title;

    public bool HasBadges => Badges.Count > 0;
}

public sealed record TimelineGroupViewModel(
    BadgeViewModel Badge,
    string Summary,
    IReadOnlyList<TimelineRowViewModel> Rows);

/// <summary>Zeile in der Übersicht, die per Doppelklick ihren Vertrag öffnet.</summary>
public interface IContractLink
{
    Guid ContractId { get; }
}

public sealed record TimelineRowViewModel(
    Guid ContractId,
    string Title,
    string PartnerName,
    string TermText,
    string NoticeText,
    double BarStart,
    double BarEnd,
    bool Continues,
    bool IsOpenEnded,
    double? NoticeMarker,
    Avalonia.Media.IBrush BarBrush,
    IReadOnlyList<double> GridLines) : IContractLink
{
    public bool HasNoticeText => NoticeText.Length > 0;
}

public sealed record DeadlineRowViewModel(
    Guid ContractId,
    string PartnerName,
    string Title,
    string DeadlineText) : IContractLink;

public sealed record CostSummaryViewModel(
    string Label,
    string FormattedMonthlyAmount,
    string FormattedYearlyAmount);

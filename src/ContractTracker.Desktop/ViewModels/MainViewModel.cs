using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ContractTracker.Application.Calendar;
using ContractTracker.Application.Contracts;
using ContractTracker.Application.Costs;
using ContractTracker.Application.Formatting;
using ContractTracker.Application.Settings;
using ContractTracker.Application.Workspaces;
using ContractTracker.Desktop.Controls;
using ContractTracker.Desktop.Localization;
using ContractTracker.Domain.Localization;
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
    private bool _isRefreshingLanguage;

    private static readonly int[] TimelineRangeMonths = [6, 12, 24, 36];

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

    // Auswahllisten mit übersetzten Texten werden beim Sprachwechsel neu erzeugt.
    [ObservableProperty]
    public partial IReadOnlyList<SelectionOption<NumberFormatPreference>> NumberFormatOptions { get; set; } = CreateNumberFormatOptions();

    // Navigation
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsOverviewPage), nameof(IsContractsPage), nameof(IsSettingsPage))]
    public partial AppPage CurrentPage { get; set; } = AppPage.Overview;

    public bool IsOverviewPage => CurrentPage == AppPage.Overview;
    public bool IsContractsPage => CurrentPage == AppPage.Contracts;
    public bool IsSettingsPage => CurrentPage == AppPage.Settings;

    // Einstellungen
    [ObservableProperty]
    public partial SelectionOption<NumberFormatPreference> SelectedNumberFormat { get; set; } = CreateNumberFormatOptions()[0];

    public string NumberFormatPreview => NumberFormatService.FormatMoney(1234.50m, "CHF", CurrentNumberFormat);

    // Arbeitsbereich
    [ObservableProperty] public partial string WorkspacePath { get; set; } = string.Empty;
    [ObservableProperty] public partial string WorkspacePassword { get; set; } = string.Empty;

    /// <summary>Zeigt das Passwort im Klartext; wird nach jedem Entsperren wieder verborgen.</summary>
    [ObservableProperty] public partial bool IsPasswordRevealed { get; set; }
    [ObservableProperty] public partial string WorkspaceState { get; set; } = DesktopTexts.Get("Workspace_Locked");

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsLocked), nameof(CanEdit))]
    public partial bool IsUnlocked { get; set; }

    public bool IsLocked => !IsUnlocked;

    [ObservableProperty] public partial bool IsBusy { get; set; }
    [ObservableProperty] public partial string StatusMessage { get; set; } = DesktopTexts.Get("Status_Ready");

    // Übersicht
    [ObservableProperty] public partial int ContractCount { get; set; }
    [ObservableProperty] public partial int OverdueCount { get; set; }
    [ObservableProperty] public partial int IncompleteCount { get; set; }
    public ObservableCollection<DeadlineRowViewModel> Deadlines { get; } = [];
    public ObservableCollection<CostSummaryViewModel> Summaries { get; } = [];
    public ObservableCollection<ExpiryRowViewModel> WarrantyRows { get; } = [];
    public ObservableCollection<ExpiryRowViewModel> CardRows { get; } = [];
    [ObservableProperty] public partial string WarrantyCasesText { get; set; } = string.Empty;

    // Timeline
    [ObservableProperty]
    public partial IReadOnlyList<SelectionOption<int>> TimelineRangeOptions { get; set; } = CreateTimelineRangeOptions();

    [ObservableProperty]
    public partial SelectionOption<int> SelectedTimelineRange { get; set; } = CreateTimelineRangeOptions()[1];

    [ObservableProperty] public partial IReadOnlyList<TimelineAxisLabel> TimelineLabels { get; set; } = [];
    [ObservableProperty] public partial IReadOnlyList<double> TimelineGridLines { get; set; } = [];
    public ObservableCollection<TimelineGroupViewModel> TimelineGroups { get; } = [];

    // Kategorien (Badges)
    public ObservableCollection<BadgeViewModel> CategoryList { get; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<ColorOption> ColorOptions { get; set; } = CreateColorOptions();

    [ObservableProperty] public partial string NewCategoryName { get; set; } = string.Empty;

    [ObservableProperty]
    public partial ColorOption NewCategoryColor { get; set; } = new(CategoryColor.Teal, BadgePalette.Label(CategoryColor.Teal));

    // Verträge
    [ObservableProperty] public partial string SearchText { get; set; } = string.Empty;
    public ObservableCollection<ContractRowViewModel> ContractRows { get; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<SelectionOption<ContractListFilter>> ContractFilterOptions { get; set; } = CreateContractFilterOptions();

    [ObservableProperty]
    public partial SelectionOption<ContractListFilter> SelectedContractFilter { get; set; } = CreateContractFilterOptions()[0];

    [ObservableProperty] public partial string ContractCountsText { get; set; } = string.Empty;

    [ObservableProperty] public partial ContractRowViewModel? SelectedContract { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasEditor), nameof(IsListEnabled))]
    public partial ContractEditorViewModel? Editor { get; set; }

    public bool HasEditor => Editor is not null;

    /// <summary>Während ungespeicherter Änderungen ist die Liste gesperrt, damit nichts verloren geht.</summary>
    public bool IsListEnabled => Editor is null || !Editor.IsDirty;

    // Während des Sprachwechsels kann die ComboBox die Auswahl kurz auf null setzen.
    private NumberFormatPreference CurrentNumberFormat => SelectedNumberFormat?.Value ?? NumberFormatPreference.Switzerland;

    private DateOnly Today => DateOnly.FromDateTime(_timeProvider.GetLocalNow().DateTime);

    public async Task InitializeAsync()
    {
        _isInitializing = true;
        try
        {
            var settings = await _deviceSettingsStore.LoadAsync();
            SelectedNumberFormat = NumberFormatOptions.First(option => option.Value == settings.NumberFormat);
            SelectedLanguage = LanguageOptions.First(option => option.Value == TextCulture.Language);
            WorkspacePath = settings.LastWorkspacePath ?? string.Empty;
            AdditionalBackupPath = settings.AdditionalBackupPath ?? string.Empty;
            StatusMessage = DesktopTexts.Get("Status_SettingsLoaded");
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            StatusMessage = DesktopTexts.Get("Status_SettingsReadFailed");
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
    [ObservableProperty] public partial string AppVersionText { get; set; } = DesktopTexts.Format("App_Version", AppVersion.Current);

    /// <summary>Letztes Ergebnis, damit die Meldung beim Sprachwechsel neu formuliert werden kann.</summary>
    private UpdateCheckResult? _lastUpdate;

    [ObservableProperty] public partial string UpdateStatus { get; set; } = UpdateText(null);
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
            _lastUpdate = result;
            UpdateStatus = UpdateText(result);
            IsUpdateAvailable = result.State == UpdateCheckState.Available;
            if (!silent || IsUpdateAvailable)
            {
                StatusMessage = UpdateStatus;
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
            StatusMessage = DesktopTexts.Get("Update_SaveFirst");
            CurrentPage = AppPage.Contracts;
            return;
        }

        if (!await _dialogs.ConfirmAsync(
                DesktopTexts.Get("Confirm_UpdateTitle"),
                DesktopTexts.Get("Confirm_UpdateMessage"),
                DesktopTexts.Get("Confirm_UpdateAction")))
        {
            return;
        }

        IsBusy = true;
        UpdateStatus = DesktopTexts.Get("Update_Downloading");
        // Datenbank sauber schliessen; die App startet nach dem Update neu.
        await CloseSessionAsync();
        IsUnlocked = false;
        WorkspaceState = DescribeWorkspaceState();
        Editor = null;
        _contracts = [];
        RefreshViews();

        var outcome = await _updates.DownloadAndRestartAsync();
        _lastUpdate = outcome;
        UpdateStatus = UpdateText(outcome);
        StatusMessage = UpdateStatus;
        IsBusy = false;
    }

    public async ValueTask CloseSessionAsync()
    {
        if (_session is not null)
        {
            _session.StateChanged -= OnSessionStateChanged;
            await _session.DisposeAsync();
            _session = null;
        }

        IsReadOnly = false;
        HasConflict = false;
        WorkspaceNotice = string.Empty;
        LastSavedText = string.Empty;
        Backups.Clear();
    }

    [RelayCommand]
    private void Navigate(AppPage page) => CurrentPage = page;

    // Sprachnamen stehen bewusst in der jeweiligen Sprache, damit man sie immer findet.
    public IReadOnlyList<SelectionOption<AppLanguage>> LanguageOptions { get; } =
    [
        new(AppLanguage.German, "Deutsch"),
        new(AppLanguage.English, "English"),
    ];

    [ObservableProperty]
    public partial SelectionOption<AppLanguage> SelectedLanguage { get; set; } = new(TextCulture.Language, TextCulture.Language == AppLanguage.English ? "English" : "Deutsch");

    partial void OnSelectedLanguageChanged(SelectionOption<AppLanguage> value)
    {
        if (_isInitializing || value.Value == TextCulture.Language)
        {
            return;
        }

        LanguageService.Apply(value.Value);
        RefreshAfterLanguageChange();
        StatusMessage = DesktopTexts.Get("Status_LanguageChanged");
        _ = SaveDeviceSettingsAsync();
    }

    /// <summary>Baut Texte neu auf, die im ViewModel berechnet werden.</summary>
    private void RefreshAfterLanguageChange()
    {
        var numberFormat = CurrentNumberFormat;
        var range = SelectedTimelineRange?.Value ?? 12;
        var filter = SelectedContractFilter?.Value ?? ContractListFilter.Current;
        var color = NewCategoryColor?.Value ?? CategoryColor.Teal;

        _isRefreshingLanguage = true;
        try
        {
            NumberFormatOptions = CreateNumberFormatOptions();
            SelectedNumberFormat = NumberFormatOptions.First(option => option.Value == numberFormat);
            TimelineRangeOptions = CreateTimelineRangeOptions();
            SelectedTimelineRange = TimelineRangeOptions.FirstOrDefault(option => option.Value == range) ?? TimelineRangeOptions[1];
            ContractFilterOptions = CreateContractFilterOptions();
            SelectedContractFilter = ContractFilterOptions.First(option => option.Value == filter);
            ColorOptions = CreateColorOptions();
            NewCategoryColor = ColorOptions.First(option => option.Value == color);
        }
        finally
        {
            _isRefreshingLanguage = false;
        }

        RefreshWorkspaceStatus();
        _ = RefreshBackupsAsync();
        UpdateStatus = UpdateText(_lastUpdate);
        AppVersionText = DesktopTexts.Format("App_Version", AppVersion.Current);
        OnPropertyChanged(nameof(NumberFormatPreview));
        Editor?.RefreshLanguage();
        RefreshViews();
    }

    private static SelectionOption<NumberFormatPreference>[] CreateNumberFormatOptions() =>
    [
        new(NumberFormatPreference.Switzerland, DesktopTexts.Get("NumberFormat_Switzerland")),
        new(NumberFormatPreference.Germany, DesktopTexts.Get("NumberFormat_Germany")),
    ];

    private static SelectionOption<int>[] CreateTimelineRangeOptions() =>
        TimelineRangeMonths.Select(months => new SelectionOption<int>(months, DesktopTexts.Format("Timeline_Months", months))).ToArray();

    private static SelectionOption<ContractListFilter>[] CreateContractFilterOptions() =>
    [
        new(ContractListFilter.Current, DesktopTexts.Get("Filter_Current")),
        new(ContractListFilter.Historical, DesktopTexts.Get("Filter_Historical")),
        new(ContractListFilter.All, DesktopTexts.Get("Filter_All")),
    ];

    private static ColorOption[] CreateColorOptions() =>
        Enum.GetValues<CategoryColor>().Select(color => new ColorOption(color, BadgePalette.Label(color))).ToArray();

    private string DescribeWorkspaceState() =>
        IsUnlocked && _session is not null
            ? DesktopTexts.Format(
                _session.IsReadOnly ? "Workspace_UnlockedReadOnly" : "Workspace_Unlocked",
                _session.Info.SchemaVersion,
                _session.Info.EncryptionProvider)
            : DesktopTexts.Get("Workspace_Locked");

    private static string UpdateText(UpdateCheckResult? result) => result?.State switch
    {
        null => DesktopTexts.Get("Update_NotChecked"),
        UpdateCheckState.UpToDate => DesktopTexts.Format("Update_UpToDate", AppVersion.Current),
        UpdateCheckState.Available => DesktopTexts.Format("Update_Available", result.AvailableVersion, AppVersion.Current),
        UpdateCheckState.NotInstalled => DesktopTexts.Get("Update_NotInstalled"),
        UpdateCheckState.Installing => DesktopTexts.Get("Update_Installing"),
        UpdateCheckState.InstallFailed => DesktopTexts.Format("Update_Failed", result.ErrorDetail),
        _ => DesktopTexts.Format("Update_CheckFailed", result.ErrorDetail),
    };

    partial void OnSelectedNumberFormatChanged(SelectionOption<NumberFormatPreference> value)
    {
        if (_isRefreshingLanguage || value is null)
        {
            return;
        }

        OnPropertyChanged(nameof(NumberFormatPreview));
        Editor?.RefreshFormatting();
        RefreshViews();

        if (!_isInitializing)
        {
            StatusMessage = DesktopTexts.Format("Status_NumberFormatChanged", value.Label);
            _ = SaveDeviceSettingsAsync();
        }
    }

    partial void OnSearchTextChanged(string value) => RefreshContractRows();

    partial void OnSelectedContractFilterChanged(SelectionOption<ContractListFilter> value)
    {
        if (!_isRefreshingLanguage && value is not null)
        {
            RefreshContractRows();
        }
    }

    partial void OnSelectedTimelineRangeChanged(SelectionOption<int> value)
    {
        if (!_isRefreshingLanguage && value is not null)
        {
            RefreshTimeline();
        }
    }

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
        var folder = await _dialogs.PickFolderAsync(DesktopTexts.Get("Picker_WorkspaceFolder"));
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
        await RunWorkspaceOperationAsync(async () =>
        {
            try
            {
                return await _workspaceDatabase.OpenAsync(WorkspacePath, WorkspacePassword);
            }
            catch (WorkspaceInUseException exception)
            {
                var mode = await AskOpenModeAsync(exception.Usage) ?? throw new OperationCanceledException();
                return await _workspaceDatabase.OpenAsync(WorkspacePath, WorkspacePassword, mode);
            }
        });
    }

    /// <summary>Belegter Arbeitsbereich: nur lesend öffnen oder – bei veralteter Meldung – nach Warnung übernehmen.</summary>
    private async Task<WorkspaceOpenMode?> AskOpenModeAsync(WorkspaceUsage usage)
    {
        var when = usage.RenewedUtc.ToLocalTime().ToString("g", TextCulture.Current);
        if (usage.IsStale)
        {
            return await _dialogs.ChooseAsync(
                    DesktopTexts.Get("Open_StaleTitle"),
                    DesktopTexts.Format("Open_StaleMessage", usage.ComputerName, when),
                    [DesktopTexts.Get("Open_ReadOnly"), DesktopTexts.Get("Open_TakeOver")]) switch
            {
                0 => WorkspaceOpenMode.ReadOnly,
                1 => WorkspaceOpenMode.TakeOver,
                _ => null,
            };
        }

        return await _dialogs.ChooseAsync(
                DesktopTexts.Get("Open_InUseTitle"),
                DesktopTexts.Format("Open_InUseMessage", usage.ComputerName, when),
                [DesktopTexts.Get("Open_ReadOnly")]) == 0
            ? WorkspaceOpenMode.ReadOnly
            : null;
    }

    [RelayCommand]
    private async Task LockWorkspaceAsync()
    {
        if (Editor?.IsDirty == true)
        {
            StatusMessage = DesktopTexts.Get("Status_UnsavedChanges");
            CurrentPage = AppPage.Contracts;
            return;
        }

        await CloseSessionAsync();
        IsUnlocked = false;
        WorkspaceState = DescribeWorkspaceState();
        Editor = null;
        SelectedContract = null;
        _contracts = [];
        _categories = [];
        RefreshViews();
        StatusMessage = DesktopTexts.Get("Status_Locked");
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
            StatusMessage = DesktopTexts.Format("Status_NotSaved", string.Join(" ", errors));
            return;
        }

        try
        {
            await _session.Contracts.SaveAsync(contract);
            Editor.MarkSaved();
            Editor.SetChangeLog(await _session.Contracts.GetChangeLogAsync(contract.Id));
            await ReloadContractsAsync();
            OnPropertyChanged(nameof(IsListEnabled));
            StatusMessage = DesktopTexts.Format("Status_Saved", contract.Title);
        }
        catch (ContractValidationException exception)
        {
            StatusMessage = DesktopTexts.Format("Status_NotSaved", exception.Message);
        }
        catch (WorkspaceConflictException exception)
        {
            // Lokal gespeichert, nur nicht zurückgeschrieben; die Entscheidung folgt sofort.
            StatusMessage = exception.Message;
        }
        catch (WorkspaceException exception)
        {
            StatusMessage = DesktopTexts.Format("Status_NotSaved", exception.Message);
        }

        await CheckConflictAsync();
    }

    [RelayCommand]
    private async Task DiscardChangesAsync()
    {
        if (Editor is null)
        {
            return;
        }

        if (Editor.IsDirty && !await _dialogs.ConfirmAsync(
                DesktopTexts.Get("Confirm_DiscardTitle"),
                DesktopTexts.Get("Confirm_DiscardMessage"),
                DesktopTexts.Get("Confirm_DiscardAction")))
        {
            return;
        }

        var stored = _contracts.FirstOrDefault(contract => contract.Id == Editor.ContractId);
        var wasNew = Editor.IsNew;

        // Die geänderte Maske zuerst schliessen: OpenEditorAsync ersetzt absichtlich keine
        // Maske mit ungespeicherten Änderungen und hätte den alten Stand sonst behalten.
        Editor = null;
        if (!wasNew && stored is not null)
        {
            await OpenEditorAsync(stored, isNew: false);
        }

        StatusMessage = DesktopTexts.Get("Status_Discarded");
    }

    [RelayCommand]
    private async Task ExportAllDeadlinesAsync()
    {
        var events = DeadlineCalendarService.CreateNoticeDeadlineEvents(_contracts);
        if (events.Count == 0)
        {
            StatusMessage = DesktopTexts.Get("Status_NoCalendarDeadlines");
            return;
        }

        await ExportAsync(events, DesktopTexts.Get("Calendar_FileNameAll"));
    }

    [RelayCommand]
    private async Task ExportEditorDeadlineAsync()
    {
        if (Editor?.TryBuildForPreview() is not { } contract)
        {
            StatusMessage = DesktopTexts.Get("Status_ContractIncomplete");
            return;
        }

        if (Editor.IsDirty)
        {
            StatusMessage = DesktopTexts.Get("Status_SaveBeforeCalendar");
            return;
        }

        var events = DeadlineCalendarService.CreateNoticeDeadlineEvents([contract]);
        if (events.Count == 0)
        {
            StatusMessage = DesktopTexts.Get("Status_NoContractDeadline");
            return;
        }

        await ExportAsync(events, DesktopTexts.Get("Calendar_FileNameOne"));
    }

    private async Task ExportAsync(IReadOnlyList<CalendarEvent> events, string fileName)
    {
        try
        {
            var saved = await _dialogs.SaveTextFileAsync(
                DesktopTexts.Get("Picker_ExportCalendar"),
                $"{fileName}.{_calendarWriter.FileExtension}",
                _calendarWriter.FileExtension,
                DesktopTexts.Get("Picker_CalendarFileType"),
                _calendarWriter.Write(events));

            StatusMessage = saved
                ? DesktopTexts.Format("Status_CalendarExported", events.Count)
                : DesktopTexts.Get("Status_ExportCancelled");
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            StatusMessage = DesktopTexts.Format("Status_ExportFailed", exception.Message);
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
                ? DesktopTexts.Get("Status_AlreadyOpenDirty")
                : DesktopTexts.Get("Status_UnsavedChanges");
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
            StatusMessage = DesktopTexts.Get("Status_ContractNotFound");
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
            StatusMessage = DesktopTexts.Get("Status_UnsavedChanges");
            return;
        }

        var editor = new ContractEditorViewModel(contract, isNew, _categories, () => CurrentNumberFormat, () => Today, _dialogs.ConfirmAsync);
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
            StatusMessage = DesktopTexts.Get("Status_SaveBeforeAttach");
            return;
        }

        var paths = await _dialogs.PickFilesAsync(DesktopTexts.Get("Picker_AttachFiles"));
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
            ? DesktopTexts.Format("Status_FilesAttached", added)
            : DesktopTexts.Format("Status_FilesAttachedPartly", added, string.Join(" ", errors));
        await CheckConflictAsync();
    }

    [RelayCommand]
    private async Task ExportAllAttachmentsAsync()
    {
        if (_session is null || Editor is not { } editor || editor.Attachments.Count == 0)
        {
            return;
        }

        var folder = await _dialogs.PickFolderAsync(DesktopTexts.Get("Picker_ExportFolder"));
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
            ? DesktopTexts.Format("Status_FilesExported", exported, folder)
            : DesktopTexts.Format("Status_FilesExportedPartly", exported, string.Join(" ", errors));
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
                ? DesktopTexts.Format("Status_FileOpened", row.FileName)
                : DesktopTexts.Format("Status_FileNotOpened", row.FileName);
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
                DesktopTexts.Get("Picker_ExportFile"),
                row.FileName,
                stream => _session.Attachments.ExportAsync(row.Attachment.Id, stream));
            StatusMessage = saved ? DesktopTexts.Format("Status_FileExported", row.FileName) : DesktopTexts.Get("Status_ExportCancelled");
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

        if (!await _dialogs.ConfirmAsync(
                DesktopTexts.Get("Confirm_DeleteFileTitle"),
                DesktopTexts.Format("Confirm_DeleteFileMessage", row.FileName),
                DesktopTexts.Get("Confirm_DeleteFileAction")))
        {
            return;
        }

        try
        {
            await _session.Attachments.DeleteAsync(row.Attachment.Id);
            await RefreshEditorAfterAttachmentChangeAsync(editor);
            StatusMessage = DesktopTexts.Format("Status_FileRemoved", row.FileName);
        }
        catch (Exception exception) when (exception is WorkspaceException or IOException or UnauthorizedAccessException)
        {
            StatusMessage = exception.Message;
        }

        await CheckConflictAsync();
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

    // Konfliktschutz: Zustand der Sitzung (lesend, Konflikt) für Banner und Schaltflächen.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanEdit))]
    public partial bool IsReadOnly { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanEdit))]
    public partial bool HasConflict { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasWorkspaceNotice))]
    public partial string WorkspaceNotice { get; set; } = string.Empty;

    public bool HasWorkspaceNotice => WorkspaceNotice.Length > 0;

    /// <summary>Schreibende Aktionen nur, wenn entsperrt, nicht lesend und ohne offenen Konflikt.</summary>
    public bool CanEdit => IsUnlocked && !IsReadOnly && !HasConflict;

    [ObservableProperty] public partial string LastSavedText { get; set; } = string.Empty;

    private void OnSessionStateChanged(object? sender, EventArgs e) =>
        Dispatcher.UIThread.Post(() =>
        {
            RefreshWorkspaceStatus();
            if (IsReadOnly)
            {
                StatusMessage = WorkspaceNotice;
            }
        });

    private void RefreshWorkspaceStatus()
    {
        var session = _session;
        IsReadOnly = session?.IsReadOnly == true;
        HasConflict = session?.HasConflict == true;
        WorkspaceState = DescribeWorkspaceState();
        LastSavedText = session?.LastSavedUtc is { } saved
            ? DesktopTexts.Format("Workspace_LastSaved", saved.ToLocalTime().ToString("t", TextCulture.Current))
            : string.Empty;

        var other = session?.OtherUsage;
        var when = other?.RenewedUtc.ToLocalTime().ToString("g", TextCulture.Current);
        WorkspaceNotice = session switch
        {
            null => string.Empty,
            { HasConflict: true } => DesktopTexts.Get("Notice_Conflict"),
            { ReadOnlyReason: ReadOnlyReason.InUseElsewhere } when other is not null => DesktopTexts.Format("Notice_InUseElsewhere", other.ComputerName, when),
            { ReadOnlyReason: ReadOnlyReason.InUseElsewhere } => DesktopTexts.Get("Notice_ReadOnlyChosen"),
            { ReadOnlyReason: ReadOnlyReason.OlderThanKnown } => DesktopTexts.Get("Notice_OlderThanKnown"),
            { ReadOnlyReason: ReadOnlyReason.UsageLost } when other is not null => DesktopTexts.Format("Notice_UsageLost", other.ComputerName),
            { ReadOnlyReason: ReadOnlyReason.UsageLost } => DesktopTexts.Get("Notice_UsageLostUnknown"),
            _ => string.Empty,
        };
    }

    /// <summary>Nach jeder schreibenden Aktion: Ist ein Konflikt entstanden, entscheiden lassen.</summary>
    private async Task CheckConflictAsync()
    {
        RefreshWorkspaceStatus();
        if (_session is not { HasConflict: true } session)
        {
            return;
        }

        var choice = await _dialogs.ChooseAsync(
            DesktopTexts.Get("Conflict_Title"),
            DesktopTexts.Get("Conflict_Message"),
            [DesktopTexts.Get("Conflict_KeepWorkspace"), DesktopTexts.Get("Conflict_KeepMine")]);
        if (choice is null)
        {
            StatusMessage = DesktopTexts.Get("Status_ConflictPending");
            return;
        }

        try
        {
            var keepWorkspace = choice == 0;
            var copy = await session.ResolveConflictAsync(keepWorkspace ? ConflictChoice.KeepWorkspace : ConflictChoice.KeepMine);
            StatusMessage = DesktopTexts.Format(keepWorkspace ? "Status_ConflictKeptWorkspace" : "Status_ConflictKeptMine", copy);
        }
        catch (WorkspaceException exception)
        {
            StatusMessage = exception.Message;
        }

        // Die Maske zeigt danach den gültigen Stand.
        var openId = Editor?.ContractId;
        Editor = null;
        await ReloadContractsAsync();
        if (openId is { } id && _contracts.FirstOrDefault(contract => contract.Id == id) is { } stored)
        {
            await OpenEditorAsync(stored, isNew: false);
        }

        RefreshWorkspaceStatus();
        await RefreshBackupsAsync();
    }

    [RelayCommand]
    private Task ResolveConflictAsync() => CheckConflictAsync();

    /// <summary>
    /// Lesende Sitzung zum Bearbeiten wechseln, ohne erneute Passworteingabe. Eine aktive
    /// fremde Nutzung wird nie verdrängt; eine veraltete nur nach Warnung.
    /// </summary>
    [RelayCommand]
    private async Task SwitchToWritableAsync()
    {
        if (_session is not { IsReadOnly: true } session)
        {
            return;
        }

        // Ungespeicherte Eingaben beruhen auf dem alten Stand und würden ihn sonst zurückschreiben.
        if (Editor is { IsDirty: true } && !await _dialogs.ConfirmAsync(
                DesktopTexts.Get("Confirm_SwitchTitle"),
                DesktopTexts.Get("Confirm_SwitchMessage"),
                DesktopTexts.Get("Confirm_SwitchAction")))
        {
            return;
        }

        IsBusy = true;
        bool switched;
        try
        {
            try
            {
                switched = await session.SwitchToWritableAsync();
            }
            catch (WorkspaceInUseException exception) when (exception.Usage.IsStale)
            {
                var when = exception.Usage.RenewedUtc.ToLocalTime().ToString("g", TextCulture.Current);
                if (await _dialogs.ChooseAsync(
                        DesktopTexts.Get("Open_StaleTitle"),
                        DesktopTexts.Format("Open_StaleMessage", exception.Usage.ComputerName, when),
                        [DesktopTexts.Get("Open_TakeOver")]) != 0)
                {
                    return;
                }

                switched = await session.SwitchToWritableAsync(takeOverStale: true);
            }
        }
        catch (WorkspaceInUseException exception)
        {
            StatusMessage = DesktopTexts.Format(
                "Status_StillInUse",
                exception.Usage.ComputerName,
                exception.Usage.RenewedUtc.ToLocalTime().ToString("g", TextCulture.Current));
            RefreshWorkspaceStatus();
            return;
        }
        catch (WorkspaceException exception)
        {
            StatusMessage = exception.Message;
            RefreshWorkspaceStatus();
            return;
        }
        finally
        {
            IsBusy = false;
        }

        var openId = Editor?.ContractId;
        Editor = null;
        await ReloadContractsAsync();
        if (openId is { } id && _contracts.FirstOrDefault(contract => contract.Id == id) is { } stored)
        {
            await OpenEditorAsync(stored, isNew: false);
        }

        RefreshWorkspaceStatus();
        await RefreshBackupsAsync();
        StatusMessage = switched ? DesktopTexts.Get("Status_SwitchedToWritable") : WorkspaceNotice;
    }

    // Sicherungen
    public ObservableCollection<BackupRowViewModel> Backups { get; } = [];

    [ObservableProperty] public partial decimal? BackupKeepCount { get; set; } = BackupRetention.Default.KeepCount;
    [ObservableProperty] public partial decimal? BackupKeepDays { get; set; } = BackupRetention.Default.KeepDays;
    [ObservableProperty] public partial string BackupStatusText { get; set; } = string.Empty;
    [ObservableProperty] public partial string BackupErrorText { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasAdditionalBackupPath))]
    public partial string AdditionalBackupPath { get; set; } = string.Empty;

    public bool HasAdditionalBackupPath => AdditionalBackupPath.Length > 0;

    [ObservableProperty] public partial string AdditionalBackupStatusText { get; set; } = string.Empty;

    private async Task RefreshBackupsAsync()
    {
        Backups.Clear();
        if (_session is not { } session)
        {
            return;
        }

        try
        {
            var retention = await session.Backups.GetRetentionAsync();
            BackupKeepCount = retention.KeepCount;
            BackupKeepDays = retention.KeepDays;
            var list = await session.Backups.ListAsync();
            foreach (var backup in list)
            {
                Backups.Add(new BackupRowViewModel(backup, RestoreBackupAsync));
            }

            var latest = list.FirstOrDefault(backup => !backup.IsAdditionalLocation);
            BackupStatusText = latest is null
                ? DesktopTexts.Get("Backup_None")
                : DesktopTexts.Format("Backup_Last", BackupRowViewModel.FormatTime(latest.CreatedUtc), BackupRowViewModel.ReasonText(latest.Reason));
        }
        catch (Exception exception) when (exception is WorkspaceException or IOException or UnauthorizedAccessException)
        {
            BackupStatusText = exception.Message;
        }

        BackupErrorText = session.Backups.LastAutomaticError is { } error
            ? DesktopTexts.Format("Backup_AutomaticError", error)
            : string.Empty;
        var status = session.Backups.AdditionalStatus;
        AdditionalBackupStatusText = !HasAdditionalBackupPath ? DesktopTexts.Get("Backup_AdditionalNone")
            : status.LastError is { } additionalError ? "⚠ " + additionalError
            : status.LastSuccessUtc is { } success ? DesktopTexts.Format("Backup_AdditionalSuccess", BackupRowViewModel.FormatTime(success))
            : DesktopTexts.Get("Backup_AdditionalPending");
    }

    [RelayCommand]
    private async Task BackupNowAsync()
    {
        if (_session is null)
        {
            return;
        }

        IsBusy = true;
        try
        {
            var backup = await _session.Backups.CreateAsync(BackupReason.Manual);
            StatusMessage = DesktopTexts.Format("Status_BackupCreated", BackupRowViewModel.FormatTime(backup.CreatedUtc));
        }
        catch (Exception exception) when (exception is WorkspaceException or IOException or UnauthorizedAccessException)
        {
            StatusMessage = exception.Message;
        }
        finally
        {
            IsBusy = false;
        }

        await RefreshBackupsAsync();
    }

    [RelayCommand]
    private async Task SaveBackupRetentionAsync()
    {
        if (_session is null)
        {
            return;
        }

        var retention = BackupKeepCount is { } count && BackupKeepDays is { } days
            && count == decimal.Truncate(count) && days == decimal.Truncate(days)
            && count is >= BackupRetention.MinCount and <= BackupRetention.MaxCount
            && days is >= BackupRetention.MinDays and <= BackupRetention.MaxDays
            ? new BackupRetention((int)count, (int)days)
            : null;
        if (retention is null)
        {
            StatusMessage = DesktopTexts.Get("Status_RetentionInvalid");
            return;
        }

        try
        {
            await _session.Backups.SaveRetentionAsync(retention);
            StatusMessage = DesktopTexts.Format("Status_RetentionSaved", retention.KeepCount, retention.KeepDays);
        }
        catch (WorkspaceException exception)
        {
            StatusMessage = exception.Message;
        }

        await CheckConflictAsync();
        await RefreshBackupsAsync();
    }

    [RelayCommand]
    private async Task PickAdditionalBackupFolderAsync()
    {
        var folder = await _dialogs.PickFolderAsync(DesktopTexts.Get("Picker_AdditionalBackup"));
        if (folder is null)
        {
            return;
        }

        AdditionalBackupPath = folder;
        await SaveDeviceSettingsAsync();
        if (_session is not null)
        {
            _session.Backups.AdditionalLocation = folder;
            if (CanEdit)
            {
                // Sofort eine Sicherung dorthin: prüft Erreichbarkeit und Schreibbarkeit.
                await BackupNowAsync();
                return;
            }
        }

        await RefreshBackupsAsync();
    }

    [RelayCommand]
    private async Task RemoveAdditionalBackupFolderAsync()
    {
        AdditionalBackupPath = string.Empty;
        if (_session is not null)
        {
            _session.Backups.AdditionalLocation = null;
        }

        await SaveDeviceSettingsAsync();
        StatusMessage = DesktopTexts.Get("Status_AdditionalRemoved");
        await RefreshBackupsAsync();
    }

    private async Task RestoreBackupAsync(BackupRowViewModel row)
    {
        if (_session is null)
        {
            return;
        }

        var folder = await _dialogs.PickFolderAsync(DesktopTexts.Get("Picker_RestoreFolder"));
        if (folder is null)
        {
            return;
        }

        IsBusy = true;
        try
        {
            var result = await _session.Backups.RestoreAsync(row.Backup, folder);
            StatusMessage = result.MissingAttachmentCount == 0
                ? DesktopTexts.Format("Status_Restored", result.WorkspacePath, result.ContractCount, result.AttachmentCount)
                : DesktopTexts.Format("Status_RestoredMissing", result.WorkspacePath, result.ContractCount, result.AttachmentCount, result.MissingAttachmentCount);
        }
        catch (Exception exception) when (exception is WorkspaceException or IOException or UnauthorizedAccessException or ArgumentException)
        {
            StatusMessage = exception.Message;
        }
        finally
        {
            IsBusy = false;
        }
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
            _session.StateChanged += OnSessionStateChanged;
            _session.Backups.AdditionalLocation = string.IsNullOrWhiteSpace(AdditionalBackupPath) ? null : AdditionalBackupPath;
            IsUnlocked = true;
            RefreshWorkspaceStatus();
            await ReloadContractsAsync();
            await RefreshBackupsAsync();
            StatusMessage = _session.IsReadOnly ? WorkspaceNotice : DesktopTexts.Get("Status_WorkspaceReady");
            CurrentPage = AppPage.Overview;
            await SaveDeviceSettingsAsync();
        }
        catch (OperationCanceledException)
        {
            StatusMessage = DesktopTexts.Get("Status_OpenCancelled");
        }
        catch (ArgumentException exception)
        {
            StatusMessage = exception.Message;
        }
        catch (FileNotFoundException)
        {
            StatusMessage = DesktopTexts.Get("Status_WorkspaceNotFound");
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
            StatusMessage = DesktopTexts.Get("Status_FolderNoPermission");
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

        RefreshWarrantiesAndCards(today);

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
            StatusMessage = DesktopTexts.Format("Status_CategoryCreated", category.Name);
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

        await CheckConflictAsync();
    }

    private async Task DeleteCategoryAsync(BadgeViewModel badge)
    {
        if (_session is null || badge.Category is null)
        {
            return;
        }

        if (!await _dialogs.ConfirmAsync(
                DesktopTexts.Get("Confirm_DeleteCategoryTitle"),
                DesktopTexts.Format("Confirm_DeleteCategoryMessage", badge.Name),
                DesktopTexts.Get("Confirm_DeleteCategoryAction")))
        {
            return;
        }

        try
        {
            await _session.Categories.DeleteAsync(badge.Category.Id);
            await ReloadAfterCategoryChangeAsync();
            StatusMessage = DesktopTexts.Format("Status_CategoryDeleted", badge.Name);
        }
        catch (WorkspaceException exception)
        {
            StatusMessage = exception.Message;
        }

        await CheckConflictAsync();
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
        var culture = TextCulture.Current;

        TimelineLabels =
        [
            new TimelineAxisLabel(0, DesktopTexts.Get("Timeline_Today")),
            .. timeline.Ticks
                .Where(tick => tick.Position > 0.04)
                .Select(tick => new TimelineAxisLabel(tick.Position, tick.Date.ToString("MMM yy", culture))),
        ];
        TimelineGridLines = timeline.Ticks.Select(tick => tick.Position).ToArray();

        TimelineGroups.Clear();
        foreach (var group in timeline.Groups)
        {
            var badge = new BadgeViewModel(group.Category);
            var count = group.Entries.Count == 1 ? DesktopTexts.Get("Timeline_OneContract") : DesktopTexts.Format("Timeline_Contracts", group.Entries.Count);
            var next = group.NextTermEnd is { } nextEnd
                ? DesktopTexts.Format("Timeline_NextEnd", RemainingPhrase(today, nextEnd))
                : DesktopTexts.Get("Timeline_NoEnd");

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
                        : DesktopTexts.Format("Timeline_Notice", Labels.DeadlineSummary(entry.Notice, today)),
                    entry.BarStart,
                    entry.BarEnd,
                    entry.ContinuesBeyondRange,
                    entry.State == TimelineEntryState.OpenEnded,
                    entry.NoticeMarker,
                    badge.Foreground,
                    TimelineGridLines)).ToArray()));
        }
    }

    private void RefreshWarrantiesAndCards(DateOnly today)
    {
        var overview = WarrantyAndPaymentOverviewService.Create(_contracts, today);

        WarrantyRows.Clear();
        foreach (var item in overview.Warranties)
        {
            var open = item.OpenEntries switch
            {
                0 => string.Empty,
                1 => DesktopTexts.Get("Warranty_OneOpenSuffix"),
                _ => DesktopTexts.Format("Warranty_OpenSuffix", item.OpenEntries),
            };
            WarrantyRows.Add(new ExpiryRowViewModel(
                item.Contract.Id,
                item.Contract.Title,
                item.Contract.PartnerName,
                ExpiryText(DesktopTexts.Get("Expiry_Warranty"), item.WarrantyEnd, item.DaysRemaining) + open,
                item.IsExpired));
        }

        CardRows.Clear();
        foreach (var item in overview.Cards)
        {
            CardRows.Add(new ExpiryRowViewModel(
                item.Contract.Id,
                item.Contract.Title,
                item.Card.Display,
                ExpiryText(DesktopTexts.Get("Expiry_Card"), item.ValidUntil, item.DaysRemaining),
                item.IsExpired));
        }

        WarrantyCasesText = overview.OpenWarrantyCases switch
        {
            0 => DesktopTexts.Get("Warranty_NoOpenCases"),
            1 => DesktopTexts.Get("Warranty_OneOpenCase"),
            _ => DesktopTexts.Format("Warranty_OpenCases", overview.OpenWarrantyCases),
        };
    }

    private static string ExpiryText(string subject, DateOnly end, int days) => days switch
    {
        -1 => DesktopTexts.Format("Expiry_ExpiredDay", subject, Labels.Date(end)),
        < 0 => DesktopTexts.Format("Expiry_ExpiredDays", subject, -days, Labels.Date(end)),
        0 => DesktopTexts.Format("Expiry_EndsToday", subject, Labels.Date(end)),
        _ => DesktopTexts.Format("Expiry_ValidUntil", subject, Labels.Date(end), SpanText(CalendarSpan.Between(end.AddDays(-days), end))),
    };

    private static string DescribeTerm(TimelineEntry entry, DateOnly today)
    {
        var text = entry.State switch
        {
            TimelineEntryState.OpenEnded => DesktopTexts.Get("Timeline_OpenEnded"),
            TimelineEntryState.EndUnknown => DesktopTexts.Get("Timeline_EndUnknown"),
            _ => entry.TermEnd == today
                ? DesktopTexts.Format("Timeline_EndsToday", Labels.Date(today))
                : DesktopTexts.Format("Timeline_Remaining", SpanText(entry.Remaining!), Labels.Date(entry.TermEnd!.Value)),
        };

        if (entry.Contract.TermStart is { } start && start > today)
        {
            text += DesktopTexts.Format("Timeline_Starts", Labels.Date(start));
        }

        if (entry.Contract.Status == ContractStatus.Terminated)
        {
            text += DesktopTexts.Get("Timeline_Terminated");
        }
        else if (entry.Contract.RenewalType == RenewalType.Automatic && entry.State == TimelineEntryState.Running)
        {
            text += DesktopTexts.Get("Timeline_Renews");
        }

        return text;
    }

    private static string RemainingPhrase(DateOnly today, DateOnly end) =>
        end == today ? DesktopTexts.Get("Timeline_PhraseToday") : DesktopTexts.Format("Timeline_PhraseIn", SpanText(CalendarSpan.Between(today, end)), Labels.Date(end));

    private static string SpanText(CalendarSpan span)
    {
        var years = span.Months / 12;
        var months = span.Months % 12;
        var parts = new List<string>();
        if (years > 0)
        {
            parts.Add(years == 1 ? DesktopTexts.Get("Span_OneYear") : DesktopTexts.Format("Span_Years", years));
        }

        if (months > 0)
        {
            parts.Add(months == 1 ? DesktopTexts.Get("Span_OneMonth") : DesktopTexts.Format("Span_Months", months));
        }

        if (span.Days > 0 || parts.Count == 0)
        {
            parts.Add(span.Days == 1 ? DesktopTexts.Get("Span_OneDay") : DesktopTexts.Format("Span_Days", span.Days));
        }

        return string.Join(" ", parts);
    }

    private void RefreshContractRows()
    {
        var today = Today;
        var search = SearchText.Trim();
        var selectedId = SelectedContract?.Contract.Id;

        var historicalCount = _contracts.Count(contract => ContractLifecycle.IsHistorical(contract, today));
        ContractCountsText = DesktopTexts.Format("Contracts_Counts", _contracts.Count - historicalCount, historicalCount);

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
            await _deviceSettingsStore.SaveAsync(new DeviceSettings(CurrentNumberFormat, WorkspacePath, SelectedLanguage.Value,
                string.IsNullOrWhiteSpace(AdditionalBackupPath) ? null : AdditionalBackupPath));
        }
        catch (IOException)
        {
            StatusMessage = DesktopTexts.Get("Status_SettingsSaveFailed");
        }
        catch (UnauthorizedAccessException)
        {
            StatusMessage = DesktopTexts.Get("Status_SettingsNoPermission");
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

/// <summary>Zeile mit Ablaufdatum (Garantie oder Karte) in der Übersicht.</summary>
public sealed record ExpiryRowViewModel(
    Guid ContractId,
    string Title,
    string Detail,
    string ExpiryText,
    bool IsExpired) : IContractLink;

public sealed record DeadlineRowViewModel(
    Guid ContractId,
    string PartnerName,
    string Title,
    string DeadlineText) : IContractLink;

public sealed record CostSummaryViewModel(
    string Label,
    string FormattedMonthlyAmount,
    string FormattedYearlyAmount);

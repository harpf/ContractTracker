using System;
using System.IO;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using ContractTracker.Desktop.Localization;
using ContractTracker.Desktop.Services;
using ContractTracker.Desktop.ViewModels;
using ContractTracker.Desktop.Views;
using ContractTracker.Infrastructure.Calendar;
using ContractTracker.Infrastructure.Settings;
using ContractTracker.Infrastructure.Workspaces;

namespace ContractTracker.Desktop;

public partial class App : Avalonia.Application
{
    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            SqlCipherWorkspaceDatabase.CleanupTemporaryFiles();
            var workspaceDatabase = new SqlCipherWorkspaceDatabase();
            workspaceDatabase.CleanupStaleWorkingCopies();

            var settingsDirectory = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "ContractTracker");
            var settingsStore = new JsonDeviceSettingsStore(
                Path.Combine(settingsDirectory, "settings.json"));

            // Sprache vor dem ersten Fenster setzen, damit nichts in der falschen Sprache aufblitzt.
            // Im Thread-Pool laden: Die Fortsetzung nach dem Dateizugriff würde sonst auf den
            // hier blockierten UI-Thread warten (Deadlock, sobald settings.json existiert).
            var startSettings = Task.Run(() => settingsStore.LoadAsync()).GetAwaiter().GetResult();
            LanguageService.Apply(startSettings.Language ?? LanguageService.FromSystem());

            var window = new MainWindow();
            var viewModel = new MainViewModel(
                workspaceDatabase,
                settingsStore,
                new IcsCalendarFileWriter(),
                new AvaloniaDialogService(() => window),
                new VelopackUpdateService(AppVersion.UpdateRepositoryUrl),
                TimeProvider.System);
            window.DataContext = viewModel;
            desktop.MainWindow = window;

            // Datenbank beim Beenden sauber schliessen.
            desktop.Exit += (_, _) =>
            {
                // Im Thread-Pool: Zurückschreiben und Freigeben dürfen nicht auf den blockierten UI-Thread warten.
                Task.Run(() => viewModel.CloseSessionAsync().AsTask()).GetAwaiter().GetResult();
                settingsStore.Dispose();
            };
        }

        base.OnFrameworkInitializationCompleted();
    }
}

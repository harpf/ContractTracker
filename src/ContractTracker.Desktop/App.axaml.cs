using System;
using System.IO;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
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

            var settingsDirectory = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "ContractTracker");
            var settingsStore = new JsonDeviceSettingsStore(
                Path.Combine(settingsDirectory, "settings.json"));

            var window = new MainWindow();
            var viewModel = new MainViewModel(
                new SqlCipherWorkspaceDatabase(),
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
                viewModel.CloseSessionAsync().AsTask().GetAwaiter().GetResult();
                settingsStore.Dispose();
            };
        }

        base.OnFrameworkInitializationCompleted();
    }
}

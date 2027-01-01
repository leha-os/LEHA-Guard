using System.Windows;
using LEHA.Guard.App.Services;
using LEHA.Guard.App.Views;
using LEHA.Guard.Core;
using LEHA.Guard.Core.Models;
using LEHA.Guard.Core.Services;
using LEHA.Guard.Core.Storage;

namespace LEHA.Guard.App;

public partial class App : System.Windows.Application
{
    private Mutex? _singleInstanceMutex;
    private AppPaths? _paths;
    private StructuredLogger? _logger;
    private SettingsRepository? _settingsRepo;
    private EvidenceRepository? _evidenceRepo;
    private PowerManagerService? _power;
    private CameraCaptureService? _camera;
    private AlertService? _alerts;
    private UpdateService? _updater;
    private ProtectionCoordinator? _coordinator;
    private TrayIconService? _tray;
    private MainWindow? _mainWindow;

    public void ApplyTheme(AppColorTheme theme)
    {
        string source = theme == AppColorTheme.Light ? "Themes/LuxuryLight.xaml" : "Themes/LuxuryDark.xaml";
        Resources.MergedDictionaries.Clear();
        Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri(source, UriKind.Relative) });
    }

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        _singleInstanceMutex = new Mutex(true, @"Local\LEHA_Guard_SingleInstance_Mutex", out bool isNewInstance);
        if (!isNewInstance)
        {
            System.Windows.MessageBox.Show(
                "LEHA Guard is already running in the system tray.",
                AppVersion.ProductName,
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            Shutdown();
            return;
        }

        _paths = new AppPaths();
        _logger = new StructuredLogger(_paths.LogsDirectory);
        var db = new DatabaseContext(_paths.DatabasePath);
        _settingsRepo = new SettingsRepository(db);
        _evidenceRepo = new EvidenceRepository(db);
        _power = new PowerManagerService(_logger);
        _camera = new CameraCaptureService(_paths, _logger);
        _alerts = new AlertService(_logger);
        _updater = new UpdateService(_logger);

        _coordinator = new ProtectionCoordinator(
            _paths, _settingsRepo, _evidenceRepo, _power, _camera, _alerts, _logger);

        ApplyTheme(_coordinator.Settings.AppTheme);
        Loc.SetLanguage(_coordinator.Settings.Language);

        DispatcherUnhandledException += (_, args) =>
        {
            _logger.Error("App", "Unhandled UI exception.", args.Exception);
            args.Handled = true;
        };

        // First-run privacy notice and consent confirmation
        if (!_coordinator.Settings.PrivacyConsentAccepted)
        {
            var consent = new PrivacyConsentDialog();
            bool? accepted = consent.ShowDialog();
            if (accepted != true)
            {
                Shutdown();
                return;
            }
            _coordinator.Settings.PrivacyConsentAccepted = true;
            _coordinator.Settings.Language = Loc.Current;
            _coordinator.SaveSettings(_coordinator.Settings);
        }

        _tray = new TrayIconService();
        _mainWindow = new MainWindow(
            _paths, _coordinator, _settingsRepo, _evidenceRepo, _camera, _alerts, _updater, _tray, _logger);

        bool startMinimized = e.Args.Any(a => string.Equals(a, "--minimized", StringComparison.OrdinalIgnoreCase));
        if (!startMinimized)
        {
            _mainWindow.Show();
        }
        else
        {
            // Ensure HWND exists for hotkeys and device notifications
            _mainWindow.Show();
            _mainWindow.Hide();
        }

        // Crash-safe state recovery: restore protection if exited unexpectedly while protected
        if (_coordinator.Settings.WasProtectedBeforeExit && _coordinator.Settings.HasPinConfigured)
        {
            _logger.Warn("App", "Restoring protection state after unexpected shutdown.");
            _mainWindow.TriggerProtectionFromRecovery(_coordinator.Settings.LastActiveMode);
        }

        // Non-blocking startup update check after 5 seconds (at most once every 24h)
        _ = RunStartupUpdateCheckAsync();
    }

    private async Task RunStartupUpdateCheckAsync()
    {
        if (_coordinator is null || _updater is null || _mainWindow is null) return;
        try
        {
            await Task.Delay(5000);
            var s = _coordinator.Settings;
            if (!s.AutoCheckUpdates) return;
            if (s.LastUpdateCheckUtc.HasValue && (DateTimeOffset.UtcNow - s.LastUpdateCheckUtc.Value) < TimeSpan.FromHours(24))
            {
                return;
            }

            var result = await _updater.CheckForUpdatesAsync(s);
            s.LastUpdateCheckUtc = DateTimeOffset.UtcNow;
            _coordinator.SaveSettings(s);

            if (result.UpdateAvailable && result.Manifest is not null)
            {
                if (!result.Manifest.ForceUpdate &&
                    string.Equals(s.SkippedUpdateVersion, result.Manifest.VersionName, StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }

                await Dispatcher.InvokeAsync(() =>
                {
                    var dialog = new UpdateDialog(result.Manifest, _updater, _coordinator);
                    dialog.Owner = _mainWindow.IsVisible ? _mainWindow : null;
                    dialog.ShowDialog();
                });
            }
        }
        catch (Exception ex)
        {
            _logger?.Warn("StartupUpdate", $"Silent update check skipped: {ex.Message}");
        }
    }

    public void ExitApplication()
    {
        _tray?.Dispose();
        _coordinator?.Dispose();
        _singleInstanceMutex?.ReleaseMutex();
        _singleInstanceMutex?.Dispose();
        Shutdown();
    }
}

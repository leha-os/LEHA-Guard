using System.ComponentModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using LEHA.Guard.App.Native;
using LEHA.Guard.App.Services;
using LEHA.Guard.Core;
using LEHA.Guard.Core.Models;
using LEHA.Guard.Core.Security;
using LEHA.Guard.Core.Services;
using LEHA.Guard.Core.Storage;

namespace LEHA.Guard.App.Views;

public partial class MainWindow : Window
{
    private readonly AppPaths _paths;
    private readonly ProtectionCoordinator _coordinator;
    private readonly SettingsRepository _settingsRepo;
    private readonly EvidenceRepository _evidenceRepo;
    private readonly CameraCaptureService _camera;
    private readonly AlertService _alerts;
    private readonly UpdateService _updater;
    private readonly TrayIconService _tray;
    private readonly StructuredLogger _logger;
    private readonly DispatcherTimer _uiTimer;

    private HwndSource? _hwndSource;
    private IntPtr _lidNotificationHandle = IntPtr.Zero;
    private OperatingMode _selectedMode;
    private uint _recordedModifiers;
    private uint _recordedVk;
    private string _recordedHotkeyDisplay = "Ctrl + Shift + L";
    private bool _dimmedInCurrentAwakeIdle;

    public MainWindow(
        AppPaths paths,
        ProtectionCoordinator coordinator,
        SettingsRepository settingsRepo,
        EvidenceRepository evidenceRepo,
        CameraCaptureService camera,
        AlertService alerts,
        UpdateService updater,
        TrayIconService tray,
        StructuredLogger logger)
    {
        InitializeComponent();
        _paths = paths;
        _coordinator = coordinator;
        _settingsRepo = settingsRepo;
        _evidenceRepo = evidenceRepo;
        _camera = camera;
        _alerts = alerts;
        _updater = updater;
        _tray = tray;
        _logger = logger;

        _selectedMode = _coordinator.Settings.DefaultMode;

        _coordinator.StateChanged += OnCoordinatorStateChanged;
        _coordinator.EvidenceUpdated += () => Dispatcher.InvokeAsync(RefreshDashboardAndHistory);
        _coordinator.SessionUnlockedWithIntrusions += OnSessionUnlockedWithIntrusions;

        _tray.ShowMainWindowRequested += () => Dispatcher.Invoke(RestoreFromTray);
        _tray.EnableProtectionRequested += () => Dispatcher.Invoke(() => ActivateMode(OperatingMode.DesktopGuard));
        _tray.AwakeModeRequested += () => Dispatcher.Invoke(() => ActivateMode(OperatingMode.AwakeOnly));
        _tray.DisplayOffRequested += () => Dispatcher.Invoke(() => ActivateMode(OperatingMode.OverlayLock));
        _tray.OpenHistoryRequested += () => Dispatcher.Invoke(() => { RestoreFromTray(); SwitchTab("History"); });
        _tray.OpenSettingsRequested += () => Dispatcher.Invoke(() => { RestoreFromTray(); SwitchTab("Settings"); });
        _tray.ExitRequested += () => Dispatcher.Invoke(() => ((App)System.Windows.Application.Current).ExitApplication());

        MotionSensitivitySlider.ValueChanged += (_, e) => MotionSensitivityLabel.Text = ((int)e.NewValue).ToString();

        SourceInitialized += OnSourceInitialized;

        _uiTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _uiTimer.Tick += OnUiTick;
        _uiTimer.Start();

        PopulateSettingsForm(_coordinator.Settings);
        ApplyLocalization();
        UpdateModeCards();
        RefreshDashboardAndHistory();
        ScanCamerasAsync();
    }

    public void TriggerProtectionFromRecovery(OperatingMode mode)
    {
        Dispatcher.InvokeAsync(() => ActivateMode(mode), DispatcherPriority.ApplicationIdle);
    }

    private void OnSourceInitialized(object? sender, EventArgs e)
    {
        IntPtr hwnd = new WindowInteropHelper(this).Handle;
        _hwndSource = HwndSource.FromHwnd(hwnd);
        _hwndSource?.AddHook(WndProc);

        RegisterConfiguredHotkey();
        Guid lidGuid = DeviceMonitorInterop.GUID_LIDSWITCH_STATE_CHANGE;
        _lidNotificationHandle = DeviceMonitorInterop.RegisterPowerSettingNotification(hwnd, ref lidGuid, 0);
    }

    private void RegisterConfiguredHotkey()
    {
        IntPtr hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd == IntPtr.Zero) return;
        HotkeyInterop.UnregisterHotKey(hwnd, HotkeyInterop.GUARD_HOTKEY_ID);
        HotkeyInterop.RegisterHotKey(hwnd, HotkeyInterop.GUARD_HOTKEY_ID,
            _coordinator.Settings.HotkeyModifiers, _coordinator.Settings.HotkeyVirtualKey);
        HotkeyHintText.Text = $"Hotkey: {_coordinator.Settings.HotkeyDisplay}";
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == HotkeyInterop.WM_HOTKEY && wParam.ToInt32() == HotkeyInterop.GUARD_HOTKEY_ID)
        {
            ActivateMode(_selectedMode);
            handled = true;
        }
        else if (msg == DeviceMonitorInterop.WM_DEVICECHANGE)
        {
            int code = wParam.ToInt32();
            if (code == DeviceMonitorInterop.DBT_DEVICEARRIVAL)
                _coordinator.NotifyUsbDeviceChanged("USB device connected.");
            else if (code == DeviceMonitorInterop.DBT_DEVICEREMOVECOMPLETE)
                _coordinator.NotifyUsbDeviceChanged("USB device disconnected.");
        }
        else if (msg == DeviceMonitorInterop.WM_POWERBROADCAST)
        {
            int code = wParam.ToInt32();
            if (code == DeviceMonitorInterop.PBT_APMPOWERSTATUSCHANGE)
                _coordinator.NotifyPowerOrLidEvent("AC power status changed.");
            else if (code == DeviceMonitorInterop.PBT_POWERSETTINGCHANGE)
                _coordinator.NotifyPowerOrLidEvent("Laptop lid or power state changed.");
        }
        return IntPtr.Zero;
    }

    private void OnUiTick(object? sender, EventArgs e)
    {
        if (_coordinator.SessionStartedUtc.HasValue)
        {
            TimeSpan elapsed = DateTimeOffset.UtcNow - _coordinator.SessionStartedUtc.Value;
            SessionDurationText.Text = $"Session: {elapsed:hh\\:mm\\:ss}";
        }
        else
        {
            SessionDurationText.Text = "Session: 00:00:00";
        }

        // Idle auto-activation into Guard Mode
        var s = _coordinator.Settings;
        if (_coordinator.CurrentState == ProtectionState.Idle && s.EnableIdleAutoActivation && s.HasPinConfigured)
        {
            if (PowerInterop.GetSystemIdleTime() >= TimeSpan.FromMinutes(Math.Max(1, s.IdleAutoActivationMinutes)))
            {
                ActivateMode(OperatingMode.DesktopGuard);
            }
        }
        else if (_coordinator.CurrentState == ProtectionState.AwakeOnly && s.DimDisplayInAwakeMode)
        {
            TimeSpan idle = PowerInterop.GetSystemIdleTime();
            if (idle >= TimeSpan.FromMinutes(Math.Max(1, s.AwakeDimIdleMinutes)) && !_dimmedInCurrentAwakeIdle)
            {
                _dimmedInCurrentAwakeIdle = true;
                IntPtr hwnd = new WindowInteropHelper(this).Handle;
                PowerInterop.SendMessage(hwnd, PowerInterop.WM_SYSCOMMAND, (IntPtr)PowerInterop.SC_MONITORPOWER, (IntPtr)PowerInterop.MONITOR_LOWPOWER);
            }
            else if (idle < TimeSpan.FromSeconds(5))
            {
                _dimmedInCurrentAwakeIdle = false;
            }
        }
    }

    private void ActivateMode(OperatingMode mode)
    {
        if (_coordinator.CurrentState != ProtectionState.Idle)
        {
            _coordinator.StopProtection();
            return;
        }

        if (mode == OperatingMode.OverlayLock && !_coordinator.Settings.HasPinConfigured)
        {
            System.Windows.MessageBox.Show(
                "Please set a Protection PIN in Settings before enabling Guard Mode or Dark Mode.",
                AppVersion.ProductName,
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            RestoreFromTray();
            SwitchTab("Settings");
            return;
        }

        try
        {
            IntPtr hwnd = new WindowInteropHelper(this).Handle;
            _coordinator.EnableMode(mode, hwnd);
        }
        catch (Exception ex)
        {
            _logger.Error("MainWindow", "Failed to activate protection mode.", ex);
            System.Windows.MessageBox.Show(ex.Message, AppVersion.ProductName, MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void OnCoordinatorStateChanged(ProtectionState state)
    {
        Dispatcher.Invoke(() =>
        {
            _tray.UpdateState(state);
            switch (state)
            {
                case ProtectionState.Protected:
                    HeroStateBadge.Text = Loc.T("StateProtected");
                    HeroHeadline.Text = Loc.T("HeadlineProtected");
                    PrimaryActionButton.Content = Loc.T("BtnStopAwake");
                    PrimaryActionButton.IsEnabled = true;
                    break;
                case ProtectionState.GracePeriod:
                    HeroStateBadge.Text = "ARMING";
                    HeroHeadline.Text = "Grace Period Active";
                    PrimaryActionButton.IsEnabled = false;
                    break;
                case ProtectionState.AwakeOnly:
                    HeroStateBadge.Text = Loc.T("StateAwake");
                    HeroHeadline.Text = Loc.T("HeadlineAwake");
                    PrimaryActionButton.Content = Loc.T("BtnStopAwake");
                    PrimaryActionButton.IsEnabled = true;
                    break;
                case ProtectionState.DisplayOff:
                    HeroStateBadge.Text = "DISPLAY OFF";
                    HeroHeadline.Text = "Dark Mode Active";
                    PrimaryActionButton.IsEnabled = false;
                    break;
                default:
                    HeroStateBadge.Text = Loc.T("HeroStandby");
                    HeroHeadline.Text = Loc.T("HeroReady");
                    PrimaryActionButton.Content = Loc.T("BtnEnable");
                    PrimaryActionButton.IsEnabled = true;
                    RefreshDashboardAndHistory();
                    break;
            }
        });
    }

    private void OnSessionUnlockedWithIntrusions(ProtectionSession session, List<IntrusionEvent> events)
    {
        Dispatcher.Invoke(() =>
        {
            RestoreFromTray();
            var summary = new IntrusionSummaryDialog(session, events) { Owner = this };
            summary.ShowDialog();
        });
    }

    private void RefreshDashboardAndHistory()
    {
        var stats = _evidenceRepo.GetTodayStats();
        StatProtectedTime.Text = $"{(int)stats.ProtectedTimeToday.TotalHours:D2}:{stats.ProtectedTimeToday.Minutes:D2}:{stats.ProtectedTimeToday.Seconds:D2}";
        StatIntrusions.Text = stats.IntrusionsToday.ToString();
        StatCaptures.Text = stats.CapturesToday.ToString();

        var recent = _evidenceRepo.GetEvents(limit: 8);
        RecentEvidenceList.ItemsSource = recent;
        RecentEmptyText.Visibility = recent.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

        string filter = (HistoryFilterCombo.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "All";
        HistoryListView.ItemsSource = _evidenceRepo.GetEvents(triggerFilter: filter, limit: 250);

        var s = _coordinator.Settings;
        var activeAlerts = new List<string>();
        if (s.EnableTelegramAlerts) activeAlerts.Add("Telegram");
        if (s.EnableWebhookAlerts) activeAlerts.Add("Webhook");
        AlertStatusText.Text = activeAlerts.Count > 0 ? $"Alerts: {string.Join(" • ", activeAlerts)}" : "Alerts: Local Only";
    }

    private async void ScanCamerasAsync()
    {
        CameraStatusText.Text = "Camera: Scanning...";
        var cams = await Task.Run(() => _camera.DetectAvailableCameras());
        CameraCombo.Items.Clear();
        if (cams.Count == 0)
        {
            CameraCombo.Items.Add("No camera detected (Desktop fallback)");
            CameraCombo.SelectedIndex = 0;
            CameraStatusText.Text = "Camera: Fallback Mode";
        }
        else
        {
            foreach (string c in cams) CameraCombo.Items.Add(c);
            CameraCombo.SelectedIndex = Math.Clamp(_coordinator.Settings.CameraIndex, 0, cams.Count - 1);
            CameraStatusText.Text = $"Camera: {cams[CameraCombo.SelectedIndex]} Ready";
        }
    }

    private void PopulateSettingsForm(AppSettings s)
    {
        StorageModeBadge.Text = _paths.IsPortableMode
            ? $"Storage Mode: Portable ({_paths.BaseDataDirectory})"
            : $"Storage Mode: Standard AppData ({_paths.BaseDataDirectory})";

        PinStatusText.Text = s.HasPinConfigured ? "PIN status: Configured (PBKDF2-SHA256 hashed)" : "PIN status: Not configured";
        ChkWindowsHello.IsChecked = s.EnableWindowsHello;
        _recordedModifiers = s.HotkeyModifiers;
        _recordedVk = s.HotkeyVirtualKey;
        _recordedHotkeyDisplay = s.HotkeyDisplay;
        HotkeyRecorderBox.Text = s.HotkeyDisplay;

        TxtGraceSeconds.Text = s.GracePeriodSeconds.ToString();
        ChkIdleAutoActivate.IsChecked = s.EnableIdleAutoActivation;
        TxtIdleMinutes.Text = s.IdleAutoActivationMinutes.ToString();

        OverlayThemeCombo.SelectedIndex = (int)s.OverlayTheme;
        ChkCoverAllMonitors.IsChecked = s.CoverAllMonitors;
        TxtCustomImage.Text = s.CustomOverlayImagePath;
        ChkDimAwake.IsChecked = s.DimDisplayInAwakeMode;
        TxtDimMinutes.Text = s.AwakeDimIdleMinutes.ToString();

        ResolutionCombo.SelectedIndex = (s.CameraWidth, s.CameraHeight) switch
        {
            (1920, 1080) => 1,
            (640, 480) => 2,
            _ => 0
        };
        ChkMicAudio.IsChecked = s.EnableMicrophoneAudio;
        CaptureModeCombo.SelectedIndex = (int)s.CaptureMode;
        TxtDisplayOffSeconds.Text = s.DisplayOffAfterSeconds.ToString();
        TxtBurstCount.Text = s.BurstPhotoCount.ToString();
        TxtVideoSeconds.Text = s.VideoDurationSeconds.ToString();
        TxtMaxVideoSeconds.Text = s.MaxVideoDurationSeconds.ToString();
        MotionSensitivitySlider.Value = s.MotionSensitivity;
        MotionSensitivityLabel.Text = s.MotionSensitivity.ToString();

        ChkTrigMouse.IsChecked = s.TriggerOnMouse;
        ChkTrigKeyboard.IsChecked = s.TriggerOnKeyboard;
        ChkTrigWrongPin.IsChecked = s.TriggerOnWrongPin;
        ChkTrigMotion.IsChecked = s.TriggerOnMotion;
        ChkTrigUsb.IsChecked = s.TriggerOnUsbChange;
        ChkTrigPower.IsChecked = s.TriggerOnPowerOrLid;

        TxtEvidenceDir.Text = string.IsNullOrWhiteSpace(s.EvidenceDirectory) ? _paths.DefaultEvidenceDirectory : s.EvidenceDirectory;
        TxtRetentionDays.Text = s.RetentionDays.ToString();
        TxtMaxStorageMb.Text = s.MaxStorageMb.ToString();

        ChkTelegram.IsChecked = s.EnableTelegramAlerts;
        TxtTelegramToken.Text = s.TelegramBotToken;
        TxtTelegramChatId.Text = s.TelegramChatId;
        ChkWebhook.IsChecked = s.EnableWebhookAlerts;
        TxtWebhookUrl.Text = s.WebhookUrl;
        TxtWebhookToken.Text = s.WebhookBearerToken;

        ChkStartWithWindows.IsChecked = s.StartWithWindows;
        ChkMinimizeToTray.IsChecked = s.MinimizeToTrayOnClose;
        ChkAutoCheckUpdates.IsChecked = s.AutoCheckUpdates;
        TxtGitHubRepo.Text = s.GitHubRepo;
        TxtFallbackUpdateUrl.Text = s.FallbackUpdateJsonUrl;

        string lastChecked = s.LastUpdateCheckUtc.HasValue
            ? s.LastUpdateCheckUtc.Value.ToLocalTime().ToString("dd/MM/yyyy HH:mm")
            : "Never";
        UpdateMetaText.Text = $"Current: v{AppVersion.VersionName} (Build {AppVersion.VersionCode}) • Last Checked: {lastChecked}";
    }

    private void OnPrimaryActionClick(object sender, RoutedEventArgs e) => ActivateMode(_selectedMode);

    private void OnSelectGuardMode(object sender, MouseButtonEventArgs e) { _selectedMode = OperatingMode.DesktopGuard; UpdateModeCards(); }
    private void OnSelectAwakeMode(object sender, MouseButtonEventArgs e) { _selectedMode = OperatingMode.AwakeOnly; UpdateModeCards(); }
    private void OnSelectDarkMode(object sender, MouseButtonEventArgs e) { _selectedMode = OperatingMode.OverlayLock; UpdateModeCards(); }

    private void UpdateModeCards()
    {
        var gold = (Brush)FindResource("AccentGoldBrush");
        var hairline = (Brush)FindResource("BorderHairlineBrush");
        ModeGuardCard.BorderBrush = _selectedMode == OperatingMode.DesktopGuard ? gold : hairline;
        ModeAwakeCard.BorderBrush = _selectedMode == OperatingMode.AwakeOnly ? gold : hairline;
        ModeDarkCard.BorderBrush = _selectedMode == OperatingMode.OverlayLock ? gold : hairline;
    }

    private void SwitchTab(string tab)
    {
        OverviewPanel.Visibility = tab == "Overview" ? Visibility.Visible : Visibility.Collapsed;
        HistoryPanel.Visibility = tab == "History" ? Visibility.Visible : Visibility.Collapsed;
        SettingsPanel.Visibility = tab == "Settings" ? Visibility.Visible : Visibility.Collapsed;
        if (tab == "History" || tab == "Overview") RefreshDashboardAndHistory();
    }

    private void OnNavOverview(object sender, RoutedEventArgs e) => SwitchTab("Overview");
    private void OnNavHistory(object sender, RoutedEventArgs e) => SwitchTab("History");
    private void OnNavSettings(object sender, RoutedEventArgs e) => SwitchTab("Settings");
    private void OnOpenAbout(object sender, RoutedEventArgs e) => new AboutDialog { Owner = this }.ShowDialog();

    private void OnToggleLanguage(object sender, RoutedEventArgs e)
    {
        var s = _coordinator.Settings;
        s.Language = s.Language == AppLanguage.English ? AppLanguage.Vietnamese : AppLanguage.English;
        _coordinator.SaveSettings(s);
        Loc.SetLanguage(s.Language);
        ApplyLocalization();
    }

    private void ApplyLocalization()
    {
        NavOverviewBtn.Content = Loc.T("NavOverview");
        NavHistoryBtn.Content = Loc.T("NavHistory");
        NavSettingsBtn.Content = Loc.T("NavSettings");
        NavAboutBtn.Content = Loc.T("NavAbout");
        HeroSubline.Text = Loc.T("HeroSubline");
        RecentEmptyText.Text = Loc.T("NoEventsYet");
        OnCoordinatorStateChanged(_coordinator.CurrentState);
    }

    private void OnToggleTheme(object sender, RoutedEventArgs e)
    {
        var s = _coordinator.Settings;
        s.AppTheme = s.AppTheme == AppColorTheme.Dark ? AppColorTheme.Light : AppColorTheme.Dark;
        _coordinator.SaveSettings(s);
        ((App)System.Windows.Application.Current).ApplyTheme(s.AppTheme);
        UpdateModeCards();
    }

    private void OnSetPinClick(object sender, RoutedEventArgs e)
    {
        string pin = NewPinBox.Password;
        if (pin.Length < 4 || pin.Length > 12)
        {
            System.Windows.MessageBox.Show("PIN must be between 4 and 12 characters.", AppVersion.ProductName, MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        var (hash, salt) = PinHasher.HashPin(pin);
        _coordinator.Settings.PinHash = hash;
        _coordinator.Settings.PinSalt = salt;
        _coordinator.SaveSettings(_coordinator.Settings);
        NewPinBox.Clear();
        PinStatusText.Text = "PIN status: Configured (PBKDF2-SHA256 hashed)";
        System.Windows.MessageBox.Show("Protection PIN updated securely.", AppVersion.ProductName, MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private void OnHotkeyRecorderKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        e.Handled = true;
        Key key = e.Key == Key.System ? e.SystemKey : e.Key;
        if (key is Key.LeftCtrl or Key.RightCtrl or Key.LeftShift or Key.RightShift or Key.LeftAlt or Key.RightAlt or Key.LWin or Key.RWin)
        {
            return;
        }

        uint mods = 0;
        var parts = new List<string>();
        if (Keyboard.Modifiers.HasFlag(ModifierKeys.Control)) { mods |= 0x0002; parts.Add("Ctrl"); }
        if (Keyboard.Modifiers.HasFlag(ModifierKeys.Alt)) { mods |= 0x0001; parts.Add("Alt"); }
        if (Keyboard.Modifiers.HasFlag(ModifierKeys.Shift)) { mods |= 0x0004; parts.Add("Shift"); }
        if (mods == 0) return;

        int vk = KeyInterop.VirtualKeyFromKey(key);
        parts.Add(key.ToString());
        _recordedModifiers = mods;
        _recordedVk = (uint)vk;
        _recordedHotkeyDisplay = string.Join(" + ", parts);
        HotkeyRecorderBox.Text = _recordedHotkeyDisplay;
    }

    private void OnSaveSettings(object sender, RoutedEventArgs e)
    {
        var s = _coordinator.Settings;
        s.DefaultMode = _selectedMode;
        s.EnableWindowsHello = ChkWindowsHello.IsChecked == true;
        s.HotkeyModifiers = _recordedModifiers;
        s.HotkeyVirtualKey = _recordedVk;
        s.HotkeyDisplay = _recordedHotkeyDisplay;

        if (int.TryParse(TxtGraceSeconds.Text, out int grace)) s.GracePeriodSeconds = Math.Clamp(grace, 0, 60);
        s.EnableIdleAutoActivation = ChkIdleAutoActivate.IsChecked == true;
        if (int.TryParse(TxtIdleMinutes.Text, out int idleMin)) s.IdleAutoActivationMinutes = Math.Clamp(idleMin, 1, 240);

        s.OverlayTheme = (OverlayTheme)Math.Clamp(OverlayThemeCombo.SelectedIndex, 0, 3);
        s.CoverAllMonitors = ChkCoverAllMonitors.IsChecked == true;
        s.CustomOverlayImagePath = TxtCustomImage.Text.Trim();
        s.DimDisplayInAwakeMode = ChkDimAwake.IsChecked == true;
        if (int.TryParse(TxtDimMinutes.Text, out int dimMin)) s.AwakeDimIdleMinutes = Math.Clamp(dimMin, 1, 120);

        s.CameraIndex = Math.Max(0, CameraCombo.SelectedIndex);
        (s.CameraWidth, s.CameraHeight) = ResolutionCombo.SelectedIndex switch
        {
            1 => (1920, 1080),
            2 => (640, 480),
            _ => (1280, 720)
        };
        s.EnableMicrophoneAudio = ChkMicAudio.IsChecked == true;
        s.CaptureMode = (CaptureMode)Math.Clamp(CaptureModeCombo.SelectedIndex, 0, 2);
        if (int.TryParse(TxtDisplayOffSeconds.Text, out int dispOff)) s.DisplayOffAfterSeconds = Math.Clamp(dispOff, 0, 86400);
        if (int.TryParse(TxtBurstCount.Text, out int burst)) s.BurstPhotoCount = Math.Clamp(burst, 1, 10);
        if (int.TryParse(TxtVideoSeconds.Text, out int vid)) s.VideoDurationSeconds = Math.Clamp(vid, 0, 300);
        if (int.TryParse(TxtMaxVideoSeconds.Text, out int maxVid)) s.MaxVideoDurationSeconds = Math.Clamp(maxVid, Math.Max(30, s.VideoDurationSeconds), 600);
        s.MotionSensitivity = (int)MotionSensitivitySlider.Value;

        s.TriggerOnMouse = ChkTrigMouse.IsChecked == true;
        s.TriggerOnKeyboard = ChkTrigKeyboard.IsChecked == true;
        s.TriggerOnWrongPin = ChkTrigWrongPin.IsChecked == true;
        s.TriggerOnMotion = ChkTrigMotion.IsChecked == true;
        s.TriggerOnUsbChange = ChkTrigUsb.IsChecked == true;
        s.TriggerOnPowerOrLid = ChkTrigPower.IsChecked == true;

        s.EvidenceDirectory = TxtEvidenceDir.Text.Trim();
        if (int.TryParse(TxtRetentionDays.Text, out int ret)) s.RetentionDays = Math.Clamp(ret, 0, 3650);
        if (int.TryParse(TxtMaxStorageMb.Text, out int cap)) s.MaxStorageMb = Math.Clamp(cap, 0, 102400);

        s.EnableTelegramAlerts = ChkTelegram.IsChecked == true;
        s.TelegramBotToken = TxtTelegramToken.Text.Trim();
        s.TelegramChatId = TxtTelegramChatId.Text.Trim();
        s.EnableWebhookAlerts = ChkWebhook.IsChecked == true;
        s.WebhookUrl = TxtWebhookUrl.Text.Trim();
        s.WebhookBearerToken = TxtWebhookToken.Text.Trim();

        s.StartWithWindows = ChkStartWithWindows.IsChecked == true;
        s.MinimizeToTrayOnClose = ChkMinimizeToTray.IsChecked == true;
        s.AutoCheckUpdates = ChkAutoCheckUpdates.IsChecked == true;
        s.GitHubRepo = TxtGitHubRepo.Text.Trim();
        s.FallbackUpdateJsonUrl = TxtFallbackUpdateUrl.Text.Trim();

        _coordinator.SaveSettings(s);
        RegisterConfiguredHotkey();
        RefreshDashboardAndHistory();
        System.Windows.MessageBox.Show("Settings saved.", AppVersion.ProductName, MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private void OnBrowseCustomImage(object sender, RoutedEventArgs e)
    {
        var dlg = new Microsoft.Win32.OpenFileDialog { Filter = "Images|*.jpg;*.jpeg;*.png;*.bmp" };
        if (dlg.ShowDialog() == true) TxtCustomImage.Text = dlg.FileName;
    }

    private void OnBrowseEvidenceDir(object sender, RoutedEventArgs e)
    {
        using var dlg = new System.Windows.Forms.FolderBrowserDialog();
        if (dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK) TxtEvidenceDir.Text = dlg.SelectedPath;
    }

    private void OnScanCameras(object sender, RoutedEventArgs e) => ScanCamerasAsync();

    private async void OnSendTestAlert(object sender, RoutedEventArgs e)
    {
        AlertTestResultText.Text = "Dispatching test alert...";
        var temp = new AppSettings
        {
            EnableTelegramAlerts = ChkTelegram.IsChecked == true,
            TelegramBotToken = TxtTelegramToken.Text.Trim(),
            TelegramChatId = TxtTelegramChatId.Text.Trim(),
            EnableWebhookAlerts = ChkWebhook.IsChecked == true,
            WebhookUrl = TxtWebhookUrl.Text.Trim(),
            WebhookBearerToken = TxtWebhookToken.Text.Trim()
        };
        var (_, message) = await _alerts.SendTestAlertAsync(temp);
        AlertTestResultText.Text = message;
    }

    private async void OnManualUpdateCheck(object sender, RoutedEventArgs e)
    {
        UpdateMetaText.Text = "Checking for updates...";
        var result = await _updater.CheckForUpdatesAsync(_coordinator.Settings);
        _coordinator.Settings.LastUpdateCheckUtc = DateTimeOffset.UtcNow;
        _coordinator.SaveSettings(_coordinator.Settings);

        if (result.ErrorMessage is not null)
        {
            UpdateMetaText.Text = $"Update check failed: {result.ErrorMessage}";
            return;
        }

        if (result.UpdateAvailable && result.Manifest is not null)
        {
            var dlg = new UpdateDialog(result.Manifest, _updater, _coordinator) { Owner = this };
            dlg.ShowDialog();
        }
        else
        {
            UpdateMetaText.Text = $"LEHA Guard v{AppVersion.VersionName} is up to date.";
        }
    }

    private void OnExportSettings(object sender, RoutedEventArgs e)
    {
        var dlg = new Microsoft.Win32.SaveFileDialog { Filter = "JSON|*.json", FileName = "leha-guard-settings.json" };
        if (dlg.ShowDialog() == true)
        {
            _settingsRepo.ExportToFile(_coordinator.Settings, dlg.FileName);
            System.Windows.MessageBox.Show("Settings exported.", AppVersion.ProductName, MessageBoxButton.OK, MessageBoxImage.Information);
        }
    }

    private void OnImportSettings(object sender, RoutedEventArgs e)
    {
        var dlg = new Microsoft.Win32.OpenFileDialog { Filter = "JSON|*.json" };
        if (dlg.ShowDialog() == true)
        {
            try
            {
                var imported = _settingsRepo.ImportFromFile(dlg.FileName);
                _coordinator.SaveSettings(imported);
                PopulateSettingsForm(imported);
                System.Windows.MessageBox.Show("Settings imported.", AppVersion.ProductName, MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                System.Windows.MessageBox.Show(ex.Message, AppVersion.ProductName, MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }

    private void OnHistoryFilterChanged(object sender, SelectionChangedEventArgs e)
    {
        if (IsLoaded) RefreshDashboardAndHistory();
    }

    private void OnRecentEvidenceDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (RecentEvidenceList.SelectedItem is IntrusionEvent ev)
        {
            new EvidenceViewerDialog(ev) { Owner = this }.ShowDialog();
        }
    }

    private void OnInspectHistoryItem(object sender, RoutedEventArgs e)
    {
        if (HistoryListView.SelectedItem is IntrusionEvent ev)
        {
            new EvidenceViewerDialog(ev) { Owner = this }.ShowDialog();
        }
    }

    private void OnOpenEvidenceFolder(object sender, RoutedEventArgs e)
    {
        string dir = _paths.ResolveEvidenceDirectory(_coordinator.Settings.EvidenceDirectory);
        Process.Start(new ProcessStartInfo("explorer.exe", dir) { UseShellExecute = true });
    }

    private void OnExportHistoryCsv(object sender, RoutedEventArgs e)
    {
        var dlg = new Microsoft.Win32.SaveFileDialog { Filter = "CSV|*.csv", FileName = $"leha-guard-events-{DateTime.Now:yyyyMMdd}.csv" };
        if (dlg.ShowDialog() == true)
        {
            var events = _evidenceRepo.GetEvents(limit: 1000);
            _evidenceRepo.ExportEventsToCsv(dlg.FileName, events);
            System.Windows.MessageBox.Show("Evidence log exported to CSV.", AppVersion.ProductName, MessageBoxButton.OK, MessageBoxImage.Information);
        }
    }

    private void OnDeleteHistoryItem(object sender, RoutedEventArgs e)
    {
        if (HistoryListView.SelectedItem is IntrusionEvent ev)
        {
            var confirm = System.Windows.MessageBox.Show(
                "Delete this intrusion event and its local media files?",
                AppVersion.ProductName,
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);
            if (confirm == MessageBoxResult.Yes)
            {
                _evidenceRepo.DeleteEvent(ev.Id, deleteMediaFiles: true);
                RefreshDashboardAndHistory();
            }
        }
    }

    private void RestoreFromTray()
    {
        Show();
        WindowState = WindowState.Normal;
        Activate();
    }

    private void OnMainWindowClosing(object? sender, CancelEventArgs e)
    {
        if (_coordinator.Settings.MinimizeToTrayOnClose)
        {
            e.Cancel = true;
            Hide();
            _tray.ShowBalloon("LEHA Guard", "Running in the system tray. Right-click the icon for quick actions.");
            return;
        }

        if (_lidNotificationHandle != IntPtr.Zero)
        {
            DeviceMonitorInterop.UnregisterPowerSettingNotification(_lidNotificationHandle);
        }
        ((App)System.Windows.Application.Current).ExitApplication();
    }
}

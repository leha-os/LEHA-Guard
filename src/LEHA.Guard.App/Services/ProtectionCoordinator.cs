using LEHA.Guard.App.Native;
using LEHA.Guard.App.Views;
using LEHA.Guard.Core.Models;
using LEHA.Guard.Core.Security;
using LEHA.Guard.Core.Services;
using LEHA.Guard.Core.Storage;

namespace LEHA.Guard.App.Services;

public sealed class ProtectionCoordinator : IDisposable
{
    private readonly AppPaths _paths;
    private readonly SettingsRepository _settingsRepo;
    private readonly EvidenceRepository _evidenceRepo;
    private readonly PowerManagerService _power;
    private readonly CameraCaptureService _camera;
    private readonly AlertService _alerts;
    private readonly StructuredLogger _logger;
    private readonly InputHookInterop _inputHooks = new();

    private readonly List<OverlayWindow> _overlays = new();
    private CancellationTokenSource? _sessionCts;
    private ProtectionSession? _activeSession;
    private DateTimeOffset _lastIntrusionTriggerUtc = DateTimeOffset.MinValue;
    private bool _isArmed;
    private bool _awaitingDarkModeWake;

    public AppSettings Settings { get; private set; }
    public ProtectionState CurrentState { get; private set; } = ProtectionState.Idle;
    public DateTimeOffset? SessionStartedUtc => _activeSession?.StartedUtc;

    public event Action<ProtectionState>? StateChanged;
    public event Action<ProtectionSession, List<IntrusionEvent>>? SessionUnlockedWithIntrusions;
    public event Action? EvidenceUpdated;

    public ProtectionCoordinator(
        AppPaths paths,
        SettingsRepository settingsRepo,
        EvidenceRepository evidenceRepo,
        PowerManagerService power,
        CameraCaptureService camera,
        AlertService alerts,
        StructuredLogger logger)
    {
        _paths = paths;
        _settingsRepo = settingsRepo;
        _evidenceRepo = evidenceRepo;
        _power = power;
        _camera = camera;
        _alerts = alerts;
        _logger = logger;
        Settings = _settingsRepo.Load();

        _inputHooks.KeyboardActivityDetected += OnKeyboardHookActivity;
        _inputHooks.MouseActivityDetected += OnMouseHookActivity;
    }

    public void SaveSettings(AppSettings updated)
    {
        Settings = updated;
        _settingsRepo.Save(updated);
        StartupInterop.SetStartWithWindows(updated.StartWithWindows);
    }

    public void EnableMode(OperatingMode mode, IntPtr hostHwnd)
    {
        if (CurrentState != ProtectionState.Idle && CurrentState != ProtectionState.AwakeOnly)
        {
            return;
        }

        if (mode == OperatingMode.AwakeOnly)
        {
            StartAwakeMode();
            return;
        }

        if (mode == OperatingMode.OverlayLock && !Settings.HasPinConfigured)
        {
            throw new InvalidOperationException("Set a protection PIN in Settings before enabling Overlay Lock.");
        }

        _sessionCts?.Cancel();
        _sessionCts = new CancellationTokenSource();

        _activeSession = new ProtectionSession
        {
            Mode = mode,
            StartedUtc = DateTimeOffset.UtcNow
        };
        _evidenceRepo.StartSession(_activeSession);

        Settings.WasProtectedBeforeExit = (mode == OperatingMode.OverlayLock);
        Settings.LastActiveMode = mode;
        _settingsRepo.Save(Settings);

        bool willTurnDisplayOff = Settings.DisplayOffAfterSeconds > 0;
        _power.AcquireKeepAwake(keepDisplayOn: !willTurnDisplayOff);

        if (mode == OperatingMode.OverlayLock)
        {
            ShowOverlays();
            _inputHooks.BlockEscapeShortcuts = true;
        }
        else
        {
            // DesktopGuard: keep normal Windows desktop completely usable
            _inputHooks.BlockEscapeShortcuts = false;
        }

        _inputHooks.MouseThresholdPixels = Math.Clamp(Settings.MouseThresholdPixels, 4, 200);
        _inputHooks.Install();

        _awaitingDarkModeWake = false;
        SetState(ProtectionState.GracePeriod);
        _ = BeginGraceAndArmAsync(turnOffDisplay: willTurnDisplayOff, hostHwnd, _sessionCts.Token);
    }

    public void StopProtection()
    {
        if (CurrentState == ProtectionState.AwakeOnly)
        {
            StopAwakeMode();
            return;
        }
        if (CurrentState == ProtectionState.Idle) return;
        CompleteUnlock("Owner Stop");
    }

    public void StopAwakeMode()
    {
        if (CurrentState != ProtectionState.AwakeOnly) return;
        _power.ReleaseKeepAwake();
        if (_activeSession is not null)
        {
            _activeSession.EndedUtc = DateTimeOffset.UtcNow;
            _activeSession.UnlockMethod = "Manual Stop";
            _evidenceRepo.EndSession(_activeSession);
            _activeSession = null;
        }
        SetState(ProtectionState.Idle);
    }

    public bool TryUnlockWithPin(string pin)
    {
        if (_activeSession is null) return false;
        if (PinHasher.VerifyPin(pin, Settings.PinHash, Settings.PinSalt))
        {
            CompleteUnlock("PIN");
            return true;
        }

        _activeSession.WrongPinAttempts++;
        if (Settings.TriggerOnWrongPin)
        {
            TriggerIntrusion("Incorrect PIN", $"Incorrect PIN attempt #{_activeSession.WrongPinAttempts}", forceImmediate: true);
        }
        return false;
    }

    public bool TryUnlockWithWindowsHello(IntPtr ownerHwnd)
    {
        if (!Settings.EnableWindowsHello || _activeSession is null) return false;
        _inputHooks.BlockEscapeShortcuts = false;
        bool ok = WindowsHelloInterop.PromptVerifyUser(ownerHwnd);
        if (ok)
        {
            CompleteUnlock("Windows Hello");
            return true;
        }
        _inputHooks.BlockEscapeShortcuts = true;
        return false;
    }

    public void NotifyUsbDeviceChanged(string changeDescription)
    {
        if (_isArmed && Settings.TriggerOnUsbChange)
        {
            TriggerIntrusion("USB Device Change", changeDescription, forceImmediate: true);
        }
    }

    public void NotifyPowerOrLidEvent(string powerDescription)
    {
        if (_isArmed && Settings.TriggerOnPowerOrLid)
        {
            TriggerIntrusion("Power or Lid Event", powerDescription, forceImmediate: true);
        }
    }

    private void StartAwakeMode()
    {
        _activeSession = new ProtectionSession
        {
            Mode = OperatingMode.AwakeOnly,
            StartedUtc = DateTimeOffset.UtcNow
        };
        _evidenceRepo.StartSession(_activeSession);
        _power.AcquireKeepAwake(keepDisplayOn: true);
        SetState(ProtectionState.AwakeOnly);
    }

    private async Task BeginGraceAndArmAsync(bool turnOffDisplay, IntPtr hostHwnd, CancellationToken ct)
    {
        try
        {
            int grace = Math.Clamp(Settings.GracePeriodSeconds, 0, 60);
            for (int remaining = grace; remaining > 0 && !ct.IsCancellationRequested; remaining--)
            {
                int r = remaining;
                Application.Current.Dispatcher.Invoke(() =>
                {
                    foreach (var ov in _overlays) ov.UpdateGraceStatus($"Arming in {r}s");
                });
                await Task.Delay(1000, ct);
            }

            if (ct.IsCancellationRequested) return;

            _isArmed = true;
            Application.Current.Dispatcher.Invoke(() =>
            {
                foreach (var ov in _overlays) ov.UpdateGraceStatus("Protected • Workloads Active");
            });

            SetState(ProtectionState.Protected);
            if (turnOffDisplay && Settings.DisplayOffAfterSeconds > 0)
            {
                _ = Task.Run(async () =>
                {
                    try
                    {
                        await Task.Delay(TimeSpan.FromSeconds(Settings.DisplayOffAfterSeconds), ct);
                        if (!ct.IsCancellationRequested && _isArmed)
                        {
                            _power.TurnDisplayOff(hostHwnd);
                        }
                    }
                    catch (OperationCanceledException) { }
                }, ct);
            }

            if (Settings.TriggerOnMotion)
            {
                _ = Task.Run(() => _camera.RunMotionWatchLoopAsync(
                    Settings,
                    _ => TriggerIntrusion("Webcam Motion", "Motion detected in monitored camera region.", forceImmediate: false),
                    ct), ct);
            }
        }
        catch (OperationCanceledException)
        {
            // Unlocked during grace period
        }
    }

    private void OnKeyboardHookActivity(int vkCode)
    {
        if (_awaitingDarkModeWake)
        {
            _awaitingDarkModeWake = false;
            _power.AcquireKeepAwake(keepDisplayOn: true);
            SetState(ProtectionState.Protected);
        }

        if (_isArmed && Settings.TriggerOnKeyboard)
        {
            TriggerIntrusion("Keyboard Input", $"Key event detected (VK 0x{vkCode:X2}).", forceImmediate: false);
        }
    }

    private void OnMouseHookActivity(string mouseAction)
    {
        if (_awaitingDarkModeWake)
        {
            _awaitingDarkModeWake = false;
            _power.AcquireKeepAwake(keepDisplayOn: true);
            SetState(ProtectionState.Protected);
        }

        if (_isArmed && Settings.TriggerOnMouse)
        {
            TriggerIntrusion("Mouse Activity", mouseAction, forceImmediate: false);
        }
    }

    private void TriggerIntrusion(string triggerType, string details, bool forceImmediate)
    {
        if (_activeSession is null) return;

        DateTimeOffset now = DateTimeOffset.UtcNow;
        if (_camera.IsRecording)
        {
            _camera.ExtendActiveRecording(Settings.VideoDurationSeconds);
        }

        if (!forceImmediate && (now - _lastIntrusionTriggerUtc) < TimeSpan.FromSeconds(4))
        {
            return;
        }
        _lastIntrusionTriggerUtc = now;

        _activeSession.IntrusionCount++;
        var ev = new IntrusionEvent
        {
            SessionId = _activeSession.SessionId,
            TimestampUtc = now,
            TriggerType = triggerType,
            Details = details,
            DeviceState = DeviceMonitorInterop.GetCurrentDeviceStateSummary(),
            WrongPinCount = _activeSession.WrongPinAttempts
        };
        _evidenceRepo.AddEvent(ev);
        _logger.Warn("ProtectionCoordinator", $"Intrusion detected: {triggerType}", new { details, ev.SessionId });

        CancellationToken ct = _sessionCts?.Token ?? CancellationToken.None;
        _ = Task.Run(async () =>
        {
            var capture = await _camera.CaptureEvidenceAsync(Settings, triggerType, ct);
            ev.PhotoPaths = capture.PhotoPaths;
            ev.VideoPath = capture.VideoPath;
            ev.AudioPath = capture.AudioPath;
            ev.ScreenshotPath = capture.ScreenshotPath;
            ev.AlertSent = await _alerts.SendIntrusionAlertAsync(Settings, ev, CancellationToken.None);
            _evidenceRepo.UpdateEventMedia(ev);

            _evidenceRepo.EnforceRetention(
                Settings.RetentionDays,
                Settings.MaxStorageMb,
                _paths.ResolveEvidenceDirectory(Settings.EvidenceDirectory));

            EvidenceUpdated?.Invoke();
        });
    }

    private void CompleteUnlock(string unlockMethod)
    {
        _isArmed = false;
        _awaitingDarkModeWake = false;
        _sessionCts?.Cancel();
        _inputHooks.Uninstall();
        _power.ReleaseKeepAwake();

        Settings.WasProtectedBeforeExit = false;
        _settingsRepo.Save(Settings);

        CloseOverlays();

        ProtectionSession? completed = _activeSession;
        _activeSession = null;
        if (completed is not null)
        {
            completed.EndedUtc = DateTimeOffset.UtcNow;
            completed.UnlockMethod = unlockMethod;
            _evidenceRepo.EndSession(completed);

            var sessionEvents = _evidenceRepo.GetEvents(sessionId: completed.SessionId, limit: 50);
            SetState(ProtectionState.Idle);
            EvidenceUpdated?.Invoke();

            if (sessionEvents.Count > 0)
            {
                SessionUnlockedWithIntrusions?.Invoke(completed, sessionEvents);
            }
        }
        else
        {
            SetState(ProtectionState.Idle);
        }
    }

    private void ShowOverlays()
    {
        Application.Current.Dispatcher.Invoke(() =>
        {
            CloseOverlaysInternal();
            var screens = System.Windows.Forms.Screen.AllScreens;
            if (!Settings.CoverAllMonitors)
            {
                screens = new[] { System.Windows.Forms.Screen.PrimaryScreen! };
            }

            foreach (var screen in screens)
            {
                bool isPrimary = screen.Primary;
                var ov = new OverlayWindow(this, Settings, isPrimary);
                ov.Left = screen.Bounds.Left;
                ov.Top = screen.Bounds.Top;
                ov.Width = screen.Bounds.Width;
                ov.Height = screen.Bounds.Height;
                ov.Show();
                if (isPrimary)
                {
                    ov.Activate();
                    ov.FocusPinInput();
                }
                _overlays.Add(ov);
            }
        });
    }

    private void CloseOverlays()
    {
        Application.Current.Dispatcher.Invoke(CloseOverlaysInternal);
    }

    private void CloseOverlaysInternal()
    {
        foreach (var ov in _overlays)
        {
            ov.AllowClose = true;
            ov.Close();
        }
        _overlays.Clear();
    }

    private void SetState(ProtectionState state)
    {
        CurrentState = state;
        StateChanged?.Invoke(state);
    }

    public void Dispose()
    {
        _sessionCts?.Cancel();
        _inputHooks.Dispose();
        _power.Dispose();
        _camera.Dispose();
    }
}

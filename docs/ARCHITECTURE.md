# LEHA Guard Architecture

## Stack Selection

LEHA Guard is built on **C# 12, .NET 8, and WPF** with targeted Win32 P/Invoke interop and native-backed OpenCV (`OpenCvSharp4`) and SQLite (`Microsoft.Data.Sqlite`). WPF provides deterministic multi-monitor topmost windowing, low idle memory footprint, and direct HWND access for Win32 hooks without webview overhead. Reliability and workstation continuity outrank UI novelty.

## Modular Layering

- **LEHA.Guard.Core**: Platform-neutral models, PBKDF2-SHA256 `PinHasher`, SQLite `DatabaseContext`, `SettingsRepository`, `EvidenceRepository`, `MotionAnalyzer`, `StructuredLogger`, `AlertService`, and `UpdateService`. Unit-tested independently via xUnit.
- **LEHA.Guard.App**: Windows presentation and system integration layer containing Win32 interop (`PowerInterop`, `InputHookInterop`, `HotkeyInterop`, `DeviceMonitorInterop`, `WindowsHelloInterop`, `StartupInterop`), hardware orchestration (`PowerManagerService`, `CameraCaptureService`, `ProtectionCoordinator`, `TrayIconService`), and luxury Dark & Light WPF views.

## Crash-Safe State Recovery

When Guard Mode or Dark Mode is activated, `WasProtectedBeforeExit` and `LastActiveMode` are persisted to SQLite. If the application terminates unexpectedly and restarts before an authorized unlock, `App.xaml.cs` automatically restores protection.

## Platform Security Limitations (Honest Disclosure)

Windows reserves `Ctrl+Alt+Del` (Secure Attention Sequence) in the kernel so no user-mode application can intercept or suppress it. LEHA Guard uses low-level keyboard hooks (`WH_KEYBOARD_LL`) to suppress `Alt+Tab`, Windows keys, `Alt+F4`, and `Ctrl+Esc` to the maximum extent permitted by Windows while keeping the active desktop session, browsers, and background workloads running beneath the overlay.

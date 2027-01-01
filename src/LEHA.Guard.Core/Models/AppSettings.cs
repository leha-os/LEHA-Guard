using System.Text.Json.Serialization;

namespace LEHA.Guard.Core.Models;

public sealed class AppSettings
{
    public bool PrivacyConsentAccepted { get; set; }
    public string PinHash { get; set; } = string.Empty;
    public string PinSalt { get; set; } = string.Empty;
    public bool EnableWindowsHello { get; set; } = true;

    public OperatingMode DefaultMode { get; set; } = OperatingMode.DesktopGuard;
    public CaptureMode CaptureMode { get; set; } = CaptureMode.PhotoAndVideo;
    public int DisplayOffAfterSeconds { get; set; } = 0; // 0 = keep display on forever
    public AppColorTheme AppTheme { get; set; } = AppColorTheme.Dark;
    public AppLanguage Language { get; set; } = AppLanguage.English;
    public OverlayTheme OverlayTheme { get; set; } = OverlayTheme.ObsidianBlack;
    public string CustomOverlayImagePath { get; set; } = string.Empty;
    public bool CoverAllMonitors { get; set; } = true;
    public bool DimDisplayInAwakeMode { get; set; }
    public int AwakeDimIdleMinutes { get; set; } = 10;

    public int GracePeriodSeconds { get; set; } = 5;
    public bool EnableIdleAutoActivation { get; set; }
    public int IdleAutoActivationMinutes { get; set; } = 15;

    // Default global hotkey: Ctrl + Shift + L
    public uint HotkeyModifiers { get; set; } = 0x0006; // MOD_CONTROL (2) | MOD_SHIFT (4)
    public uint HotkeyVirtualKey { get; set; } = 0x4C; // 'L'
    public string HotkeyDisplay { get; set; } = "Ctrl + Shift + L";

    // Camera and evidence capture
    public int CameraIndex { get; set; } = 0;
    public int CameraWidth { get; set; } = 1280;
    public int CameraHeight { get; set; } = 720;
    public int BurstPhotoCount { get; set; } = 3;
    public int VideoDurationSeconds { get; set; } = 30;
    public int MaxVideoDurationSeconds { get; set; } = 180;
    public bool EnableMicrophoneAudio { get; set; } = false;
    public bool SilentMode { get; set; } = true;

    // Triggers
    public bool TriggerOnMouse { get; set; } = true;
    public int MouseThresholdPixels { get; set; } = 18;
    public bool TriggerOnKeyboard { get; set; } = true;
    public bool TriggerOnWrongPin { get; set; } = true;
    public bool TriggerOnMotion { get; set; } = true;
    public int MotionSensitivity { get; set; } = 60; // 1..100
    public double MotionMaskLeft { get; set; } = 0.0;
    public double MotionMaskTop { get; set; } = 0.0;
    public double MotionMaskRight { get; set; } = 1.0;
    public double MotionMaskBottom { get; set; } = 1.0;
    public bool TriggerOnUsbChange { get; set; } = true;
    public bool TriggerOnPowerOrLid { get; set; } = true;

    // Storage and retention
    public string EvidenceDirectory { get; set; } = string.Empty;
    public int RetentionDays { get; set; } = 30;
    public int MaxStorageMb { get; set; } = 2048;

    // Remote alerts
    public bool EnableTelegramAlerts { get; set; }
    public string TelegramBotToken { get; set; } = string.Empty;
    public string TelegramChatId { get; set; } = string.Empty;
    public bool EnableWebhookAlerts { get; set; }
    public string WebhookUrl { get; set; } = string.Empty;
    public string WebhookBearerToken { get; set; } = string.Empty;

    // System and updates
    public bool StartWithWindows { get; set; }
    public bool MinimizeToTrayOnClose { get; set; } = true;
    public bool AutoCheckUpdates { get; set; } = true;
    public string GitHubRepo { get; set; } = AppVersion.DefaultGitHubRepo;
    public string FallbackUpdateJsonUrl { get; set; } = string.Empty;
    public string SkippedUpdateVersion { get; set; } = string.Empty;
    public DateTimeOffset? LastUpdateCheckUtc { get; set; }

    // Crash recovery state
    public bool WasProtectedBeforeExit { get; set; }
    public OperatingMode LastActiveMode { get; set; } = OperatingMode.DesktopGuard;

    [JsonIgnore]
    public bool HasPinConfigured => !string.IsNullOrWhiteSpace(PinHash) && !string.IsNullOrWhiteSpace(PinSalt);
}

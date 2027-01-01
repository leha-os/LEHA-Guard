namespace LEHA.Guard.Core.Models;

public enum OperatingMode
{
    DesktopGuard = 0, // Normal Windows desktop + keep-awake + optional display-off timer + silent camera capture
    AwakeOnly = 1,    // Keep-awake only, no intrusion capture
    OverlayLock = 2   // Optional full-screen overlay lock
}

public enum CaptureMode
{
    PhotoAndVideo = 0,
    PhotoOnly = 1,
    VideoOnly = 2
}

public enum ProtectionState
{
    Idle = 0,
    GracePeriod = 1,
    Protected = 2,
    AwakeOnly = 3,
    DisplayOff = 4
}

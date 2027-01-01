namespace LEHA.Guard.Core.Models;

public sealed class ProtectionSession
{
    public string SessionId { get; set; } = Guid.NewGuid().ToString("N");
    public OperatingMode Mode { get; set; } = OperatingMode.DesktopGuard;
    public DateTimeOffset StartedUtc { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? EndedUtc { get; set; }
    public int IntrusionCount { get; set; }
    public int WrongPinAttempts { get; set; }
    public string UnlockMethod { get; set; } = string.Empty;
}

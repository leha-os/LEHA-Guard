namespace LEHA.Guard.Core.Models;

public sealed class IntrusionEvent
{
    public long Id { get; set; }
    public string SessionId { get; set; } = string.Empty;
    public DateTimeOffset TimestampUtc { get; set; } = DateTimeOffset.UtcNow;
    public string TriggerType { get; set; } = string.Empty;
    public string Details { get; set; } = string.Empty;
    public string DeviceState { get; set; } = string.Empty;
    public int WrongPinCount { get; set; }
    public List<string> PhotoPaths { get; set; } = new();
    public string? VideoPath { get; set; }
    public string? AudioPath { get; set; }
    public string? ScreenshotPath { get; set; }
    public bool AlertSent { get; set; }

    public string? PrimaryThumbnailPath =>
        PhotoPaths.FirstOrDefault(File.Exists)
        ?? (File.Exists(ScreenshotPath) ? ScreenshotPath : null);
}

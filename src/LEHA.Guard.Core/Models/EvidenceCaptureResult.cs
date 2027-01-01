namespace LEHA.Guard.Core.Models;

public sealed class EvidenceCaptureResult
{
    public List<string> PhotoPaths { get; set; } = new();
    public string? VideoPath { get; set; }
    public string? AudioPath { get; set; }
    public string? ScreenshotPath { get; set; }
    public bool UsedFallbackScreenshot { get; set; }
    public string? ErrorMessage { get; set; }
}

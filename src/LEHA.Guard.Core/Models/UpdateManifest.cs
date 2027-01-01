using System.Text.Json.Serialization;

namespace LEHA.Guard.Core.Models;

public sealed class UpdateManifest
{
    [JsonPropertyName("versionCode")]
    public int VersionCode { get; set; }

    [JsonPropertyName("versionName")]
    public string VersionName { get; set; } = string.Empty;

    [JsonPropertyName("releaseDate")]
    public string ReleaseDate { get; set; } = string.Empty;

    [JsonPropertyName("highlights")]
    public List<string> Highlights { get; set; } = new();

    [JsonPropertyName("exeUrl")]
    public string ExeUrl { get; set; } = string.Empty;

    [JsonPropertyName("sha256")]
    public string Sha256 { get; set; } = string.Empty;

    [JsonPropertyName("forceUpdate")]
    public bool ForceUpdate { get; set; }

    [JsonPropertyName("releasePageUrl")]
    public string ReleasePageUrl { get; set; } = string.Empty;
}

public sealed class UpdateCheckResult
{
    public bool UpdateAvailable { get; set; }
    public UpdateManifest? Manifest { get; set; }
    public string SourceChannel { get; set; } = string.Empty;
    public string? ErrorMessage { get; set; }
}

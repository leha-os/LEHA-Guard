using System.Security.Cryptography;
using System.Text.Json;
using LEHA.Guard.Core.Models;

namespace LEHA.Guard.Core.Services;

public sealed class UpdateService
{
    private readonly HttpClient _httpClient;
    private readonly StructuredLogger _logger;

    public UpdateService(StructuredLogger logger, HttpClient? httpClient = null)
    {
        _logger = logger;
        _httpClient = httpClient ?? new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
        if (!_httpClient.DefaultRequestHeaders.UserAgent.Any())
        {
            _httpClient.DefaultRequestHeaders.UserAgent.ParseAdd($"LEHA-Guard/{AppVersion.VersionName}");
        }
    }

    public async Task<UpdateCheckResult> CheckForUpdatesAsync(AppSettings settings, CancellationToken ct = default)
    {
        if (!string.IsNullOrWhiteSpace(settings.GitHubRepo))
        {
            var ghResult = await CheckGitHubReleaseAsync(settings.GitHubRepo.Trim(), ct);
            if (ghResult.ErrorMessage is null)
            {
                return ghResult;
            }
            _logger.Warn("UpdateService", $"GitHub channel unavailable: {ghResult.ErrorMessage}");
        }

        if (!string.IsNullOrWhiteSpace(settings.FallbackUpdateJsonUrl))
        {
            return await CheckFallbackJsonAsync(settings.FallbackUpdateJsonUrl.Trim(), ct);
        }

        return new UpdateCheckResult
        {
            UpdateAvailable = false,
            ErrorMessage = "Unable to reach update server."
        };
    }

    public static bool IsNewerVersion(string currentVersion, string candidateVersion, int currentCode = AppVersion.VersionCode, int candidateCode = 0)
    {
        if (candidateCode > 0 && candidateCode > currentCode)
        {
            return true;
        }

        string c1 = currentVersion.TrimStart('v', 'V');
        string c2 = candidateVersion.TrimStart('v', 'V');
        if (Version.TryParse(c1, out var v1) && Version.TryParse(c2, out var v2))
        {
            return v2 > v1;
        }
        return false;
    }

    public async Task<string> DownloadAndVerifyInstallerAsync(
        UpdateManifest manifest,
        IProgress<double>? progress = null,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(manifest.ExeUrl))
        {
            throw new InvalidOperationException("Update manifest does not contain a downloadable installer URL.");
        }

        string tempDir = Path.Combine(Path.GetTempPath(), "LEHA-Guard-Updates");
        Directory.CreateDirectory(tempDir);
        string destPath = Path.Combine(tempDir, $"LEHA-Guard-Setup-{manifest.VersionName}.exe");

        using var response = await _httpClient.GetAsync(manifest.ExeUrl, HttpCompletionOption.ResponseHeadersRead, ct);
        response.EnsureSuccessStatusCode();

        long? totalBytes = response.Content.Headers.ContentLength;
        await using (var remoteStream = await response.Content.ReadAsStreamAsync(ct))
        await using (var fileStream = File.Create(destPath))
        {
            byte[] buffer = new byte[81920];
            long totalRead = 0;
            int read;
            while ((read = await remoteStream.ReadAsync(buffer, ct)) > 0)
            {
                await fileStream.WriteAsync(buffer.AsMemory(0, read), ct);
                totalRead += read;
                if (totalBytes.HasValue && totalBytes.Value > 0)
                {
                    progress?.Report((double)totalRead / totalBytes.Value * 100.0);
                }
            }
        }

        if (!string.IsNullOrWhiteSpace(manifest.Sha256))
        {
            string actualHash = ComputeFileSha256(destPath);
            if (!string.Equals(actualHash, manifest.Sha256.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                File.Delete(destPath);
                throw new CryptographicException($"SHA-256 verification failed. Expected {manifest.Sha256}, computed {actualHash}.");
            }
        }

        return destPath;
    }

    public static string ComputeFileSha256(string filePath)
    {
        using var sha = SHA256.Create();
        using var stream = File.OpenRead(filePath);
        byte[] hash = sha.ComputeHash(stream);
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    private async Task<UpdateCheckResult> CheckGitHubReleaseAsync(string repo, CancellationToken ct)
    {
        try
        {
            string url = $"https://api.github.com/repos/{repo}/releases/latest";
            using var resp = await _httpClient.GetAsync(url, ct);
            if (!resp.IsSuccessStatusCode)
            {
                return new UpdateCheckResult { ErrorMessage = $"HTTP {(int)resp.StatusCode}" };
            }

            string json = await resp.Content.ReadAsStringAsync(ct);
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;

            string tag = root.GetProperty("tag_name").GetString() ?? string.Empty;
            string versionName = tag.TrimStart('v', 'V');
            string htmlUrl = root.TryGetProperty("html_url", out var hu) ? hu.GetString() ?? string.Empty : string.Empty;
            string published = root.TryGetProperty("published_at", out var pub) ? pub.GetString() ?? string.Empty : string.Empty;
            string body = root.TryGetProperty("body", out var bd) ? bd.GetString() ?? string.Empty : string.Empty;

            string exeUrl = string.Empty;
            string updateJsonAssetUrl = string.Empty;

            if (root.TryGetProperty("assets", out var assets) && assets.ValueKind == JsonValueKind.Array)
            {
                foreach (var asset in assets.EnumerateArray())
                {
                    string name = asset.GetProperty("name").GetString() ?? string.Empty;
                    string dl = asset.GetProperty("browser_download_url").GetString() ?? string.Empty;
                    if (name.EndsWith("Setup.exe", StringComparison.OrdinalIgnoreCase))
                    {
                        exeUrl = dl;
                    }
                    else if (string.Equals(name, "update.json", StringComparison.OrdinalIgnoreCase))
                    {
                        updateJsonAssetUrl = dl;
                    }
                }
            }

            UpdateManifest manifest;
            if (!string.IsNullOrWhiteSpace(updateJsonAssetUrl))
            {
                var detailed = await TryFetchManifestAsync(updateJsonAssetUrl, ct);
                manifest = detailed ?? new UpdateManifest();
                if (string.IsNullOrWhiteSpace(manifest.VersionName)) manifest.VersionName = versionName;
                if (string.IsNullOrWhiteSpace(manifest.ExeUrl)) manifest.ExeUrl = exeUrl;
                if (string.IsNullOrWhiteSpace(manifest.ReleasePageUrl)) manifest.ReleasePageUrl = htmlUrl;
            }
            else
            {
                manifest = new UpdateManifest
                {
                    VersionName = versionName,
                    ReleaseDate = published.Length >= 10 ? published[..10] : published,
                    ExeUrl = exeUrl,
                    ReleasePageUrl = htmlUrl,
                    Highlights = ParseHighlightsFromMarkdown(body)
                };
            }

            bool isNewer = IsNewerVersion(AppVersion.VersionName, manifest.VersionName, AppVersion.VersionCode, manifest.VersionCode);
            return new UpdateCheckResult
            {
                UpdateAvailable = isNewer,
                Manifest = manifest,
                SourceChannel = "GitHub Releases"
            };
        }
        catch (Exception ex)
        {
            return new UpdateCheckResult { ErrorMessage = ex.Message };
        }
    }

    private async Task<UpdateCheckResult> CheckFallbackJsonAsync(string url, CancellationToken ct)
    {
        try
        {
            var manifest = await TryFetchManifestAsync(url, ct);
            if (manifest is null || string.IsNullOrWhiteSpace(manifest.VersionName))
            {
                return new UpdateCheckResult { ErrorMessage = "Invalid update.json manifest." };
            }

            bool isNewer = IsNewerVersion(AppVersion.VersionName, manifest.VersionName, AppVersion.VersionCode, manifest.VersionCode);
            return new UpdateCheckResult
            {
                UpdateAvailable = isNewer,
                Manifest = manifest,
                SourceChannel = "Self-Hosted Manifest"
            };
        }
        catch (Exception ex)
        {
            return new UpdateCheckResult { ErrorMessage = ex.Message };
        }
    }

    private async Task<UpdateManifest?> TryFetchManifestAsync(string url, CancellationToken ct)
    {
        using var resp = await _httpClient.GetAsync(url, ct);
        if (!resp.IsSuccessStatusCode) return null;
        string json = await resp.Content.ReadAsStringAsync(ct);
        return JsonSerializer.Deserialize<UpdateManifest>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
    }

    private static List<string> ParseHighlightsFromMarkdown(string markdown)
    {
        var items = new List<string>();
        foreach (string rawLine in markdown.Split('\n'))
        {
            string line = rawLine.Trim();
            if (line.StartsWith("- ") || line.StartsWith("* "))
            {
                items.Add(line[2..].Trim());
            }
            if (items.Count >= 5) break;
        }
        if (items.Count == 0)
        {
            items.Add("Stability, security, and performance improvements.");
        }
        return items;
    }
}

using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using LEHA.Guard.Core.Models;

namespace LEHA.Guard.Core.Services;

public sealed class AlertService
{
    private readonly HttpClient _httpClient;
    private readonly StructuredLogger _logger;

    public AlertService(StructuredLogger logger, HttpClient? httpClient = null)
    {
        _logger = logger;
        _httpClient = httpClient ?? new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
    }

    public async Task<bool> SendIntrusionAlertAsync(AppSettings settings, IntrusionEvent ev, CancellationToken ct = default)
    {
        bool anySent = false;

        if (settings.EnableTelegramAlerts &&
            !string.IsNullOrWhiteSpace(settings.TelegramBotToken) &&
            !string.IsNullOrWhiteSpace(settings.TelegramChatId))
        {
            bool ok = await SendTelegramAsync(settings.TelegramBotToken, settings.TelegramChatId, ev, ct);
            anySent |= ok;
        }

        if (settings.EnableWebhookAlerts && !string.IsNullOrWhiteSpace(settings.WebhookUrl))
        {
            bool ok = await SendWebhookAsync(settings.WebhookUrl, settings.WebhookBearerToken, ev, ct);
            anySent |= ok;
        }

        return anySent;
    }

    public async Task<(bool Success, string Message)> SendTestAlertAsync(AppSettings settings, CancellationToken ct = default)
    {
        var sample = new IntrusionEvent
        {
            SessionId = "test-session",
            TimestampUtc = DateTimeOffset.UtcNow,
            TriggerType = "Alert Test",
            Details = "Connectivity verification from LEHA Guard.",
            DeviceState = Environment.MachineName
        };

        var messages = new List<string>();
        bool anyConfigured = false;
        bool allSucceeded = true;

        if (settings.EnableTelegramAlerts)
        {
            anyConfigured = true;
            bool ok = await SendTelegramAsync(settings.TelegramBotToken, settings.TelegramChatId, sample, ct);
            messages.Add(ok ? "Telegram delivered." : "Telegram delivery failed.");
            allSucceeded &= ok;
        }

        if (settings.EnableWebhookAlerts)
        {
            anyConfigured = true;
            bool ok = await SendWebhookAsync(settings.WebhookUrl, settings.WebhookBearerToken, sample, ct);
            messages.Add(ok ? "Webhook delivered." : "Webhook delivery failed.");
            allSucceeded &= ok;
        }

        if (!anyConfigured)
        {
            return (false, "Enable Telegram or HTTPS Webhook alerts before running a test.");
        }

        return (allSucceeded, string.Join(" ", messages));
    }

    private async Task<bool> SendTelegramAsync(string botToken, string chatId, IntrusionEvent ev, CancellationToken ct)
    {
        try
        {
            string caption = $"LEHA Guard Alert\nTrigger: {ev.TriggerType}\nTime: {ev.TimestampUtc.ToLocalTime():yyyy-MM-dd HH:mm:ss}\nHost: {ev.DeviceState}\nDetails: {ev.Details}";
            string? photo = ev.PrimaryThumbnailPath;

            if (!string.IsNullOrWhiteSpace(photo) && File.Exists(photo))
            {
                using var form = new MultipartFormDataContent();
                form.Add(new StringContent(chatId), "chat_id");
                form.Add(new StringContent(caption), "caption");
                byte[] bytes = await File.ReadAllBytesAsync(photo, ct);
                var imgContent = new ByteArrayContent(bytes);
                imgContent.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
                form.Add(imgContent, "photo", Path.GetFileName(photo));

                string url = $"https://api.telegram.org/bot{botToken.Trim()}/sendPhoto";
                using var resp = await _httpClient.PostAsync(url, form, ct);
                return resp.IsSuccessStatusCode;
            }
            else
            {
                string url = $"https://api.telegram.org/bot{botToken.Trim()}/sendMessage";
                var payload = JsonSerializer.Serialize(new { chat_id = chatId.Trim(), text = caption });
                using var content = new StringContent(payload, Encoding.UTF8, "application/json");
                using var resp = await _httpClient.PostAsync(url, content, ct);
                return resp.IsSuccessStatusCode;
            }
        }
        catch (Exception ex)
        {
            _logger.Error("AlertService", "Telegram alert dispatch failed.", ex);
            return false;
        }
    }

    private async Task<bool> SendWebhookAsync(string webhookUrl, string bearerToken, IntrusionEvent ev, CancellationToken ct)
    {
        try
        {
            if (!Uri.TryCreate(webhookUrl.Trim(), UriKind.Absolute, out Uri? uri) ||
                (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp))
            {
                return false;
            }

            string? photoBase64 = null;
            string? photo = ev.PrimaryThumbnailPath;
            if (!string.IsNullOrWhiteSpace(photo) && File.Exists(photo))
            {
                byte[] bytes = await File.ReadAllBytesAsync(photo, ct);
                photoBase64 = Convert.ToBase64String(bytes);
            }

            var payload = new
            {
                product = AppVersion.ProductName,
                version = AppVersion.VersionName,
                sessionId = ev.SessionId,
                timestampUtc = ev.TimestampUtc.ToString("O"),
                trigger = ev.TriggerType,
                details = ev.Details,
                deviceState = ev.DeviceState,
                wrongPinCount = ev.WrongPinCount,
                photoBase64
            };

            using var req = new HttpRequestMessage(HttpMethod.Post, uri)
            {
                Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json")
            };
            if (!string.IsNullOrWhiteSpace(bearerToken))
            {
                req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearerToken.Trim());
            }

            using var resp = await _httpClient.SendAsync(req, ct);
            return resp.IsSuccessStatusCode;
        }
        catch (Exception ex)
        {
            _logger.Error("AlertService", "Webhook alert dispatch failed.", ex);
            return false;
        }
    }
}

using System.Globalization;
using System.Text;
using System.Text.Json;
using LEHA.Guard.Core.Models;
using Microsoft.Data.Sqlite;

namespace LEHA.Guard.Core.Storage;

public sealed class EvidenceRepository
{
    private readonly DatabaseContext _db;

    public EvidenceRepository(DatabaseContext db)
    {
        _db = db;
    }

    public void StartSession(ProtectionSession session)
    {
        using var conn = _db.CreateConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO sessions (session_id, mode, started_utc, ended_utc, intrusion_count, wrong_pin_attempts, unlock_method)
            VALUES ($id, $mode, $start, $end, $intrusions, $wrongPins, $unlock);
            """;
        cmd.Parameters.AddWithValue("$id", session.SessionId);
        cmd.Parameters.AddWithValue("$mode", (int)session.Mode);
        cmd.Parameters.AddWithValue("$start", session.StartedUtc.ToString("O"));
        cmd.Parameters.AddWithValue("$end", (object?)session.EndedUtc?.ToString("O") ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$intrusions", session.IntrusionCount);
        cmd.Parameters.AddWithValue("$wrongPins", session.WrongPinAttempts);
        cmd.Parameters.AddWithValue("$unlock", session.UnlockMethod);
        cmd.ExecuteNonQuery();
    }

    public void EndSession(ProtectionSession session)
    {
        using var conn = _db.CreateConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            UPDATE sessions
            SET ended_utc = $end, intrusion_count = $intrusions, wrong_pin_attempts = $wrongPins, unlock_method = $unlock
            WHERE session_id = $id;
            """;
        cmd.Parameters.AddWithValue("$id", session.SessionId);
        cmd.Parameters.AddWithValue("$end", (session.EndedUtc ?? DateTimeOffset.UtcNow).ToString("O"));
        cmd.Parameters.AddWithValue("$intrusions", session.IntrusionCount);
        cmd.Parameters.AddWithValue("$wrongPins", session.WrongPinAttempts);
        cmd.Parameters.AddWithValue("$unlock", session.UnlockMethod);
        cmd.ExecuteNonQuery();
    }

    public long AddEvent(IntrusionEvent ev)
    {
        using var conn = _db.CreateConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO intrusion_events
            (session_id, timestamp_utc, trigger_type, details, device_state, wrong_pin_count, photo_paths_json, video_path, audio_path, screenshot_path, alert_sent)
            VALUES ($sid, $ts, $trig, $det, $dev, $wpin, $photos, $vid, $aud, $scr, $alert);
            SELECT last_insert_rowid();
            """;
        cmd.Parameters.AddWithValue("$sid", ev.SessionId);
        cmd.Parameters.AddWithValue("$ts", ev.TimestampUtc.ToString("O"));
        cmd.Parameters.AddWithValue("$trig", ev.TriggerType);
        cmd.Parameters.AddWithValue("$det", ev.Details);
        cmd.Parameters.AddWithValue("$dev", ev.DeviceState);
        cmd.Parameters.AddWithValue("$wpin", ev.WrongPinCount);
        cmd.Parameters.AddWithValue("$photos", JsonSerializer.Serialize(ev.PhotoPaths));
        cmd.Parameters.AddWithValue("$vid", (object?)ev.VideoPath ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$aud", (object?)ev.AudioPath ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$scr", (object?)ev.ScreenshotPath ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$alert", ev.AlertSent ? 1 : 0);

        long id = Convert.ToInt64(cmd.ExecuteScalar(), CultureInfo.InvariantCulture);
        ev.Id = id;
        return id;
    }

    public void UpdateEventMedia(IntrusionEvent ev)
    {
        using var conn = _db.CreateConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            UPDATE intrusion_events
            SET photo_paths_json = $photos, video_path = $vid, audio_path = $aud, screenshot_path = $scr, alert_sent = $alert
            WHERE id = $id;
            """;
        cmd.Parameters.AddWithValue("$id", ev.Id);
        cmd.Parameters.AddWithValue("$photos", JsonSerializer.Serialize(ev.PhotoPaths));
        cmd.Parameters.AddWithValue("$vid", (object?)ev.VideoPath ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$aud", (object?)ev.AudioPath ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$scr", (object?)ev.ScreenshotPath ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$alert", ev.AlertSent ? 1 : 0);
        cmd.ExecuteNonQuery();
    }

    public List<IntrusionEvent> GetEvents(string? triggerFilter = null, string? sessionId = null, int limit = 200)
    {
        var list = new List<IntrusionEvent>();
        using var conn = _db.CreateConnection();
        using var cmd = conn.CreateCommand();

        var where = new List<string>();
        if (!string.IsNullOrWhiteSpace(triggerFilter) && !string.Equals(triggerFilter, "All", StringComparison.OrdinalIgnoreCase))
        {
            where.Add("trigger_type = $trig");
            cmd.Parameters.AddWithValue("$trig", triggerFilter);
        }
        if (!string.IsNullOrWhiteSpace(sessionId))
        {
            where.Add("session_id = $sid");
            cmd.Parameters.AddWithValue("$sid", sessionId);
        }

        string whereClause = where.Count > 0 ? "WHERE " + string.Join(" AND ", where) : string.Empty;
        cmd.CommandText = $"""
            SELECT id, session_id, timestamp_utc, trigger_type, details, device_state, wrong_pin_count,
                   photo_paths_json, video_path, audio_path, screenshot_path, alert_sent
            FROM intrusion_events
            {whereClause}
            ORDER BY timestamp_utc DESC
            LIMIT $limit;
            """;
        cmd.Parameters.AddWithValue("$limit", limit);

        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            list.Add(ReadEvent(reader));
        }
        return list;
    }

    public void DeleteEvent(long eventId, bool deleteMediaFiles = true)
    {
        IntrusionEvent? existing = GetEventById(eventId);
        if (existing is not null && deleteMediaFiles)
        {
            TryDeleteFiles(existing);
        }

        using var conn = _db.CreateConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "DELETE FROM intrusion_events WHERE id = $id;";
        cmd.Parameters.AddWithValue("$id", eventId);
        cmd.ExecuteNonQuery();
    }

    public (TimeSpan ProtectedTimeToday, int IntrusionsToday, int CapturesToday) GetTodayStats()
    {
        DateTime localStart = DateTime.Today;
        DateTimeOffset utcStart = new DateTimeOffset(localStart, TimeZoneInfo.Local.GetUtcOffset(localStart)).ToUniversalTime();

        TimeSpan totalTime = TimeSpan.Zero;
        using var conn = _db.CreateConnection();

        using (var sCmd = conn.CreateCommand())
        {
            sCmd.CommandText = "SELECT started_utc, ended_utc FROM sessions WHERE started_utc >= $start;";
            sCmd.Parameters.AddWithValue("$start", utcStart.ToString("O"));
            using var reader = sCmd.ExecuteReader();
            while (reader.Read())
            {
                DateTimeOffset s = DateTimeOffset.Parse(reader.GetString(0), CultureInfo.InvariantCulture);
                DateTimeOffset e = reader.IsDBNull(1)
                    ? DateTimeOffset.UtcNow
                    : DateTimeOffset.Parse(reader.GetString(1), CultureInfo.InvariantCulture);
                if (e > s)
                {
                    totalTime += (e - s);
                }
            }
        }

        int eventsCount = 0;
        int capturesCount = 0;
        using (var eCmd = conn.CreateCommand())
        {
            eCmd.CommandText = "SELECT photo_paths_json, video_path, screenshot_path FROM intrusion_events WHERE timestamp_utc >= $start;";
            eCmd.Parameters.AddWithValue("$start", utcStart.ToString("O"));
            using var reader = eCmd.ExecuteReader();
            while (reader.Read())
            {
                eventsCount++;
                var photos = JsonSerializer.Deserialize<List<string>>(reader.GetString(0)) ?? new();
                capturesCount += photos.Count;
                if (!reader.IsDBNull(1) && !string.IsNullOrWhiteSpace(reader.GetString(1))) capturesCount++;
                if (!reader.IsDBNull(2) && !string.IsNullOrWhiteSpace(reader.GetString(2))) capturesCount++;
            }
        }

        return (totalTime, eventsCount, capturesCount);
    }

    public int EnforceRetention(int retentionDays, int maxStorageMb, string evidenceRoot)
    {
        int removed = 0;
        if (retentionDays > 0)
        {
            DateTimeOffset cutoff = DateTimeOffset.UtcNow.AddDays(-retentionDays);
            var oldEvents = new List<IntrusionEvent>();
            using (var conn = _db.CreateConnection())
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = """
                    SELECT id, session_id, timestamp_utc, trigger_type, details, device_state, wrong_pin_count,
                           photo_paths_json, video_path, audio_path, screenshot_path, alert_sent
                    FROM intrusion_events
                    WHERE timestamp_utc < $cutoff;
                    """;
                cmd.Parameters.AddWithValue("$cutoff", cutoff.ToString("O"));
                using var reader = cmd.ExecuteReader();
                while (reader.Read())
                {
                    oldEvents.Add(ReadEvent(reader));
                }
            }

            foreach (var ev in oldEvents)
            {
                DeleteEvent(ev.Id, deleteMediaFiles: true);
                removed++;
            }
        }

        if (maxStorageMb > 0 && Directory.Exists(evidenceRoot))
        {
            long capBytes = (long)maxStorageMb * 1024L * 1024L;
            var files = new DirectoryInfo(evidenceRoot)
                .EnumerateFiles("*", SearchOption.AllDirectories)
                .OrderBy(f => f.CreationTimeUtc)
                .ToList();

            long totalBytes = files.Sum(f => f.Length);
            foreach (var file in files)
            {
                if (totalBytes <= capBytes) break;
                try
                {
                    long len = file.Length;
                    file.Delete();
                    totalBytes -= len;
                    removed++;
                }
                catch
                {
                    // Ignore locked files during cleanup
                }
            }
        }

        return removed;
    }

    public void ExportEventsToCsv(string filePath, IEnumerable<IntrusionEvent> events)
    {
        var sb = new StringBuilder();
        sb.AppendLine("Id,TimestampLocal,SessionId,Trigger,Details,DeviceState,WrongPinCount,PhotoCount,VideoPath,ScreenshotPath,AlertSent");
        foreach (var ev in events)
        {
            sb.Append(ev.Id).Append(',')
              .Append(CsvEscape(ev.TimestampUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss"))).Append(',')
              .Append(CsvEscape(ev.SessionId)).Append(',')
              .Append(CsvEscape(ev.TriggerType)).Append(',')
              .Append(CsvEscape(ev.Details)).Append(',')
              .Append(CsvEscape(ev.DeviceState)).Append(',')
              .Append(ev.WrongPinCount).Append(',')
              .Append(ev.PhotoPaths.Count).Append(',')
              .Append(CsvEscape(ev.VideoPath ?? string.Empty)).Append(',')
              .Append(CsvEscape(ev.ScreenshotPath ?? string.Empty)).Append(',')
              .Append(ev.AlertSent ? "Yes" : "No")
              .AppendLine();
        }
        File.WriteAllText(filePath, sb.ToString(), Encoding.UTF8);
    }

    private IntrusionEvent? GetEventById(long eventId)
    {
        using var conn = _db.CreateConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT id, session_id, timestamp_utc, trigger_type, details, device_state, wrong_pin_count,
                   photo_paths_json, video_path, audio_path, screenshot_path, alert_sent
            FROM intrusion_events WHERE id = $id;
            """;
        cmd.Parameters.AddWithValue("$id", eventId);
        using var reader = cmd.ExecuteReader();
        return reader.Read() ? ReadEvent(reader) : null;
    }

    private static IntrusionEvent ReadEvent(SqliteDataReader reader)
    {
        return new IntrusionEvent
        {
            Id = reader.GetInt64(0),
            SessionId = reader.GetString(1),
            TimestampUtc = DateTimeOffset.Parse(reader.GetString(2), CultureInfo.InvariantCulture),
            TriggerType = reader.GetString(3),
            Details = reader.GetString(4),
            DeviceState = reader.GetString(5),
            WrongPinCount = reader.GetInt32(6),
            PhotoPaths = JsonSerializer.Deserialize<List<string>>(reader.GetString(7)) ?? new(),
            VideoPath = reader.IsDBNull(8) ? null : reader.GetString(8),
            AudioPath = reader.IsDBNull(9) ? null : reader.GetString(9),
            ScreenshotPath = reader.IsDBNull(10) ? null : reader.GetString(10),
            AlertSent = reader.GetInt32(11) == 1
        };
    }

    private static void TryDeleteFiles(IntrusionEvent ev)
    {
        foreach (string p in ev.PhotoPaths) TryDeleteFile(p);
        if (!string.IsNullOrWhiteSpace(ev.VideoPath)) TryDeleteFile(ev.VideoPath);
        if (!string.IsNullOrWhiteSpace(ev.AudioPath)) TryDeleteFile(ev.AudioPath);
        if (!string.IsNullOrWhiteSpace(ev.ScreenshotPath)) TryDeleteFile(ev.ScreenshotPath);
    }

    private static void TryDeleteFile(string path)
    {
        try
        {
            if (File.Exists(path)) File.Delete(path);
        }
        catch
        {
            // Ignore file deletion failures
        }
    }

    private static string CsvEscape(string input)
    {
        if (input.Contains(',') || input.Contains('"') || input.Contains('\n'))
        {
            return $"\"{input.Replace("\"", "\"\"")}\"";
        }
        return input;
    }
}

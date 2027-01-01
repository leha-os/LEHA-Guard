using System.Text.Json;
using LEHA.Guard.Core.Models;

namespace LEHA.Guard.Core.Storage;

public sealed class SettingsRepository
{
    private const string SettingsKey = "app_settings_v1";
    private readonly DatabaseContext _db;
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    public SettingsRepository(DatabaseContext db)
    {
        _db = db;
    }

    public AppSettings Load()
    {
        using var conn = _db.CreateConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT value FROM settings WHERE key = $key;";
        cmd.Parameters.AddWithValue("$key", SettingsKey);
        object? result = cmd.ExecuteScalar();
        if (result is string json && !string.IsNullOrWhiteSpace(json))
        {
            try
            {
                return JsonSerializer.Deserialize<AppSettings>(json, JsonOptions) ?? new AppSettings();
            }
            catch
            {
                return new AppSettings();
            }
        }
        return new AppSettings();
    }

    public void Save(AppSettings settings)
    {
        string json = JsonSerializer.Serialize(settings, JsonOptions);
        using var conn = _db.CreateConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO settings (key, value, updated_utc)
            VALUES ($key, $value, $updated)
            ON CONFLICT(key) DO UPDATE SET value = excluded.value, updated_utc = excluded.updated_utc;
            """;
        cmd.Parameters.AddWithValue("$key", SettingsKey);
        cmd.Parameters.AddWithValue("$value", json);
        cmd.Parameters.AddWithValue("$updated", DateTimeOffset.UtcNow.ToString("O"));
        cmd.ExecuteNonQuery();
    }

    public void ExportToFile(AppSettings settings, string filePath)
    {
        string json = JsonSerializer.Serialize(settings, JsonOptions);
        File.WriteAllText(filePath, json);
    }

    public AppSettings ImportFromFile(string filePath)
    {
        string json = File.ReadAllText(filePath);
        AppSettings? imported = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions);
        if (imported is null)
        {
            throw new InvalidDataException("The selected settings file is invalid.");
        }
        Save(imported);
        return imported;
    }
}

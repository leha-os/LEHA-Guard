using Microsoft.Data.Sqlite;

namespace LEHA.Guard.Core.Storage;

public sealed class DatabaseContext
{
    public string ConnectionString { get; }

    public DatabaseContext(string databasePath)
    {
        string? dir = Path.GetDirectoryName(databasePath);
        if (!string.IsNullOrWhiteSpace(dir))
        {
            Directory.CreateDirectory(dir);
        }

        var builder = new SqliteConnectionStringBuilder
        {
            DataSource = databasePath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Cache = SqliteCacheMode.Shared
        };
        ConnectionString = builder.ToString();
        InitializeSchema();
    }

    public SqliteConnection CreateConnection()
    {
        var conn = new SqliteConnection(ConnectionString);
        conn.Open();
        using var pragma = conn.CreateCommand();
        pragma.CommandText = "PRAGMA journal_mode=WAL; PRAGMA synchronous=NORMAL;";
        pragma.ExecuteNonQuery();
        return conn;
    }

    private void InitializeSchema()
    {
        using var conn = CreateConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            CREATE TABLE IF NOT EXISTS settings (
                key TEXT PRIMARY KEY,
                value TEXT NOT NULL,
                updated_utc TEXT NOT NULL
            );

            CREATE TABLE IF NOT EXISTS sessions (
                session_id TEXT PRIMARY KEY,
                mode INTEGER NOT NULL,
                started_utc TEXT NOT NULL,
                ended_utc TEXT,
                intrusion_count INTEGER NOT NULL DEFAULT 0,
                wrong_pin_attempts INTEGER NOT NULL DEFAULT 0,
                unlock_method TEXT NOT NULL DEFAULT ''
            );

            CREATE TABLE IF NOT EXISTS intrusion_events (
                id INTEGER PRIMARY KEY AUTOINCREMENT,
                session_id TEXT NOT NULL,
                timestamp_utc TEXT NOT NULL,
                trigger_type TEXT NOT NULL,
                details TEXT NOT NULL DEFAULT '',
                device_state TEXT NOT NULL DEFAULT '',
                wrong_pin_count INTEGER NOT NULL DEFAULT 0,
                photo_paths_json TEXT NOT NULL DEFAULT '[]',
                video_path TEXT,
                audio_path TEXT,
                screenshot_path TEXT,
                alert_sent INTEGER NOT NULL DEFAULT 0
            );

            CREATE INDEX IF NOT EXISTS idx_events_timestamp ON intrusion_events(timestamp_utc DESC);
            CREATE INDEX IF NOT EXISTS idx_events_session ON intrusion_events(session_id);
            """;
        cmd.ExecuteNonQuery();
    }
}

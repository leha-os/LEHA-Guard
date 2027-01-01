using System.Text.Json;

namespace LEHA.Guard.Core.Services;

public sealed class StructuredLogger
{
    private readonly string _logsDirectory;
    private readonly object _gate = new();
    private const int MaxLogFiles = 14;

    public StructuredLogger(string logsDirectory)
    {
        _logsDirectory = logsDirectory;
        Directory.CreateDirectory(_logsDirectory);
        PruneOldLogs();
    }

    public void Info(string component, string message, object? data = null) => Write("INFO", component, message, data);
    public void Warn(string component, string message, object? data = null) => Write("WARN", component, message, data);
    public void Error(string component, string message, Exception? ex = null) =>
        Write("ERROR", component, message, ex is null ? null : new { ex.GetType().Name, ex.Message, ex.StackTrace });

    private void Write(string level, string component, string message, object? data)
    {
        try
        {
            string file = Path.Combine(_logsDirectory, $"leha-guard-{DateTime.UtcNow:yyyy-MM-dd}.jsonl");
            var entry = new
            {
                ts = DateTimeOffset.UtcNow.ToString("O"),
                level,
                component,
                message,
                data
            };
            string line = JsonSerializer.Serialize(entry);
            lock (_gate)
            {
                File.AppendAllText(file, line + Environment.NewLine);
            }
        }
        catch
        {
            // Never allow logging failures to crash the workstation guard
        }
    }

    private void PruneOldLogs()
    {
        try
        {
            var files = new DirectoryInfo(_logsDirectory)
                .EnumerateFiles("leha-guard-*.jsonl")
                .OrderByDescending(f => f.Name)
                .Skip(MaxLogFiles);

            foreach (var f in files)
            {
                f.Delete();
            }
        }
        catch
        {
            // Ignore cleanup errors
        }
    }
}

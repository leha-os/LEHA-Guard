namespace LEHA.Guard.Core.Storage;

public sealed class AppPaths
{
    public bool IsPortableMode { get; }
    public string BaseDataDirectory { get; }
    public string DatabasePath { get; }
    public string LogsDirectory { get; }
    public string DefaultEvidenceDirectory { get; }

    public AppPaths(string? executableDirectory = null)
    {
        string exeDir = executableDirectory ?? AppContext.BaseDirectory;
        string portableMarker = Path.Combine(exeDir, "portable.txt");
        IsPortableMode = File.Exists(portableMarker);

        if (IsPortableMode)
        {
            BaseDataDirectory = Path.Combine(exeDir, "Data");
            DefaultEvidenceDirectory = Path.Combine(BaseDataDirectory, "Evidence");
        }
        else
        {
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            BaseDataDirectory = Path.Combine(appData, "LEHA Guard");
            string pictures = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);
            DefaultEvidenceDirectory = Path.Combine(pictures, "LEHA-Guard");
        }

        LogsDirectory = Path.Combine(BaseDataDirectory, "Logs");
        DatabasePath = Path.Combine(BaseDataDirectory, "leha-guard.db");

        Directory.CreateDirectory(BaseDataDirectory);
        Directory.CreateDirectory(LogsDirectory);
    }

    public string ResolveEvidenceDirectory(string? configuredPath)
    {
        string dir = string.IsNullOrWhiteSpace(configuredPath)
            ? DefaultEvidenceDirectory
            : configuredPath;
        Directory.CreateDirectory(dir);
        return dir;
    }

    public string CreateDatedEvidenceDirectory(string? configuredPath, DateTime localNow)
    {
        string root = ResolveEvidenceDirectory(configuredPath);
        string dated = Path.Combine(root, localNow.ToString("yyyy-MM-dd"));
        Directory.CreateDirectory(dated);
        return dated;
    }
}

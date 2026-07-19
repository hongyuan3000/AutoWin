namespace WinAutomator.Recording;

using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

public static class RecordingPersistenceStore
{
    public const int CurrentSchemaVersion = 1;
    public const string FileExtension = ".winrec.json";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PreferredObjectCreationHandling = JsonObjectCreationHandling.Populate,
        Converters = { new JsonStringEnumConverter() }
    };

    public static string TempRecordingDirectory =>
        Path.Combine(AppSettingsStore.SettingsDirectory, "Recordings", "Temp");

    public static string GetRecentPath(RecordedAutomation recording)
    {
        ArgumentNullException.ThrowIfNull(recording);
        string fallback = recording.Id.ToString("D");
        string fileName = SanitizeFileName(recording.Name, fallback);
        return Path.Combine(TempRecordingDirectory, fileName + FileExtension);
    }

    public static string SaveRecent(RecordedAutomation recording, int maximumRecentRecordings)
    {
        string path = GetRecentPath(recording);
        Save(recording, path);
        TrimRecentRecordings(maximumRecentRecordings);
        return path;
    }

    public static void Save(RecordedAutomation recording, string path)
    {
        ArgumentNullException.ThrowIfNull(recording);
        if (string.IsNullOrWhiteSpace(path))
        {
            throw new ArgumentException("Recording path is required.", nameof(path));
        }

        string fullPath = Path.GetFullPath(path);
        string? directory = Path.GetDirectoryName(fullPath);
        if (string.IsNullOrWhiteSpace(directory))
        {
            throw new InvalidOperationException("Recording path has no directory.");
        }

        Directory.CreateDirectory(directory);
        RecordingDocument document = new()
        {
            SchemaVersion = CurrentSchemaVersion,
            SavedAtUtc = DateTimeOffset.UtcNow,
            Recording = recording
        };
        string temporaryPath = fullPath + ".tmp";
        File.WriteAllText(temporaryPath, JsonSerializer.Serialize(document, JsonOptions));
        File.Move(temporaryPath, fullPath, overwrite: true);
    }

    public static RecordedAutomation Load(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            throw new ArgumentException("Recording path is required.", nameof(path));
        }

        RecordingDocument document = JsonSerializer.Deserialize<RecordingDocument>(
            File.ReadAllText(Path.GetFullPath(path)),
            JsonOptions) ?? throw new InvalidOperationException("Recording file is empty.");
        if (document.SchemaVersion <= 0 || document.SchemaVersion > CurrentSchemaVersion)
        {
            throw new NotSupportedException(
                "Recording schema version " + document.SchemaVersion + " is not supported.");
        }

        RecordedAutomation recording = document.Recording
            ?? throw new InvalidOperationException("Recording file does not contain a recording.");
        if (string.IsNullOrWhiteSpace(recording.Name))
        {
            recording.Name = recording.Id.ToString("D");
        }

        return recording;
    }

    public static void TrimRecentRecordings(int maximumRecentRecordings)
    {
        int maximum = Math.Clamp(maximumRecentRecordings, 1, 100000);
        string directory = Path.GetFullPath(TempRecordingDirectory);
        if (!Directory.Exists(directory))
        {
            return;
        }

        FileInfo[] files = new DirectoryInfo(directory)
            .EnumerateFiles("*" + FileExtension, SearchOption.TopDirectoryOnly)
            .OrderByDescending(file => file.LastWriteTimeUtc)
            .ToArray();
        foreach (FileInfo file in files.Skip(maximum))
        {
            if (string.Equals(file.DirectoryName, directory, StringComparison.OrdinalIgnoreCase))
            {
                file.Delete();
            }
        }
    }

    public static string GetRecordingNameFromPath(string path)
    {
        string fileName = Path.GetFileName(path);
        return fileName.EndsWith(FileExtension, StringComparison.OrdinalIgnoreCase)
            ? fileName[..^FileExtension.Length]
            : Path.GetFileNameWithoutExtension(fileName);
    }

    private static string SanitizeFileName(string? name, string fallback)
    {
        HashSet<char> invalid = Path.GetInvalidFileNameChars().ToHashSet();
        string cleaned = new((name ?? "").Select(character => invalid.Contains(character) ? '_' : character).ToArray());
        cleaned = cleaned.Trim().TrimEnd('.');
        return string.IsNullOrWhiteSpace(cleaned) ? fallback : cleaned;
    }

    private sealed class RecordingDocument
    {
        public int SchemaVersion { get; set; }

        public DateTimeOffset SavedAtUtc { get; set; }

        public RecordedAutomation? Recording { get; set; }
    }
}

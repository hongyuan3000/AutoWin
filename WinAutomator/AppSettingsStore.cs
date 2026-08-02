namespace WinAutomator;

using System.IO;
using System.Text.Json;

public static class AppSettingsStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    public static string SettingsDirectory =>
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "WinAutomator");

    public static string SettingsFilePath => Path.Combine(SettingsDirectory, "appsettings.json");

    public static AppSettings Load()
    {
        try
        {
            if (!File.Exists(SettingsFilePath))
            {
                AppSettings defaultSettings = new();
                Save(defaultSettings);
                return defaultSettings;
            }

            AppSettings settings = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(SettingsFilePath), JsonOptions) ?? new AppSettings();
            bool migrated = settings.SettingsVersion < AppSettings.CurrentSettingsVersion;
            Normalize(settings);
            if (migrated)
            {
                Save(settings);
            }
            return settings;
        }
        catch (Exception)
        {
            return new AppSettings();
        }
    }

    public static void Save(AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        Normalize(settings);
        Directory.CreateDirectory(SettingsDirectory);
        File.WriteAllText(SettingsFilePath, JsonSerializer.Serialize(settings, JsonOptions));
    }

    internal static void Normalize(AppSettings settings)
    {
        if (settings.SettingsVersion < 1)
        {
            if (string.IsNullOrWhiteSpace(settings.ShowAutomatorsHotkey)
                || string.Equals(settings.ShowAutomatorsHotkey.Trim(), "Ctrl+Alt+A", StringComparison.OrdinalIgnoreCase))
            {
                settings.ShowAutomatorsHotkey = "F8";
            }

            if (string.IsNullOrWhiteSpace(settings.ContextAutomatorsHotkey)
                || string.Equals(settings.ContextAutomatorsHotkey.Trim(), "Ctrl+Alt+Space", StringComparison.OrdinalIgnoreCase))
            {
                settings.ContextAutomatorsHotkey = "F9";
            }

            settings.SettingsVersion = AppSettings.CurrentSettingsVersion;
        }

        settings.WindowForegroundIntervalMilliseconds = Math.Clamp(settings.WindowForegroundIntervalMilliseconds, 0, 10000);
        settings.DefaultAutoInsertedWaitMilliseconds = Math.Clamp(settings.DefaultAutoInsertedWaitMilliseconds, 0, 600000);
        settings.RecorderMaximumRecentRecordings = Math.Clamp(settings.RecorderMaximumRecentRecordings, 1, 100000);
        settings.ChromiumStartTimeoutMilliseconds = Math.Clamp(settings.ChromiumStartTimeoutMilliseconds, 1000, 120000);
        settings.ChromiumEdgeProfileName = NormalizeValue(settings.ChromiumEdgeProfileName, "Default");
        settings.ChromiumEdgeInitialUrl = NormalizeValue(settings.ChromiumEdgeInitialUrl, "about:blank");
        settings.ChromiumEdgeExecutablePath = NormalizeOptionalValue(settings.ChromiumEdgeExecutablePath);
        settings.ChromiumChromeProfileName = NormalizeValue(settings.ChromiumChromeProfileName, "Default");
        settings.ChromiumChromeInitialUrl = NormalizeValue(settings.ChromiumChromeInitialUrl, "about:blank");
        settings.ChromiumChromeExecutablePath = NormalizeOptionalValue(settings.ChromiumChromeExecutablePath);
        if (!Enum.IsDefined(settings.DomAnalyzerBrowserPreference))
        {
            settings.DomAnalyzerBrowserPreference = DomAnalyzerBrowserPreference.SystemDefault;
        }
        settings.ShowAutomatorsHotkey = string.IsNullOrWhiteSpace(settings.ShowAutomatorsHotkey)
            ? "F8"
            : settings.ShowAutomatorsHotkey.Trim();
        settings.ContextAutomatorsHotkey = string.IsNullOrWhiteSpace(settings.ContextAutomatorsHotkey)
            ? "F9"
            : settings.ContextAutomatorsHotkey.Trim();
        settings.ContractWorkspacePath = NormalizeOptionalValue(settings.ContractWorkspacePath);
    }

    private static string NormalizeValue(string? value, string fallback)
        => string.IsNullOrWhiteSpace(value) ? fallback : value.Trim();

    private static string? NormalizeOptionalValue(string? value)
        => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}

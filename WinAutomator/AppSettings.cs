namespace WinAutomator;

using AutoWin.DynType;

public enum DomAnalyzerBrowserPreference
{
    SystemDefault,
    Edge,
    Chrome
}

[DisplayTypeDyn]
public sealed class AppSettings
{
    internal const int CurrentSettingsVersion = 1;

    public static AppSettings Current { get; private set; } = AppSettingsStore.Load();

    public int WindowForegroundIntervalMilliseconds { get; set; } = 250;

    public bool DefaultAutoInsertWaitAfterStep { get; set; } = true;

    public int DefaultAutoInsertedWaitMilliseconds { get; set; } = 500;

    [DisplayMemberDyn(NotDisplayed = true)]
    public int SettingsVersion { get; set; }

    public string ShowAutomatorsHotkey { get; set; } = "F8";

    public string ContextAutomatorsHotkey { get; set; } = "F9";

    public string? ContractWorkspacePath { get; set; }

    public bool RecorderUseProcessNameForMatchingTitle { get; set; } = true;

    public bool RecorderPreferChildWindowForButtons { get; set; } = true;

    public bool RecorderPreferChildWindowForCommonControls { get; set; }

    public bool RecorderIgnoreUnstableTopWindowClassNames { get; set; } = true;

    public bool RecorderRelaxTitleWhenSameWindowChanges { get; set; } = true;

    public bool RecorderChooseNearestCoordinateAnchor { get; set; }

    public int RecorderMaximumRecentRecordings { get; set; } = 1000;

    public bool AutomaticRecordingRecordTiming { get; set; } = true;

    public int AutomaticRecordingWaitThresholdMilliseconds { get; set; } = 1000;

    public int AutomaticRecordingKeyboardGroupingMilliseconds { get; set; } = 750;

    public int AutomaticRecordingDragThresholdPixels { get; set; } = 6;

    public string ChromiumEdgeProfileName { get; set; } = "Default";

    public string ChromiumEdgeInitialUrl { get; set; } = "about:blank";

    public string? ChromiumEdgeExecutablePath { get; set; }

    public string ChromiumChromeProfileName { get; set; } = "Default";

    public string ChromiumChromeInitialUrl { get; set; } = "about:blank";

    public string? ChromiumChromeExecutablePath { get; set; }

    public int ChromiumStartTimeoutMilliseconds { get; set; } = 10000;

    public bool DomAnalyzerStartBrowserWhenEmpty { get; set; } = true;

    public DomAnalyzerBrowserPreference DomAnalyzerBrowserPreference { get; set; }
        = DomAnalyzerBrowserPreference.SystemDefault;

    public static string SettingsFilePath => AppSettingsStore.SettingsFilePath;

    public static AppSettings Load()
    {
        Current = AppSettingsStore.Load();
        return Current;
    }

    [InlineActionDyn(DisplayName = "Save Settings", ToolTip = "Save WinAutomator settings to the current user's application data folder.")]
    public void Save()
    {
        AppSettingsStore.Save(this);
    }
}

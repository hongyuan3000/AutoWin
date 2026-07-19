namespace WinAutomator.Api;

using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Text.Json;
using Microsoft.Win32;

public static class WinChromium
{
    private static readonly object CacheLock = new();
    private static readonly Dictionary<string, WeakReference<ChromiumBrowser>> Sessions = new(StringComparer.OrdinalIgnoreCase);
    private static ChromiumBrowser? currentEdge;
    private static ChromiumBrowser? currentChrome;

    public static ChromiumBrowser CurrentEdge => GetCurrent(ChromiumBrowserKind.Edge);

    public static ChromiumBrowser CurrentChrome => GetCurrent(ChromiumBrowserKind.Chrome);

    public static ChromiumBrowser StartEdge(
        string profileName = "Default",
        string initialUrl = "about:blank",
        bool reuse = true,
        int timeoutMilliseconds = 10000,
        string? executablePath = null)
        => Start(ChromiumBrowserKind.Edge, profileName, initialUrl, reuse, timeoutMilliseconds, executablePath);

    public static ChromiumBrowser StartChrome(
        string profileName = "Default",
        string initialUrl = "about:blank",
        bool reuse = true,
        int timeoutMilliseconds = 10000,
        string? executablePath = null)
        => Start(ChromiumBrowserKind.Chrome, profileName, initialUrl, reuse, timeoutMilliseconds, executablePath);

    public static ChromiumBrowser Start(
        ChromiumBrowserKind kind,
        string profileName = "Default",
        string initialUrl = "about:blank",
        bool reuse = true,
        int timeoutMilliseconds = 10000,
        string? executablePath = null)
    {
        string executable = executablePath ?? GetExecutablePath(kind)
            ?? throw new FileNotFoundException(kind + " is not installed in a recognized location.");
        string profileDirectory = GetManagedProfileDirectory(kind, profileName);
        string key = kind + "|" + profileDirectory;
        lock (CacheLock)
        {
            if (reuse
                && Sessions.TryGetValue(key, out WeakReference<ChromiumBrowser>? reference)
                && reference.TryGetTarget(out ChromiumBrowser? existing)
                && existing.IsConnected)
            {
                return existing;
            }
        }

        Directory.CreateDirectory(profileDirectory);
        string activePortFile = Path.Combine(profileDirectory, "DevToolsActivePort");
        string cachedPortFile = Path.Combine(profileDirectory, "WinAutomatorDevToolsPort");
        if (reuse)
        {
            ChromiumBrowser? attached = TryConnectManagedEndpoint(
                activePortFile,
                kind,
                timeoutMilliseconds,
                profileDirectory,
                executable)
                ?? TryConnectManagedEndpoint(
                    cachedPortFile,
                    kind,
                    timeoutMilliseconds,
                    profileDirectory,
                    executable);
            if (attached is not null)
            {
                TryWriteDevToolsPort(cachedPortFile, attached.Port);
                lock (CacheLock)
                {
                    Sessions[key] = new WeakReference<ChromiumBrowser>(attached);
                }
                return attached;
            }
        }

        TryDelete(activePortFile);
        ProcessStartInfo startInfo = new(executable) { UseShellExecute = false };
        startInfo.ArgumentList.Add("--remote-debugging-port=0");
        startInfo.ArgumentList.Add("--user-data-dir=" + profileDirectory);
        startInfo.ArgumentList.Add("--no-first-run");
        startInfo.ArgumentList.Add("--no-default-browser-check");
        startInfo.ArgumentList.Add(string.IsNullOrWhiteSpace(initialUrl) ? "about:blank" : initialUrl.Trim());
        Process process = Process.Start(startInfo)
            ?? throw new InvalidOperationException("Could not start " + kind + ".");

        try
        {
            int port = WaitForDevToolsPort(activePortFile, process, timeoutMilliseconds);
            ChromiumBrowser browser = ChromiumBrowser.Connect(
                "127.0.0.1",
                port,
                timeoutMilliseconds,
                kind,
                process,
                profileDirectory,
                executable);
            TryWriteDevToolsPort(cachedPortFile, port);
            lock (CacheLock)
            {
                Sessions[key] = new WeakReference<ChromiumBrowser>(browser);
            }
            return browser;
        }
        catch
        {
            try
            {
                if (!process.HasExited)
                {
                    process.Kill(entireProcessTree: true);
                }
            }
            catch (InvalidOperationException)
            {
            }
            process.Dispose();
            throw;
        }
    }

    public static ChromiumBrowser Connect(
        string host = "127.0.0.1",
        int port = 9222,
        int timeoutMilliseconds = 10000)
    {
        string key = "Connected|" + host + "|" + port;
        lock (CacheLock)
        {
            if (Sessions.TryGetValue(key, out WeakReference<ChromiumBrowser>? reference)
                && reference.TryGetTarget(out ChromiumBrowser? existing)
                && existing.IsConnected)
            {
                return existing;
            }
        }

        ChromiumBrowser browser = ChromiumBrowser.Connect(host, port, timeoutMilliseconds);
        lock (CacheLock)
        {
            Sessions[key] = new WeakReference<ChromiumBrowser>(browser);
        }
        return browser;
    }

    public static IReadOnlyList<ChromiumBrowser> GetConnectedBrowsers()
    {
        lock (CacheLock)
        {
            List<ChromiumBrowser> browsers = [];
            AddConnected(browsers, currentEdge);
            AddConnected(browsers, currentChrome);
            foreach (string key in Sessions.Keys.ToList())
            {
                if (!Sessions[key].TryGetTarget(out ChromiumBrowser? browser) || !browser.IsConnected)
                {
                    Sessions.Remove(key);
                    continue;
                }

                AddConnected(browsers, browser);
            }
            return browsers;
        }
    }

    public static bool IsEdgeInstalled() => GetEdgeExecutablePath() is not null;

    public static bool IsChromeInstalled() => GetChromeExecutablePath() is not null;

    public static ChromiumBrowserKind GetPreferredInstalledBrowser(
        DomAnalyzerBrowserPreference preference = DomAnalyzerBrowserPreference.SystemDefault,
        string? edgeExecutablePath = null,
        string? chromeExecutablePath = null)
    {
        ChromiumBrowserKind? kind = ChooseInstalledBrowserKind(
            preference,
            GetSystemDefaultHttpProgramId(),
            IsConfiguredBrowserAvailable(edgeExecutablePath) || IsEdgeInstalled(),
            IsConfiguredBrowserAvailable(chromeExecutablePath) || IsChromeInstalled());
        return kind ?? throw new FileNotFoundException(
            "DomAnalyzer requires Microsoft Edge or Google Chrome, but neither browser was found.");
    }

    public static string? GetEdgeExecutablePath() => FindExecutable(
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Microsoft", "Edge", "Application", "msedge.exe"),
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Microsoft", "Edge", "Application", "msedge.exe"));

    public static string? GetChromeExecutablePath() => FindExecutable(
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Google", "Chrome", "Application", "chrome.exe"),
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Google", "Chrome", "Application", "chrome.exe"),
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Google", "Chrome", "Application", "chrome.exe"));

    public static string GetManagedProfileDirectory(ChromiumBrowserKind kind, string profileName = "Default")
    {
        string safeName = string.Concat((profileName ?? "Default").Trim().Select(character =>
            Path.GetInvalidFileNameChars().Contains(character) ? '_' : character));
        if (string.IsNullOrWhiteSpace(safeName))
        {
            safeName = "Default";
        }
        if (safeName is "." or "..")
        {
            safeName = "Default";
        }
        return Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "WinAutomator",
            "ChromiumProfiles",
            kind.ToString(),
            safeName);
    }

    private static string? GetExecutablePath(ChromiumBrowserKind kind)
        => kind == ChromiumBrowserKind.Edge ? GetEdgeExecutablePath() : GetChromeExecutablePath();

    private static bool IsConfiguredBrowserAvailable(string? executablePath)
    {
        if (string.IsNullOrWhiteSpace(executablePath))
        {
            return false;
        }
        try
        {
            return File.Exists(Environment.ExpandEnvironmentVariables(executablePath.Trim()));
        }
        catch (Exception)
        {
            return false;
        }
    }

    internal static ChromiumBrowserKind? ChooseInstalledBrowserKind(
        DomAnalyzerBrowserPreference preference,
        string? systemDefaultProgramId,
        bool edgeInstalled,
        bool chromeInstalled)
    {
        if (preference == DomAnalyzerBrowserPreference.Edge && edgeInstalled)
        {
            return ChromiumBrowserKind.Edge;
        }
        if (preference == DomAnalyzerBrowserPreference.Chrome && chromeInstalled)
        {
            return ChromiumBrowserKind.Chrome;
        }
        if (preference == DomAnalyzerBrowserPreference.SystemDefault)
        {
            if (systemDefaultProgramId?.Contains("MSEdge", StringComparison.OrdinalIgnoreCase) == true
                && edgeInstalled)
            {
                return ChromiumBrowserKind.Edge;
            }
            if (systemDefaultProgramId?.Contains("Chrome", StringComparison.OrdinalIgnoreCase) == true
                && chromeInstalled)
            {
                return ChromiumBrowserKind.Chrome;
            }
        }
        return edgeInstalled
            ? ChromiumBrowserKind.Edge
            : chromeInstalled
                ? ChromiumBrowserKind.Chrome
                : null;
    }

    private static string? GetSystemDefaultHttpProgramId()
    {
        try
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(
                @"Software\Microsoft\Windows\Shell\Associations\UrlAssociations\http\UserChoice");
            return key?.GetValue("ProgId") as string;
        }
        catch (Exception)
        {
            return null;
        }
    }

    private static ChromiumBrowser GetCurrent(ChromiumBrowserKind kind)
    {
        lock (CacheLock)
        {
            ChromiumBrowser? current = kind == ChromiumBrowserKind.Edge ? currentEdge : currentChrome;
            if (current?.IsConnected == true)
            {
                return current;
            }

            current?.Dispose();
            AppSettings settings = AppSettings.Current;
            ChromiumBrowser browser = kind == ChromiumBrowserKind.Edge
                ? StartEdge(
                    settings.ChromiumEdgeProfileName,
                    settings.ChromiumEdgeInitialUrl,
                    reuse: true,
                    settings.ChromiumStartTimeoutMilliseconds,
                    settings.ChromiumEdgeExecutablePath)
                : StartChrome(
                    settings.ChromiumChromeProfileName,
                    settings.ChromiumChromeInitialUrl,
                    reuse: true,
                    settings.ChromiumStartTimeoutMilliseconds,
                    settings.ChromiumChromeExecutablePath);
            if (kind == ChromiumBrowserKind.Edge)
            {
                currentEdge = browser;
            }
            else
            {
                currentChrome = browser;
            }
            return browser;
        }
    }

    private static void AddConnected(List<ChromiumBrowser> browsers, ChromiumBrowser? browser)
    {
        if (browser?.IsConnected == true && !browsers.Contains(browser))
        {
            browsers.Add(browser);
        }
    }

    private static int WaitForDevToolsPort(string path, Process process, int timeoutMilliseconds)
    {
        DateTime deadline = DateTime.UtcNow.AddMilliseconds(Math.Max(1, timeoutMilliseconds));
        do
        {
            if (TryReadDevToolsPort(path, out int port))
            {
                return port;
            }

            if (process.HasExited)
            {
                throw new InvalidOperationException(
                    "Chromium exited before its DevTools endpoint became available. "
                    + "The managed profile may already be open in a browser whose endpoint file is missing.");
            }
            Thread.Sleep(50);
        }
        while (DateTime.UtcNow < deadline);

        throw new TimeoutException("Timed out waiting for the Chromium DevTools endpoint.");
    }

    private static ChromiumBrowser? TryConnectManagedEndpoint(
        string activePortFile,
        ChromiumBrowserKind kind,
        int timeoutMilliseconds,
        string profileDirectory,
        string executablePath)
    {
        if (!TryReadDevToolsPort(activePortFile, out int port))
        {
            return null;
        }

        try
        {
            return ChromiumBrowser.Connect(
                "127.0.0.1",
                port,
                Math.Clamp(timeoutMilliseconds, 250, 3000),
                kind,
                ownedProcess: null,
                profileDirectory,
                executablePath);
        }
        catch (Exception ex) when (ex is HttpRequestException
            or IOException
            or InvalidOperationException
            or OperationCanceledException
            or TimeoutException)
        {
            return null;
        }
    }

    private static bool TryReadDevToolsPort(string path, out int port)
    {
        port = 0;
        try
        {
            string? firstLine = File.Exists(path) ? File.ReadLines(path).FirstOrDefault() : null;
            return int.TryParse(firstLine, out port) && port > 0;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private static void TryWriteDevToolsPort(string path, int port)
    {
        try
        {
            File.WriteAllText(path, port.ToString(System.Globalization.CultureInfo.InvariantCulture));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
    }

    private static string? FindExecutable(params string[] paths)
        => paths.FirstOrDefault(File.Exists);

    private static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (IOException)
        {
        }
    }
}

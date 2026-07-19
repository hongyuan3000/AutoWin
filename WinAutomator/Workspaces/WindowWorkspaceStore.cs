namespace WinAutomator;

using System.IO;
using System.Text.Json;

public static class WindowWorkspaceStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    public static string WorkspacesFilePath =>
        Path.Combine(AppSettingsStore.SettingsDirectory, "window-workspaces.json");

    public static WindowWorkspaceManager Load()
        => LoadFrom(WorkspacesFilePath, new WindowsWindowWorkspaceRuntime(), Save);

    public static void Save(WindowWorkspaceManager manager)
        => SaveTo(manager, WorkspacesFilePath);

    internal static WindowWorkspaceManager LoadFrom(
        string path,
        IWindowWorkspaceRuntime runtime,
        Action<WindowWorkspaceManager>? persist = null)
    {
        try
        {
            if (!File.Exists(path))
            {
                return new WindowWorkspaceManager(runtime, persist);
            }
            WindowWorkspaceDocument? document = JsonSerializer.Deserialize<WindowWorkspaceDocument>(
                File.ReadAllText(path),
                JsonOptions);
            WindowWorkspaceManager manager = new(runtime, persist)
            {
                Workspaces = document?.Workspaces ?? []
            };
            manager.NormalizeAndAttach();
            return manager;
        }
        catch (Exception)
        {
            return new WindowWorkspaceManager(runtime, persist);
        }
    }

    internal static void SaveTo(WindowWorkspaceManager manager, string path)
    {
        ArgumentNullException.ThrowIfNull(manager);
        manager.NormalizeAndAttach();
        string? directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }
        WindowWorkspaceDocument document = new()
        {
            Workspaces = manager.Workspaces
        };
        File.WriteAllText(path, JsonSerializer.Serialize(document, JsonOptions));
    }

    private sealed class WindowWorkspaceDocument
    {
        public int Version { get; set; } = 1;

        public List<WindowWorkspace> Workspaces { get; set; } = [];
    }
}

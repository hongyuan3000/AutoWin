namespace WinAutomator.Api;

using System.Windows;
using WinAutomator.UI;

public static class WinWorkspace
{
    public static IReadOnlyList<string> GetNames()
        => WindowWorkspaceStore.Load().Workspaces.Select(workspace => workspace.Name).ToList();

    public static WindowWorkspaceOperationResult Apply(string workspaceName)
    {
        WindowWorkspaceManager manager = WindowWorkspaceStore.Load();
        WindowWorkspace? workspace = manager.FindWorkspace(workspaceName);
        return workspace is null
            ? Failed("Workspace '" + workspaceName + "' was not found.")
            : workspace.RestoreAllWindows();
    }

    public static WindowWorkspaceOperationResult SelectAndApply()
        => OnUiThread(() =>
        {
            WindowWorkspaceManager manager = WindowWorkspaceStore.Load();
            if (manager.Workspaces.Count == 0)
            {
                return Failed("No window workspaces have been saved.");
            }
            WindowWorkspaceSelectionWindow selector = new(manager.Workspaces)
            {
                Owner = ActiveWindow()
            };
            return selector.ShowDialog() == true && selector.SelectedWorkspace is { } workspace
                ? workspace.RestoreAllWindows()
                : Failed("Workspace selection canceled.");
        });

    public static void ShowManager()
        => OnUiThread(() =>
        {
            WindowWorkspaceManagerWindow window = new(WindowWorkspaceStore.Load())
            {
                Owner = ActiveWindow()
            };
            window.Show();
            return true;
        });

    private static Window? ActiveWindow()
        => Application.Current?.Windows
            .OfType<Window>()
            .FirstOrDefault(window => window.IsActive);

    private static T OnUiThread<T>(Func<T> action)
    {
        ArgumentNullException.ThrowIfNull(action);
        if (Application.Current?.Dispatcher is not { } dispatcher || dispatcher.CheckAccess())
        {
            return action();
        }
        return dispatcher.Invoke(action);
    }

    private static WindowWorkspaceOperationResult Failed(string message)
        => new()
        {
            Operation = "Apply workspace",
            Succeeded = false,
            Message = message
        };
}

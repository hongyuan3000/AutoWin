namespace WinAutomator.UI;

using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

public partial class WindowWorkspaceSelectionWindow : Window
{
    private readonly IReadOnlyList<WorkspaceChoice> choices;

    public WindowWorkspaceSelectionWindow(IReadOnlyList<WindowWorkspace> workspaces)
    {
        InitializeComponent();
        this.choices = workspaces
            .Select((workspace, index) => new WorkspaceChoice(
                workspace,
                GetShortcut(index),
                workspace.Windows.Count + " window(s)"))
            .ToList();
        this.choiceList.ItemsSource = this.choices;
        if (this.choices.Count > 0)
        {
            this.choiceList.SelectedIndex = 0;
        }
    }

    public WindowWorkspace? SelectedWorkspace { get; private set; }

    private void Workspace_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is not WorkspaceChoice choice)
        {
            return;
        }
        Select(choice);
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && this.choiceList.SelectedItem is WorkspaceChoice selected)
        {
            e.Handled = true;
            Select(selected);
            return;
        }
        if (Keyboard.Modifiers != ModifierKeys.None)
        {
            return;
        }
        int index = GetShortcutIndex(e.Key);
        if (index < 0 || index >= this.choices.Count)
        {
            return;
        }
        e.Handled = true;
        Select(this.choices[index]);
    }

    private void Select(WorkspaceChoice choice)
    {
        this.SelectedWorkspace = choice.Workspace;
        this.DialogResult = true;
    }

    private static string GetShortcut(int index)
    {
        if (index < 9)
        {
            return (index + 1).ToString();
        }
        if (index == 9)
        {
            return "0";
        }
        int letter = index - 10;
        return letter is >= 0 and < 26 ? ((char)('A' + letter)).ToString() : "";
    }

    private static int GetShortcutIndex(Key key)
    {
        if (key is >= Key.D1 and <= Key.D9)
        {
            return key - Key.D1;
        }
        if (key is >= Key.NumPad1 and <= Key.NumPad9)
        {
            return key - Key.NumPad1;
        }
        if (key is Key.D0 or Key.NumPad0)
        {
            return 9;
        }
        return key is >= Key.A and <= Key.Z ? 10 + key - Key.A : -1;
    }

    private sealed record WorkspaceChoice(
        WindowWorkspace Workspace,
        string Shortcut,
        string WindowSummary);
}

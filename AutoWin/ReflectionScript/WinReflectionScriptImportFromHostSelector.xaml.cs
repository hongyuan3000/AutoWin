using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Input;

namespace AutoWin.ReflectionScript;

public partial class WinReflectionScriptImportFromHostSelector : Window
{
    public WinReflectionScriptImportFromHostSelector(IEnumerable<ReflectionScriptExtensionMemberMeta> members)
    {
        InitializeComponent();
        this.Members = (members ?? [])
            .OrderBy(member => member.LocalName, System.StringComparer.OrdinalIgnoreCase)
            .ToArray();
        this.DataContext = this;
        this.gridMembers.SelectedIndex = this.Members.Length > 0 ? 0 : -1;
    }

    public ReflectionScriptExtensionMemberMeta[] Members { get; }

    public ReflectionScriptExtensionMemberMeta SelectedMember => this.gridMembers.SelectedItem as ReflectionScriptExtensionMemberMeta;

    private void bttnPreview_Click(object sender, RoutedEventArgs e)
    {
        ConfirmSelection();
    }

    private void gridMembers_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        ConfirmSelection();
    }

    private void ConfirmSelection()
    {
        if (this.SelectedMember is null)
        {
            MessageBox.Show(this, "Select a ReflectionScript EM to preview.", this.Title, MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        this.DialogResult = true;
    }
}

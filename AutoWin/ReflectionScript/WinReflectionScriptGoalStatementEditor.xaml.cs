using System;
using System.Windows;
using AutoWin.DynType;

namespace AutoWin.ReflectionScript;

public partial class WinReflectionScriptGoalStatementEditor : Window
{
    private readonly DynHost host;
    private readonly ReflectionScriptGoalStatementService goalStatementService;
    private readonly ReflectionScriptGoalStatementInfo initialGoal;

    public WinReflectionScriptGoalStatementEditor(
        DynHost host,
        ReflectionScriptGoalStatementService goalStatementService = null)
    {
        InitializeComponent();
        this.host = host ?? throw new ArgumentNullException(nameof(host));
        this.goalStatementService = goalStatementService ?? new ReflectionScriptGoalStatementService();
        this.initialGoal = this.goalStatementService.GetDefaultGoalStatement(this.host);
        this.txtGoal.Text = this.initialGoal.Text ?? "";
        this.blockGoalTarget.Text = "Root goal EM: " + this.initialGoal.Name
            + " | root: " + FormatTypeName(this.host.RootHost?.DataType);
    }

    public ReflectionScriptGoalStatementInfo SavedGoal { get; private set; }

    private void bttnSave_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            this.SavedGoal = this.goalStatementService.SaveGoalStatement(
                this.host,
                this.txtGoal.Text,
                this.initialGoal.IsEditableAttachedValue ? this.initialGoal.Key : null);
            this.DialogResult = true;
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, this.Title, MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private static string FormatTypeName(Type type)
    {
        return type?.FullName ?? "null";
    }
}

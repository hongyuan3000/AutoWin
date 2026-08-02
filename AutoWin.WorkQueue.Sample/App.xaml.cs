namespace AutoWin.WorkQueue.Sample;

using System.Windows;
using AutoWin.Display;
using AutoWin.DynType;
using AutoWin.ReflectionScript;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        WorkQueue queue = new();
        DynHost host = ObjectRootHostFactory.Create(
            new ObjectRootSpec(queue, "Work Queue")
            {
                DisplaySettings = new DisplaySettings
                {
                    AutoExpandLevel = 2,
                    List_ShowItemDetails = true
                }
            });

        host.AddExtensionMember(
            DynHost.CurrentHostExtensionPath,
            new ReflectionScriptDynMethod(
                "DescribeQueue",
                typeof(WorkQueue),
                typeof(string),
                [],
                "return \"Items: \" + this.Items.Count + \"; last: \" + this.LastDecision"));

        WinTreeDisplayer window = TreeWindowFactory.CreateForHost(host, null);
        window.Title = "AutoWin Work Queue Sample";
        this.MainWindow = window;
        window.Show();
    }
}

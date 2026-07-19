using AutoWin.DynType;
using System;

namespace AutoWin.Display;

/// <summary>
/// Interaction logic for BoolDisplayer.xaml
/// </summary>
public partial class BoolDisplayer : ContentDisplayer
{
    private bool skipSelection;
    public BoolDisplayer()
    {
        InitializeComponent();
    }
    private void chkBool_Checked(System.Object sender, System.Windows.RoutedEventArgs e)
    {
        if (this.skipSelection)
            return;
        DynHost host1 = this.MyFrame.Host;
        if (host1 != null)
        {
            SetHostDataAndRefreshCollection(host1, this.chkBool.IsChecked);
        }
    }

    public override void Display()
    {
        DynHost host1 = this.MyFrame.Host;
        if (host1 == null)
            return;
        this.skipSelection = true;
        if (host1.DefType == typeof(bool?))
        {
            this.chkBool.IsThreeState = true;
        }
        if (host1.DefDp.canRead)
            this.chkBool.IsChecked = (bool?)host1.Data;
        else
            this.chkBool.IsChecked = null;
        if (host1.DefDp.canWrite == false)
            this.chkBool.IsEnabled = false;
        else
            this.chkBool.IsEnabled = true;
        this.skipSelection = false;
    }
}

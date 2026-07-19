using AutoWin.DynType;
using System;
using System.Windows.Controls;

namespace AutoWin.Display;

/// <summary>
/// Interaction logic for EnumDisplayer.xaml
/// </summary>
public partial class EnumDisplayer : ContentDisplayer
{
    public EnumDisplayer()
    {
        InitializeComponent();
    }

    private bool skipSelection;
    private void comboEnum_SelectionChanged(System.Object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (this.skipSelection)
            return;
        if (this.comboEnum.SelectedIndex < 0)
            return;
        DynHost host1 = this.MyFrame.Host;
        if (host1 == null)
            return;
        string name = ((ComboBoxItem)this.comboEnum.SelectedItem).Content.ToString();
        Enum value = (Enum)Enum.Parse(host1.DataType, name);
        SetHostDataAndRefreshCollection(host1, value);
    }

    public override void Display()
    {
        this.skipSelection = true;
        DynHost host1 = this.MyFrame.Host;
        if (host1 == null)
            return;
        this.comboEnum.Items.Clear();
        foreach (string Name in Enum.GetNames(host1.DataType))
        {
            dynamic value = Enum.Parse(host1.Data.GetType(), Name);
            if (host1.DefDp.canRead && (value == (dynamic)host1.Data))
                this.comboEnum.Items.Add(new ComboBoxItem() { Content = Name, IsSelected = true });
            else
                this.comboEnum.Items.Add(new ComboBoxItem() { Content = Name, IsSelected = false });
        }
        if (host1.DefDp.canWrite == false)
            this.comboEnum.IsEnabled = false;
        else
            this.comboEnum.IsEnabled = true;
        this.skipSelection = false;
    }
}

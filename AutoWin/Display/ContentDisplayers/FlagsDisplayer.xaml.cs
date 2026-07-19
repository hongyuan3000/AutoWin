using AutoWin.DynType;
using Microsoft.VisualBasic;
using System;
using System.Collections.Generic;
using System.Windows.Controls;

namespace AutoWin.Display;

/// <summary>
/// Interaction logic for FlagsDisplayer.xaml
/// </summary>
public partial class FlagsDisplayer : ContentDisplayer
{
    public FlagsDisplayer()
    {
        InitializeComponent();
    }

    private bool skipSelection;
    private void lboxFlag_SelectionChanged(System.Object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (skipSelection)
            return;
        DynHost host1 = this.MyFrame.Host;
        if (host1 == null)
            return;
        Type enumType = host1.DataType;
        //Enum value1 =(Enum) Enum.Parse(host1.DataType, "5");
        //Enum value2 = (Enum)Enum.Parse(host1.DataType, "5");
        Type underlyingType = Enum.GetUnderlyingType(enumType);
        dynamic value = Convert.ChangeType(0, underlyingType);
        foreach (ListBoxItem lbi in this.lboxFlag.SelectedItems)
        {
            dynamic value1 = Enum.Parse(host1.DataType, (string)lbi.Content);
            value1 = Convert.ChangeType(value1, underlyingType);
            value |= value1;
        }
        SetHostDataAndRefreshCollection(host1, Microsoft.VisualBasic.Conversion.CTypeDynamic(value, enumType));
        //host1.Data = Convert.ChangeType(value, enumType);
    }
    public override void Display()
    {
        this.skipSelection = true;
        List<string> alist = new List<string>();
        this.lboxFlag.Items.Clear();
        DynHost host1 = this.MyFrame.Host;
        if (host1 == null)
            return;
        foreach (string Name in Enum.GetNames(host1.DataType))
        {
            if (host1.DefDp.canRead && ((dynamic)Enum.Parse(host1.DataType, Name) & (dynamic)host1.Data) != 0)
            {
                this.lboxFlag.Items.Add(new ListBoxItem() { Content = Name, IsSelected = true });
                alist.Add(Name);
            }
            else
                this.lboxFlag.Items.Add(new ListBoxItem() { Content = Name, IsSelected = false });
        }
        this.lboxFlag.IsEnabled = host1.DefDp?.canWrite ?? true;
        this.skipSelection = false;
    }
    public override string GetStringRepresentation()
    {
        List<string> alist = new List<string>();
        DynHost host1 = this.MyFrame.Host;
        foreach (string Name in Enum.GetNames(host1.DataType))
        {
            if (host1.DefDp.canRead && ((dynamic)Enum.Parse(host1.DataType, Name) & (dynamic)host1.Data) != 0)
                alist.Add(Name);
        }
        return Strings.Join(alist.ToArray(), ",");
    }
}

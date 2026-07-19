using AutoWin.ExtensionMethods;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Xml.Linq;

namespace AutoWin;
/// <summary>
/// Interaction logic for WinObjectMapper.xaml
/// </summary>
public partial class WinObjectMapper : Window
{
    public IEnumerable originals1;
    public IEnumerable originals2;
    public IList Items1;
    public IList Items2;
    public List<(object, object)> Mapped = new();

    public WinObjectMapper(IEnumerable items1, IEnumerable items2, string name1 = null, string name2 = null, bool allowOneToMany = false )
    {
        InitializeComponent();
        this.chkAllowOneToMany.IsChecked = allowOneToMany;
        this.originals1 = items1;
        this.originals2 = items2;
        this.Items1 = this.originals1.ToListOfSharedBaseType();
        this.Items2 = this.originals2.ToListOfSharedBaseType();
        this.ldItems1.DisplaySettings.FallbackMemberName = name1 ?? "List of " + this.Items1.GetType().GetGenericArguments()[0].Name;
        this.ldItems2.DisplaySettings.FallbackMemberName = name2 ?? "List of " + this.Items2.GetType().GetGenericArguments()[0].Name;

        this.ldItems1.Items = Items1;
        this.ldItems2.Items = Items2;

        this.ldItems1.MyListDisplayer.DisplaySettings = new() { List_ShowItemDetails = false };
        this.ldItems1.MyListDisplayer.DisplaySettings.ApplySettings();
        this.ldItems2.MyListDisplayer.DisplaySettings = new() { List_ShowItemDetails = false };
        this.ldItems2.MyListDisplayer.DisplaySettings.ApplySettings();
        this.ldMapped.DisplaySettings.FallbackMemberName = "Mapping";
        this.ldMapped.Items = this.Mapped;
        this.ldMapped.MyListDisplayer.ShowDetail = false;

        this.bttnMapSame_Click(null, null);
    }

    private void bttnAddMapping_Click(object sender, RoutedEventArgs e)
    {
        object item1 = this.ldItems1.SelectedItem;
        if (item1 == null) { return; }
        object item2 = this.ldItems2.SelectedItem;
        if (item2 == null) { return; }
        if (this.chkAllowOneToMany.IsChecked==true)
        {
            HashSet<(object, object)> distinctMapped = new(this.Mapped);
            if (distinctMapped.Add((item1, item2)))
            {
                this.Mapped.Add((item1, item2));
                this.ldMapped.Display();
            }
        }
        else
        {
            this.Items1.Remove(item1);
            this.Items2.Remove(item2);
            this.Mapped.Add((item1, item2));
            this.ldItems1.Display();
            this.ldItems2.Display();
            this.ldMapped.Display();
        }
    }

    private void bttnMapSame_Click(object sender, RoutedEventArgs e)
    {
        if (this.chkAllowOneToMany.IsChecked == true)
        {
            HashSet<(object, object)> distinctMapped = new(this.Mapped);
            foreach (var item1 in this.Items1)
            {
                foreach (var item2 in this.Items2)
                {
                    if (object.Equals(item1, item2) && distinctMapped.Add((item1,item2)))
                    {
                        this.Mapped.Add((item1, item2));
                        break;
                    }
                }
            }
            this.ldItems1.Display();
            this.ldItems1.EditorMode = true;
            this.ldItems2.Display();
            this.ldItems2.EditorMode = true;
            this.ldMapped.Display();
            this.ldMapped.EditorMode = true;
        }
        else
        {
            foreach (var item1 in this.Items1)
            {
                foreach (var item2 in this.Items2)
                {
                    if (object.Equals(item1, item2))
                    {
                        this.Mapped.Add((item1, item2));
                        break;
                    }
                }
            }
            this.Items1.AwRemoveAll(a => this.Mapped.Exists(t => object.Equals(t.Item1, a)));
            this.Items2.AwRemoveAll(b => this.Mapped.Exists(t => object.Equals(t.Item2, b)));
            this.ldItems1.Display();
            this.ldItems1.EditorMode = true;
            this.ldItems2.Display();
            this.ldItems2.EditorMode = true;
            this.ldMapped.Display();
            this.ldMapped.EditorMode = true;
        }
    }

    private void bttnReset_Click(object sender, RoutedEventArgs e)
    {
        this.Items1 = this.originals1.ToListOfSharedBaseType();
        this.Items2 = this.originals2.ToListOfSharedBaseType();
        this.ldItems1.Items = Items1;
        this.ldItems2.Items = Items2;
        this.Mapped = new();
        this.ldMapped.Items = this.Mapped;
    }

    private void bttnCancel_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            this.DialogResult = false;
        }
        catch (Exception)
        {
            this.Close();
        }
        
    }

    private void bttnOk_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            this.DialogResult = true;
        }
        catch (Exception)
        {
            this.Close();
        }
    }
}

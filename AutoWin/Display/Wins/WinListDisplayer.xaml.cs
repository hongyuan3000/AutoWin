using AutoWin.DynType;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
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

namespace AutoWin.Display;

/// <summary>
/// Interaction logic for WinListDisplayer.xaml
/// </summary>
public partial class WinListDisplayer : Window
{
    public string ButtonClicked;
    public bool ShowButtons
    {
        get => this.borderButtons.Visibility == Visibility.Visible;
        set => this.borderButtons.Visibility = value ? Visibility.Visible : Visibility.Collapsed;
    }
    public WinListDisplayer(IList list, string prompt = null, string title = null, string hostName = null, params string[] buttonTexts)
    {
        InitializeComponent();
        this.frame.Host = new DynHost(list, list.GetType());
        this.frame.Display();
        if (prompt is not null || buttonTexts.Length > 0)
        {
            this.blockPrompt.Visibility = prompt is null ? Visibility.Collapsed : Visibility.Visible;
            this.borderButtons.Visibility = Visibility.Visible;
            this.blockPrompt.Text = prompt;
            if (buttonTexts.Length > 0)
            {
                for (int i = 0; i < buttonTexts.Length; i++)
                {
                    AddDialogActionButton(buttonTexts[i], isDefault: i == 0);
                }
            }
            else
            {
                AddDialogActionButton("Ok", isDefault: true);
            }

        }
        if (title is not null)
        {
            this.Title = title;
        }
        this.frame.EditorMode = true;
        if (hostName is not null)
        {
            this.frame.blockMemberName.Text = hostName;
        }
    }

    public ListDisplayer ListDisplayer => (ListDisplayer)this.frame.Editor;

    public IList List => (IList)this.frame.Host.Data;
    public object SelectedItem => ((this.frame.Editor as ListDisplayer).dgItems.SelectedItem as DynHost)?.Data;

    internal bool IsPromptVisible => this.blockPrompt.Visibility == Visibility.Visible;

    internal string[] DialogButtonTexts => this.dockButtons.Children
        .OfType<Button>()
        .Select(button => button.Content?.ToString())
        .ToArray();

    internal string DefaultDialogButtonText => this.dockButtons.Children
        .OfType<Button>()
        .FirstOrDefault(button => button.IsDefault)
        ?.Content
        ?.ToString();

    public void SelectAllItems()
    {
        this.ListDisplayer.dgItems.SelectAll();
    }

    public void SelectFirstItem()
    {
        if (this.ListDisplayer.dgItems.Items.Count > 0)
        {
            this.ListDisplayer.dgItems.SelectedIndex = 0;
        }
    }

    public List<object> SelectedItems
    {
        get
        {
            List<object> list1 = new();
            foreach (var item in (this.frame.Editor as ListDisplayer).dgItems.SelectedItems)
            {
                list1.Add(((DynHost)item).Data);
            }
            return list1;
        }
    }

    private void AddDialogActionButton(string buttonText, bool isDefault)
    {
        Button button = new()
        {
            Content = buttonText,
            MinWidth = 80,
            IsDefault = isDefault
        };
        button.Click += this.bttnOk_Click;
        int cancelIndex = this.dockButtons.Children.IndexOf(this.bttnCancel);
        this.dockButtons.Children.Insert(cancelIndex < 0 ? this.dockButtons.Children.Count : cancelIndex, button);
    }


    private void bttnOk_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Button button = (Button)sender;
            this.ButtonClicked = button.Content.ToString();
            this.DialogResult = true;
        }
        catch (Exception)
        {
        }

        this.Close();
    }

    private void bttnCancel_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            this.ButtonClicked = "Cancel";
            this.DialogResult = false;
        }
        catch (Exception)
        {
        }
        this.Close();
    }

}

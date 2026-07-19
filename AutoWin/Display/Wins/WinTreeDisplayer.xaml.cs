using System;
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

namespace AutoWin.Display;

/// <summary>
/// Interaction logic for WinTreeDisplayer.xaml
/// </summary>
public partial class WinTreeDisplayer : Window
{
    public string Reply;
    public string ButtonClicked => this.Reply;
    public Dictionary<string, Action<object>> ButtonActions = new();
    public TreeDisplayer MainDisplayer => this.treeMain;
    public bool ShowButtons
    {
        get => this.borderButtons.Visibility == Visibility.Visible;
        set => this.borderButtons.Visibility = value ? Visibility.Visible : Visibility.Collapsed;
    }

    public WinTreeDisplayer(params object[] roots)
    {
        InitializeComponent();
        foreach (object root1 in roots)
        {
            this.treeMain.Nodes.AddRootData(root1);
        }
    }
    //public WinTreeDisplayer()
    //{
    //    InitializeComponent();
    //}
    public WinTreeDisplayer(object[] roots, string[] buttonTexts)
    {
        InitializeComponent();
        foreach (object root1 in roots)
        {
            this.treeMain.Nodes.AddRootData(root1);
        }
        this.AddButtons(buttonTexts);
    }

    public void AddNamedRoots(params ObjectRootSpec[] namedRoots)
    {
        foreach (var nr in namedRoots)
        {
            this.treeMain.Nodes.AddRootHost(ObjectRootHostFactory.Create(nr));
        }
    }

    public void AddButtonActions((string buttonText, Action<object> buttonAction)[] ActionButtonTexts)
    {
        foreach (var ab in ActionButtonTexts)
        {
            this.ButtonActions.Add(ab.buttonText, ab.buttonAction);
            AddFooterButton(ab.buttonText, isDefault: this.stackButtons.Children.Count == 0);
        }
        this.ShowButtons = this.stackButtons.Children.Count > 0;
    }


    private void stackButtons_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button bttn1)
        {
            return;
        }

        this.Reply = bttn1.Content?.ToString();
        if (this.ButtonActions.ContainsKey(this.Reply))
        {
            var action=this.ButtonActions[this.Reply];
            if (action != null)
            {
                try
                {
                    this.ButtonActions[this.Reply].Invoke(this.treeMain.Nodes[0].Host.Data);
                }
                catch (Exception)
                {

                }
            } 
        } else
        {
            this.DialogResult = true;
        }
    }

    public void AddButtons(string[] buttonTexts)
    {
        if (buttonTexts == null || buttonTexts.Length == 0) { return; }
        for (int i = 0; i < buttonTexts.Length; i++)
        {
            AddFooterButton(buttonTexts[i], isDefault: i == 0);
        }

        this.ShowButtons = true;
    }

    private void AddFooterButton(string buttonText, bool isDefault)
    {
        Button button = new()
        {
            Content = buttonText,
            MinWidth = 80,
            IsDefault = isDefault
        };
        button.Click += stackButtons_Click;
        this.stackButtons.Children.Add(button);
    }

    internal string[] DialogButtonTexts => this.stackButtons.Children
        .OfType<Button>()
        .Select(button => button.Content?.ToString())
        .ToArray();

    internal string DefaultDialogButtonText => this.stackButtons.Children
        .OfType<Button>()
        .FirstOrDefault(button => button.IsDefault)
        ?.Content
        ?.ToString();

}

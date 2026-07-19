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
/// Interaction logic for WinMsgBox.xaml
/// </summary>
public partial class WinMsgBox : Window
{
    public string Reply = "";
    public WinMsgBox(string prompt, params string[] buttonTexts)
    {
        InitializeComponent();
        this.txtMessage.Text = prompt;
        string[] effectiveButtonTexts = buttonTexts.Length == 0 ? ["Ok"] : buttonTexts;
        for (int i = 0; i < effectiveButtonTexts.Length; i++)
        {
            Button bttn1 = new()
            {
                Content = effectiveButtonTexts[i],
                IsDefault = i == 0
            };
            this.stackButtons.Children.Add(bttn1);
        }
    }

    private void stackButtons_Click(object sender, RoutedEventArgs e)
    {
        if (e.OriginalSource is not Button bttn1)
        {
            return;
        }

        this.Reply = bttn1.Content?.ToString();
        this.DialogResult = true;
    }

    private void Window_Loaded(object sender, RoutedEventArgs e)
    {
        if (this.stackButtons.Children.OfType<Button>().FirstOrDefault(button => button.IsDefault) is Button defaultButton)
        {
            defaultButton.Focus();
        }
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape)
        {
            return;
        }

        this.DialogResult = false;
        e.Handled = true;
    }

    internal int ButtonCount => this.stackButtons.Children.OfType<Button>().Count();

    internal string[] ButtonTexts => this.stackButtons.Children
        .OfType<Button>()
        .Select(button => button.Content?.ToString())
        .ToArray();

    internal string DefaultButtonText => this.stackButtons.Children
        .OfType<Button>()
        .FirstOrDefault(button => button.IsDefault)
        ?.Content
        ?.ToString();

    internal double MessageMaxHeight => this.txtMessage.MaxHeight;

}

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
using System.Windows.Threading;

namespace AutoWin.Display;

/// <summary>
/// Interaction logic for WinInputBox.xaml
/// </summary>
public partial class WinInputBox : Window
{

    private const double SingleLineInputHeight = 34;
    private const double MultiLineInputMinHeight = 120;
    private double rememberedMultiLineHeight;
    private double rememberedMultiLineWidth;
    private bool skip = false;
    public WinInputBox(string prompt, string input, string tips, bool multipleLine, params string[] choices)
    {
        // This call is required by the designer.
        this.InitializeComponent();
        RememberMultiLineWindowSize();
        this.prompt = prompt;
        this.input = input;
        this.tips = tips;
        this.multipleLine = multipleLine;
        foreach (string choice in choices)
        {
            RadioButton rb1 = new()
            {
                Content = choice,
                Style = TryFindResource("AutoWinChoiceRadioButtonStyle") as Style
            };
            if (choice==input) rb1.IsChecked = true;
            rb1.Checked += RadioButton_Checked;
            this.stackChoices.Children.Add(rb1);
        }
        this.stackChoices.Visibility = choices.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        if (multipleLine)
        {
            this.skip = true;
            this.chkMultipleLine.IsChecked = true;
            this.skip = false;
        }
    }

    public string input
    {
        get
        {
            return this.txtInput.Text;
        }

        set
        {
            this.txtInput.Text = value;
        }
    }

    public bool multipleLine
    {
        get
        {
            return this.txtInput.AcceptsReturn;
        }

        set
        {
            {
                var withBlock = this.txtInput;
                if (value)
                {
                    withBlock.AcceptsReturn = true;
                    withBlock.AcceptsTab = true;
                    withBlock.TextWrapping = TextWrapping.Wrap;
                    withBlock.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
                    withBlock.VerticalContentAlignment = VerticalAlignment.Top;
                    withBlock.MinHeight = MultiLineInputMinHeight;
                    withBlock.Height = double.NaN;
                    this.SizeToContent = SizeToContent.Manual;
                    RestoreMultiLineWindowSize();
                    this.chkMultipleLine.Content = "Multiple line (ctrl + enter)";
                }
                else
                {
                    if (this.multipleLine)
                    {
                        RememberMultiLineWindowSize();
                    }

                    withBlock.AcceptsReturn = false;
                    withBlock.AcceptsTab = false;
                    withBlock.TextWrapping = TextWrapping.NoWrap;
                    withBlock.VerticalScrollBarVisibility = ScrollBarVisibility.Hidden;
                    withBlock.VerticalContentAlignment = VerticalAlignment.Center;
                    withBlock.MinHeight = SingleLineInputHeight;
                    withBlock.Height = SingleLineInputHeight;
                    this.SizeToContent = SizeToContent.Height;
                    this.chkMultipleLine.Content = "Multiple line (enter)";
                }
            }
        }
    }

    internal double InputHeight => this.txtInput.Height;

    internal double InputMinHeight => this.txtInput.MinHeight;

    internal bool IsChoicesVisible => this.stackChoices.Visibility == Visibility.Visible;

    private void RememberMultiLineWindowSize()
    {
        this.rememberedMultiLineWidth = GetRememberedDimension(this.Width, this.ActualWidth, this.MinWidth);
        this.rememberedMultiLineHeight = GetRememberedDimension(this.Height, this.ActualHeight, this.MinHeight);
    }

    private void RestoreMultiLineWindowSize()
    {
        if (this.rememberedMultiLineWidth > 0)
        {
            this.Width = Math.Max(this.MinWidth, this.rememberedMultiLineWidth);
        }

        if (this.rememberedMultiLineHeight > 0)
        {
            this.Height = Math.Max(this.MinHeight, this.rememberedMultiLineHeight);
        }
    }

    private static double GetRememberedDimension(double configuredValue, double actualValue, double minimumValue)
    {
        if (!double.IsNaN(configuredValue) && configuredValue > 0)
        {
            return Math.Max(minimumValue, configuredValue);
        }

        return actualValue > 0
            ? Math.Max(minimumValue, actualValue)
            : minimumValue;
    }

    public string prompt
    {
        get
        {
            return this.blockPrompt.Text;
        }

        set
        {
            this.blockPrompt.Text = value;
        }
    }

    public string tips
    {
        get
        {
            return this.blockTip.Text;
        }

        set
        {
            this.blockTip.Text = value;
            if (string.IsNullOrEmpty(this.blockTip.Text))
            {
                this.blockTip.Visibility = Visibility.Collapsed;
            }
            else
            {
                this.blockTip.Visibility = Visibility.Visible;
            }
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

    private void bttnCancel_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            this.DialogResult = false;
        }
        catch (Exception)
        {
            this.txtInput.Text = "";
            this.Close();
        }
    }

    private void txtInput_KeyUp(object sender, KeyEventArgs e)
    {
        try
        {
            if (e.Key == Key.Enter)
            {
                if (this.multipleLine == false)
                {
                    bttnOk_Click(null, null);
                }
                else if (System.Windows.Input.Keyboard.IsKeyDown(Key.LeftCtrl) || System.Windows.Input.Keyboard.IsKeyDown(Key.RightCtrl))
                {
                    bttnOk_Click(null, null);
                }
            }
        }
        catch (Exception)
        {
        }
    }

    private void RadioButton_Checked(object sender, RoutedEventArgs e)
    {
        try
        {
            this.txtInput.Text = (sender as RadioButton).Content.ToString();
        }
        catch (Exception)
        {
        }
    }
    private void chkMultipleLine_Checked(object sender, RoutedEventArgs e)
    {
        if (this.skip)
            return;
        this.multipleLine = true;
    }

    private void chkMultipleLine_Unchecked(object sender, RoutedEventArgs e)
    {
        if (this.skip)
            return;
        this.multipleLine = false;
    }

    private void Window_Loaded(object sender, RoutedEventArgs e)
    {
        FocusInputText();
    }

    private void Window_ContentRendered(object sender, EventArgs e)
    {
        FocusInputText();
    }

    private void FocusInputText()
    {
        this.Dispatcher.BeginInvoke(() =>
        {
            this.txtInput.Focus();
            Keyboard.Focus(this.txtInput);
            this.txtInput.SelectAll();
        }, DispatcherPriority.Input);
    }
}

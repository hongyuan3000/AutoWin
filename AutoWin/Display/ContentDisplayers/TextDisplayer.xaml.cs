using AutoWin.DynType;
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
using System.Windows.Navigation;
using System.Windows.Shapes;

namespace AutoWin.Display;

/// <summary>
/// Interaction logic for TextDisplayer.xaml
/// </summary>
public partial class TextDisplayer : ContentDisplayer
{
    private readonly TextEditorCommitState m_commitState = new();

    public TextDisplayer()
    {
        InitializeComponent();
    }
    public override void Display()
    {
        DynHost host0 = this.MyFrame.Host;
        if (host0 == null)
            return;
        StringConverter conv = host0.MyDefClass.StringConverter;
        this.m_commitState.BeginDisplayUpdate();
        if ((host0.DefDp?.canRead ?? true) == false)
            this.txtText.Text = "";
        else
            this.txtText.Text = conv.GetStr(host0.Data);
        this.m_commitState.EndDisplayUpdate(this.txtText.Text);
        if ((host0.DefDp?.canWrite ?? true) == false || conv.IsParsable(host0.DataType) == false)
            this.txtText.IsReadOnly = true;
        else
            this.txtText.IsReadOnly = false;
    }

    private void txtText_LostKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e)
    {
        if (this.m_commitState.ConsumeCancelPending())
        {
            return;
        }
        CommitText(closeEditor: false);
    }

    private void txtText_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            this.m_commitState.CancelNextCommit();
            this.MyFrame.EditorMode = false;
            e.Handled = true;
            return;
        }

        if (e.Key == Key.Enter && Keyboard.Modifiers == ModifierKeys.Control)
        {
            CommitText(closeEditor: true);
            e.Handled = true;
        }
    }

    private void CommitText(bool closeEditor)
    {
        if (this.m_commitState.ShouldSkipCommit(this.txtText))
        {
            if (closeEditor)
            {
                this.MyFrame.EditorMode = false;
            }
            return;
        }

        DynHost host0 = this.MyFrame.Host;
        if (host0 == null) return;

        StringConverter conv = host0.MyDefClass.StringConverter;
        object value = conv.ParseStr(this.txtText.Text, host0.DataType);
        SetHostDataAndRefreshCollection(host0, value);
        this.m_commitState.MarkCommitted(this.txtText.Text);
        if (closeEditor)
        {
            this.MyFrame.EditorMode = false;
        }
    }

    private void PromptText_Click(object sender, RoutedEventArgs e)
    {
        string response = AW.PromptText("Input Box", this.txtText.Text);
        if (response == null) return;
        this.txtText.Text= response;
    }

    private void PromptChoice_Click(object sender, RoutedEventArgs e)
    {
        AW.PromptChoice(this.txtText.Text);
    }
}

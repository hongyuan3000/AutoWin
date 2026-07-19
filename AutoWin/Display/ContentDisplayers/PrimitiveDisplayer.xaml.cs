using AutoWin.DynType;
using System;

namespace AutoWin.Display;

/// <summary>
/// Interaction logic for PrimitiveDisplayer.xaml
/// </summary>
public partial class PrimitiveDisplayer : ContentDisplayer
{
    private readonly TextEditorCommitState m_commitState = new();

    public PrimitiveDisplayer()
    {
        InitializeComponent();
    }

    public override void Display()
    {
        DynHost host0 = this.MyFrame.Host;
        if (host0 == null)
            return;
        Type underlyingType;
        if (host0.DefType !=null && host0.DefType.IsGenericType && host0.DefType.GetGenericTypeDefinition()==typeof(Nullable<>))
        {
            underlyingType = Nullable.GetUnderlyingType(host0.DefType);
        } else
        {
            underlyingType = host0.DataType;
        }
        StringConverter conv = host0.MyDefClass.StringConverter;
        this.m_commitState.BeginDisplayUpdate();
        if (host0.DefDp.canRead == false)
            this.txtText.Text = "";
        else
            this.txtText.Text = conv.GetStr(host0.Data);
        this.m_commitState.EndDisplayUpdate(this.txtText.Text);
        if (host0.DefDp.canWrite == false || conv.IsParsable(underlyingType) == false)
            this.txtText.IsReadOnly = true;
        else
            this.txtText.IsReadOnly = false;
    }

    private void txtText_LostKeyboardFocus(object sender, System.Windows.Input.KeyboardFocusChangedEventArgs e)
    {
        if (this.m_commitState.ConsumeCancelPending())
        {
            return;
        }
        CommitValue();
    }

    private void txtText_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == System.Windows.Input.Key.Escape)
        {
            this.m_commitState.CancelNextCommit();
            this.MyFrame.EditorMode = false;
            e.Handled = true;
            return;
        }

        if (e.Key == System.Windows.Input.Key.Enter && System.Windows.Input.Keyboard.Modifiers == System.Windows.Input.ModifierKeys.Control)
        {
            CommitValue();
            e.Handled = true;
        }
    }

    private void CommitValue()
    {
        if (this.m_commitState.ShouldSkipCommit(this.txtText)) return;
        DynHost host0 = this.MyFrame.Host;
        if (host0 == null)
            return;
        if (this.txtText.Text.Trim()=="" && (host0.DefType?.IsGenericType ?? false) && host0.DefType.GetGenericTypeDefinition() == typeof(Nullable<>))
        {
            SetHostDataAndRefreshCollection(host0, null);
            this.m_commitState.MarkCommitted(this.txtText.Text);
        } else
        {
            Type underlyingType;
            if (host0.DefType != null && host0.DefType.IsGenericType && host0.DefType.GetGenericTypeDefinition() == typeof(Nullable<>))
            {
                underlyingType = Nullable.GetUnderlyingType(host0.DefType);
            }
            else
            {
                underlyingType = host0.DataType;
            }
            StringConverter conv = host0.MyDefClass.StringConverter;
            object value = conv.ParseStr(this.txtText.Text, underlyingType);
            SetHostDataAndRefreshCollection(host0, value);
            this.m_commitState.MarkCommitted(this.txtText.Text);
        }
    }
}

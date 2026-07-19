using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Security;
using AutoWin.DynType;
using System.Windows;
using Microsoft.VisualBasic;
using System.Windows.Controls;
using AutoWin.ExtensionMethods;
namespace AutoWin.Display;

public class ContentDisplayer : UserControl
{
    public virtual void Display()
    {
        // Since XAML requires its base class not to be a virtual class, this sub can not be a virtual sub
        // However, it must be overridden
        throw new Exception("must override Sub display");
    }

    /// <summary>
    ///     ''' refresh, if not overriden, is the same as display
    ///     ''' </summary>
    public virtual void Refresh()
    {
    }

    //public virtual ContentDisplayer createInstance()
    //{
    //    return (ContentDisplayer)Activator.CreateInstance(this.GetType());
    //}


    public virtual string GetStringRepresentation()
    {
        DynHost host1 = this.MyFrame.Host;
        if (host1.DefDp.canRead == false)
            return "[cannot read]";
        StringConverter conv = host1.MyDefClass.StringConverter;
        return conv.GetStr(host1.Data);
    }

    public HeaderFrame MyFrame
    {
        get
        {
            return this.FindLogicalAncestor<HeaderFrame>();
        }
    }

    protected void RefreshOwningSelectedCollectionItem()
    {
        ItemsDisplayer itemsDisplayer = this.FindLogicalAncestor<ItemsDisplayer>();
        if (itemsDisplayer != null)
        {
            itemsDisplayer.RefreshSelectedItemOrAll();
        }
    }

    protected void SetHostDataAndRefreshCollection(DynHost host, object value)
    {
        if (host == null)
        {
            return;
        }

        host.Data = value;
        RefreshOwningSelectedCollectionItem();
    }

}

internal sealed class TextEditorCommitState
{
    private bool m_isUpdatingText;
    private bool m_cancelPending;
    private string m_lastDisplayedText = string.Empty;

    public void BeginDisplayUpdate()
    {
        this.m_isUpdatingText = true;
    }

    public void EndDisplayUpdate(string displayedText)
    {
        this.m_lastDisplayedText = displayedText;
        this.m_isUpdatingText = false;
    }

    public bool ConsumeCancelPending()
    {
        if (!this.m_cancelPending) return false;
        this.m_cancelPending = false;
        return true;
    }

    public void CancelNextCommit()
    {
        this.m_cancelPending = true;
    }

    public bool ShouldSkipCommit(TextBox textBox)
    {
        if (this.m_isUpdatingText) return true;
        if (textBox.IsReadOnly) return true;
        if (textBox.Text == this.m_lastDisplayedText) return true;
        return false;
    }

    public void MarkCommitted(string committedText)
    {
        this.m_lastDisplayedText = committedText;
    }
}

using AutoWin.DynType;
using System.Collections;

namespace AutoWin.Display;

public class ListFrame : HeaderFrame
{
    public ListDisplayer MyListDisplayer => (ListDisplayer)this.Editor;
    public IList SelectedItems => this.MyListDisplayer.SelectedItems;
    public object SelectedItem => this.MyListDisplayer.SelectedItem;

    public IList Items
    {
        get { return this.Host.Data as IList; }
        set { this.Host = new DynHost(value); this.DisplaySettings.OpenInEditorMode = true; this.Display(); this.EditorMode = true; }
    }
}

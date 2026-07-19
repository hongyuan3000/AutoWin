using AutoWin.DynType;
using System;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Net;
using System.Runtime.Intrinsics.Arm;
using System.Runtime.Intrinsics.X86;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Xml.Linq;

namespace AutoWin.Display;

public class ListDisplayer : ItemsDisplayer
{
    public Type ListType, ItemType;
    public NodeDisplayer ItemNode;

    protected override bool SupportsBatchRun => true;


    public override void Display()
    {
        try
        {
            dgItems.Columns.Clear();
            //Generate itemHosts from list
            DynHost parentHost = this.MyFrame.Host;
            IList list1 = parentHost.Data as IList;
            this.ListType = list1?.GetType() ?? parentHost.DefType;
            if (this.ListType.IsGenericType)
            {
                this.ItemType = this.ListType.GetGenericArguments()[0];
                this.CanAddRemove = list1 is not null;
                this.CanMove = list1 is not null;
            }
            else if (this.ListType.IsArray)
            {
                this.ItemType = this.ListType.GetElementType();
                this.CanAddRemove = false;
                this.CanMove = list1 is not null;
            }
            else
            {
                this.ItemType = typeof(object);
                this.CanAddRemove = list1 is not null;
                this.CanMove = list1 is not null;
            }
            if (list1 is not null && this.DisplaySettings.List_InferCommonItemType) this.ItemType = this.GetCommonBaseType(list1, this.ItemType);
            ListItemDynProperty dp = new(this.ListType, this.ItemType);
            this.ItemHosts = new();
            for (int i = 0; i < (list1?.Count ?? 0); i++)
            {
                this.ItemHosts.Add(new DynHost(parentHost, dp, i));
            }
            SyncItemHostDataUpdatedSubscriptions();
            DynClass itemClass = DynClass.GetClass(ItemType);
            dgItems.Columns.Add(this.CreateDataGridColumn("Index", typeof(int), "DefArgs[0]", true));
            DataGridColumn col = this.CreateDataGridColumn("Item", this.ItemType, "Data", false);
            dgItems.Columns.Add(col);
            if (this.DisplaySettings.List_ExpandItemMembers && (!(this.ItemType.IsPrimitive || this.ItemType == typeof(string) || this.ItemType == typeof(decimal)) || this.DisplaySettings.List_ExpandBasicTypes))
            {
                this.AddSubColumns(col);
                if (typeof(IDynMemberProvider).IsAssignableFrom(this.ItemType))
                {
                    SortedList<string, Type> dynPropertyNameAndTypes = new();
                    foreach (IDynMemberProvider item in list1 ?? Array.Empty<object>())
                    {
                        foreach (DynProperty dp2 in item.ProvideProperties())
                        {
                            dynPropertyNameAndTypes[dp2.Name] = dp2.ReturnType;
                        }
                    }
                    foreach (string dpName in dynPropertyNameAndTypes.Keys)
                    {
                        dgItems.Columns.Add(this.CreateDataGridColumn("." + dpName, dynPropertyNameAndTypes[dpName], "Data.PropertyByName[" + dpName + "]", false));
                    }
                }
            }


            if (this.DisplaySettings.List_ShowExtraInfo)
            {
                dgItems.Columns.Add(this.CreateDataGridColumn("ExtraInfo", typeof(string), "DataExtraInfo", true));
            }
            dgItems.ItemsSource = this.ItemHosts;
            dgItems.Items.Refresh();

            this.cmiList.Visibility = System.Windows.Visibility.Visible;

            base.Display();

        }
        catch (Exception ex)
        {
            AW.ShowObjectDialog(ex.StackTrace);
        }


    }

    protected override void AddNewItem()
    {
        object item = Activator.CreateInstance(this.ItemType);
        IList list1 = (IList)this.MyFrame.Host.Data;
        list1.Add(item);
        ListItemDynProperty dp = new(this.ListType, this.ItemType);
        this.ItemHosts.Add(new DynHost(this.MyFrame.Host, dp, this.ItemHosts.Count));
        this.RefreshItemsAndCurrentDetail();
    }

    protected override void ConvertSelectedToQueryTable()
    {
        AW.PromptChoice("QueryTable conversion moved to the unfinished AutoWin.GuiQuery project.", "ok");
    }

    private object prevSelectedItem;
    protected override void AddPrimaryDetailNodes()
    {
        this.ItemNode = this.tdDetail.Nodes.AddRootData(null, this.ItemType, "ListItem");
    }

    protected override void SyncCurrentSelectionToDetailNodes()
    {
        this.prevSelectedItem = null;
        dgItems_SelectionChanged(null, null);
    }

    protected override object CaptureSelectionToken()
    {
        return (this.dgItems.SelectedItem as DynHost)?.DefArgs[0];
    }

    protected override void RestoreSelectionToken(object selectionToken)
    {
        if (selectionToken is int selectedIndex && selectedIndex >= 0 && selectedIndex < this.ItemHosts.Count)
        {
            this.dgItems.SelectedItem = this.ItemHosts[selectedIndex];
            return;
        }

        base.RestoreSelectionToken(selectionToken);
    }

    protected override void dgItems_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (this.prevSelectedItem == this.dgItems.SelectedItem) return;
        this.prevSelectedItem = this.dgItems.SelectedItem;
        ApplyCurrentSelectionToDetailNode();
    }

    private void ApplyCurrentSelectionToDetailNode()
    {
        if (this.dgItems.SelectedItem is DynHost selectedHost)
        {
            ApplySelectedItemToDetailNode(selectedHost);
        }
        else
        {
            ApplyEmptySelectionToDetailNode();
        }

        RefreshDetailNodeForSelection();
    }

    private void RefreshDetailNodeForSelection()
    {
        // The selected item host can change shape across rows, so keep the full node rebuild here.
        this.ItemNode.Display();
    }

    private void ApplySelectedItemToDetailNode(DynHost selectedHost)
    {
        this.ItemNode.Host = selectedHost;
    }

    private void ApplyEmptySelectionToDetailNode()
    {
        this.ItemNode.Host = new DynHost(null, this.ItemType);
        this.ItemNode.Host.DefDp = new NameDynProperty("Item", this.ItemType);
    }

    private void ReindexItemHosts()
    {
        for (int i = 0; i < this.ItemHosts.Count; i++)
        {
            this.ItemHosts[i].DefArgs[0] = i;
        }
    }

    private void RefreshItemsAfterCollectionMutation()
    {
        ReindexItemHosts();
        this.RefreshItemsAndCurrentDetail();
    }


    bool DgItems_copyItems()
    {
        return ItemsResultHistoryHelper.TryCopySelectedListItemsToHistory(this.dgItems.SelectedItems, this.ItemType);
    }
    void DgItems_cutItems()
    {
        if (!DgItems_copyItems()) return;
        if (!this.CanAddRemove)
        {
            AW.PromptChoice("Items copies but can not be removed.");
            return;
        }
        else
        {
            List<int> indices = new();
            foreach (DynHost host1 in this.dgItems.SelectedItems)
            {
                indices.Add((int)host1.DefArgs[0]);
            }
            indices.Sort();
            IList list2 = (IList)this.MyFrame.Host.Data;
            for (int i = indices.Count - 1; i >= 0; i--)
            {
                list2.RemoveAt(indices[i]);
                this.ItemHosts.RemoveAt(indices[i]);
            }
            RefreshItemsAfterCollectionMutation();
        }
    }

    void DgItems_cropItems()
    {
        if (!this.CanAddRemove)
        {
            AW.PromptChoice("Items copies but can not be removed.");
            return;
        }
        else
        {
            IList removed = Activator.CreateInstance(typeof(List<>).MakeGenericType(this.ItemType)) as IList;
            List<int> indices = new();
            foreach (DynHost host1 in this.dgItems.SelectedItems)
            {
                indices.Add((int)host1.DefArgs[0]);
            }
            indices.Sort();
            IList list2 = (IList)this.MyFrame.Host.Data;
            for (int i = list2.Count - 1; i >= 0; i--)
            {
                if (!indices.Contains(i))
                {
                    removed.Add(list2[i]);
                    list2.RemoveAt(i);
                    this.ItemHosts.RemoveAt(i);
                }
            }
            RefreshItemsAfterCollectionMutation();
            ItemsResultHistoryHelper.AddToHistory(removed, "removed from cropping");
        }
    }


    void DgItems_insertItems(bool insertClone)
    {
        List<RunResult> choices = ItemsResultHistoryHelper.GetCompatibleListResults(this.ItemType);
        if (choices.Count == 0)
        {
            AW.PromptChoice("No result fits base data type.");
            return;
        }
        else
        {
            int index = this.dgItems.SelectedIndex;
            if (index < 0) index = this.ItemHosts.Count;
            WinListDisplayer win1 = new(choices, "Select items", "Select items for insertion from results", "Results");
            if (win1.ShowDialog().GetValueOrDefault() == false) return;
            List<object> newItems = new();
            foreach (RunResult choice in win1.SelectedItems)
            {
                if (choice.Result == null) { continue; }
                if (choice.Result.GetType() == this.ItemType)
                {
                    newItems.Add(choice.Result);
                }
                else
                {
                    foreach (var item in (IList)choice.Result)
                    {
                        newItems.Add(item);
                    }
                }
            }
            DynHost parentHost = this.MyFrame.Host;
            IList hostList = (IList)parentHost.Data;
            foreach (var item in newItems)
            {
                if (insertClone)
                {
                    hostList.Insert(index, SerializeExt.DeepClone(item));
                }
                else
                {
                    hostList.Insert(index, item);
                }
                ListItemDynProperty dp = new(this.ListType, this.ItemType);
                this.ItemHosts.Insert(index, new DynHost(parentHost, dp, index));
                index++;
            }
            RefreshItemsAfterCollectionMutation();
        }
    }

    public override void DgItemsGestureAction(InputBindingDelegateCommand cmd)
    {
        if (cmd.GestureModifier == ModifierKeys.Control)
        {
            switch (cmd.GestureKey)
            {
                case Key.C:
                    this.DgItems_copyItems();
                    return;
                case Key.X:
                    this.DgItems_cutItems();
                    return;
                case Key.V:
                    this.DgItems_insertItems(false);
                    return;
                case Key.R:
                    this.DgItems_cropItems();
                    return;
                case Key.Up:
                case Key.Down:
                case Key.Home:
                case Key.End:
                    List<DynHost> selected = new();
                    foreach (var item in this.dgItems.SelectedItems)
                    {
                        selected.Add(item as DynHost);
                    }
                    selected.Sort((h1, h2) => ((int)h1.DefArgs[0]).CompareTo((int)h2.DefArgs[0]));
                    IList list1 = (IList)this.MyFrame.Host.Data;
                    if (cmd.GestureKey == Key.End)
                    {
                        for (int i = selected.Count - 1; i >= 0; i--)
                        {
                            int index = (int)selected[i].DefArgs[0];
                            if (index != this.ItemHosts.Count - 1 - i)
                            {
                                object tmp1 = list1[index];
                                DynHost tmp2 = this.ItemHosts[index];
                                for (int j = index; j < i; j++)
                                {
                                    list1[j] = list1[j + 1];
                                    this.ItemHosts[j] = this.ItemHosts[j + 1];
                                }
                                list1[i] = tmp1;
                                this.ItemHosts[i] = tmp2;
                            }
                        }
                    }
                    else if (cmd.GestureKey == Key.Home)
                    {
                        for (int i = 0; i < selected.Count; i++)
                        {
                            int index = (int)selected[i].DefArgs[0];
                            if (index != i)
                            {
                                object tmp1 = list1[index];
                                DynHost tmp2 = this.ItemHosts[index];
                                for (int j = i; j < index; j++)
                                {
                                    list1[j + 1] = list1[j];
                                    this.ItemHosts[j + 1] = this.ItemHosts[j];
                                }
                                list1[i] = tmp1;
                                this.ItemHosts[i] = tmp2;
                            }
                        }
                    }
                    else if (cmd.GestureKey == Key.Up)
                    {
                        for (int i = 0; i < selected.Count; i++)
                        {
                            int index = (int)selected[i].DefArgs[0];
                            if (index > i)
                            {
                                object tmp1 = list1[index];
                                list1[index] = list1[index - 1];
                                list1[index - 1] = tmp1;
                                DynHost tmp2 = this.ItemHosts[index];
                                this.ItemHosts[index] = this.ItemHosts[index - 1];
                                this.ItemHosts[index - 1] = tmp2;
                            }
                        }
                    }
                    else
                    {
                        for (int i = selected.Count - 1; i >= 0; i--)
                        {
                            int index = (int)selected[i].DefArgs[0];
                            if (index < this.ItemHosts.Count - i - 1)
                            {
                                object tmp1 = list1[index];
                                list1[index] = list1[index + 1];
                                list1[index + 1] = tmp1;
                                DynHost tmp2 = this.ItemHosts[index];
                                this.ItemHosts[index] = this.ItemHosts[index + 1];
                                this.ItemHosts[index + 1] = tmp2;
                            }
                        }
                    }
                    for (int i = 0; i < this.ItemHosts.Count; i++)
                    {
                        this.ItemHosts[i].DefArgs[0] = i;
                    }
                    ICollectionView view1 = CollectionViewSource.GetDefaultView(this.dgItems.ItemsSource);
                    view1.Filter = null;
                    view1.SortDescriptions.Clear();
                    foreach (DataGridColumn col2 in this.dgItems.Columns)
                    {
                        col2.SortDirection = null;
                    }
                    this.dgItems.Items.Refresh();
                    this.dgItems.Focus();
                    return;
                default:
                    break;
            }
        }
        else if (cmd.GestureModifier == (ModifierKeys.Control | ModifierKeys.Shift))
        {
            switch (cmd.GestureKey)
            {
                case Key.V:
                    this.DgItems_insertItems(true);
                    return;
                default:
                    break;
            }
        }
    }

    protected override void cmiBatchRun_Click(object sender, RoutedEventArgs e)
    {
        DynHost host = (DynHost)this.dgItems.SelectedItem;
        if (host is null)
        {
            AW.PromptChoice("Please select at least one item");
            return;
        }
        List<MethodRunner> runners = new();
        foreach (var dm in host.MyDataClass.Methods)
        {
            MethodRunner runner = new(dm, host);
            runners.Add(runner);
        }
        if (host.DefDp != null)
        {
        MemberActionDynAttribute[] attrs = Array.ConvertAll(Array.FindAll(host.DefDp.Attributes, a1 => a1 is MemberActionDynAttribute), a2 => (MemberActionDynAttribute)a2);
            foreach (DynMethod dm in host.DefDp.InLineMethods)
            {
                MethodRunner runner = new(dm, host);
                runners.Add(runner);
            }
        }
        WinListDisplayer win1 = new(runners, "Items to run on", "Run list item methods", "methodRunners", "Selected items", "All");
        win1.ListDisplayer.DisplaySettings.List_ExpandItemMembers = false;
        win1.ListDisplayer.DisplaySettings.ApplySettings();
        if (win1.ShowDialog().GetValueOrDefault())
        {
            MethodRunner runner = win1.SelectedItem as MethodRunner;
            if (runner is null) { return; }
            List<DynHost> hosts = new();
            if (win1.ButtonClicked == "Selected items")
            {
                foreach (DynHost host1 in this.dgItems.SelectedItems)
                {
                    hosts.Add(host1);
                }
            }
            else if (win1.ButtonClicked == "All")
            {
                hosts.AddRange(this.ItemHosts);
            }
            else
            {
                return;
            }



            if (runner.Options.MaxParallel < 2)
            {
                void doit()
                {
                    List<object> returns = InvocationService.InvokeBatch(hosts, runner.Method, runner.GetArgs(), runner.Options, resultNote: "Run on selected list items");
                    if (runner.Options.ShowResult)
                    {
                        Application.Current.Dispatcher.Invoke(() => AW.ShowList(returns), System.Windows.Threading.DispatcherPriority.Normal);
                    }
                }
                if (runner.Options.UseNewThread)
                {
                    System.Threading.Thread thread = new(doit);
                    thread.Start();
                }
                else
                {
                    if (runner.Options.DoEventsIfNotNewThread) AW.DoEvents();
                    doit();
                }
            }
            else
            {
                void doit()
                {
                    InvocationService.InvokeBatch(hosts, runner.Method, runner.GetArgs(), runner.Options, resultNote: "Run on selected list items");
                }
                if (runner.Options.UseNewThread)
                {
                    System.Threading.Thread thread = new(doit);
                    thread.Start();
                }
                else
                {
                    if (!runner.Options.UseNewThread) AW.DoEvents();
                    doit();
                }
            }
        }
    }

    protected override void cmiList_Click(object sender, RoutedEventArgs e)
    {
        MenuItem source = e.OriginalSource as MenuItem;
        if (source is null) { return; }
        switch (source.Name)
        {
            case nameof(this.cmiListSelectedItemsAsList):
                WinListDisplayer win1 = new WinListDisplayer(this.SelectedItems, null, "Selected items as list", "Items");
                win1.Show();
                break;
            case nameof(this.cmiListSelectedItemsAsNodes):
                WinTreeDisplayer win2 = new WinTreeDisplayer();
                win2.Title = "Selected items as tree nodes";
                foreach (DynHost host1 in this.dgItems.SelectedItems)
                {
                    win2.treeMain.Nodes.AddRootHost(host1);
                }
                win2.Show();
                break;
            case nameof(this.cmiListChangeGenericType):
                IList list1 = this.Items;
                Type baseType = null;
                foreach (object item in list1)
                {
                    if (item is not null)
                    {
                        if (baseType == null)
                        {
                            baseType = item.GetType();
                        }
                        else
                        {
                            while (!baseType.IsAssignableFrom(item.GetType())) baseType = baseType.BaseType;
                        }
                    }
                }
                if (baseType != typeof(object))
                {
                    List<Type> allBaseTypes = new();
                    while (baseType != typeof(object))
                    {
                        allBaseTypes.Add(baseType);
                        baseType = baseType.BaseType;
                    }
                    allBaseTypes.Add(typeof(object));
                    baseType = AW.SelectOne<Type>("Select the item type of the list", allBaseTypes);
                }
                if (baseType is null) { return; }
                IList typedList = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(baseType));
                foreach (object item in list1)
                {
                    typedList.Add(item);
                }
                WinListDisplayer win3 = new WinListDisplayer(typedList, null, $"Change generic type from {this.ItemType.Name} to {baseType.Name}", "Items");
                win3.Show();
                break;
            case nameof(this.cmiListSortAsViewed):
                DynHost MainHost = this.MyFrame.Host;
                IList list = (IList)MainHost.Data;
                if (list.Count != this.dgItems.Items.Count)
                {
                    AW.PromptChoice("Can not sort while some items are filtered.  You can select items and open as a new list instead.");
                    return;
                }

                for (int i = 0; i < this.dgItems.Items.Count; i++)
                {
                    list[i] = ((DynHost)this.dgItems.Items[i]).Data;
                }
                ReindexItemHosts();
                this.RefreshItemsAndCurrentDetail();
                break;
            default: break;
        }
    }

    public IList SelectedItems
    {
        get
        {
            IList list1 = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(this.ItemType));
            foreach (DynHost item in this.dgItems.SelectedItems)
            {
                list1.Add(item.Data);
            }
            return list1;
        }
    }
    public object SelectedItem => ((DynHost)this.dgItems.SelectedItem).Data;
    public IList Items
    {
        get
        {
            IList list1 = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(this.ItemType));
            foreach (DynHost item in this.ItemHosts)
            {
                list1.Add(item.Data);
            }
            return list1;
        }
    }
}

using AutoWin.DynType;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;

namespace AutoWin.Display;

public class DictDisplayer : ItemsDisplayer
{
    public Type DictType, KeyType, ValueType;

    protected NodeDisplayer KeyNode;
    protected NodeDisplayer ValueNode;

    protected override string GetDefaultFilterColumn()
    {
        return "Key";
    }

    public override void Display()
    {
        dgItems.Columns.Clear();
        //Generate itemHosts from list
        DynHost parentHost = this.MyFrame.Host;
        IDictionary dict1 = parentHost.Data as IDictionary;
        this.DictType = dict1?.GetType() ?? parentHost.DefType;
        this.CanAddRemove = dict1 is not null;
        this.CanMove = false;
        if (this.DictType.IsGenericType)
        {
            this.KeyType = this.DictType.GetGenericArguments()[0];
            this.ValueType = this.DictType.GetGenericArguments()[1];
        }
        else
        {
            this.KeyType = typeof(object);
            this.ValueType = typeof(object);
        }
        if (dict1 is not null && this.DisplaySettings.List_InferCommonItemType)
        {
            Type commonBase = null;
            foreach (var item in dict1.Values)
            {
                if (item is not null)
                {
                    if (commonBase is null)
                    {
                        commonBase = item.GetType();
                        if (commonBase == this.ValueType) break;
                    }
                    else
                    {
                        while (!commonBase.IsAssignableFrom(item.GetType()))
                        {
                            commonBase = commonBase.BaseType;
                            if (commonBase == this.ValueType) break;
                        }
                    }
                }
            }
            if (commonBase != null)
            {
                this.ValueType = commonBase;
            }
        }
        DictItemDynProperty dp = new(this.DictType, this.KeyType, this.ValueType);
        this.ItemHosts = new();
        int i = 0;
        foreach (var key in dict1?.Keys ?? Array.Empty<object>())
        {
            DynHost itemHost = new DynHost(parentHost, dp, key);
            itemHost.Attachments["Index"] = i;
            this.ItemHosts.Add(itemHost);
            i += 1;
        }
        SyncItemHostDataUpdatedSubscriptions();

        DataGridColumn col1 = this.CreateDataGridColumn("Index", typeof(int), "Attachments[Index]", true);
        dgItems.Columns.Add(col1);

        //col1 = this.CreateDataGridColumn("Key", this.KeyType, "DefArgMemberPathValue", "0", "", true);
        col1 = this.CreateDataGridColumn("Key", this.KeyType, "DefArgs[0]", true);
        dgItems.Columns.Add(col1);
        if (this.DisplaySettings.List_ExpandKey) this.AddSubColumns(col1);

        DynClass valueClass = DynClass.GetClass(this.ValueType);
        col1 = this.CreateDataGridColumn("Value", this.ValueType, "Data", false);
        dgItems.Columns.Add(col1);
        if (this.DisplaySettings.List_ExpandItemMembers) this.AddSubColumns(col1);
        if (this.DisplaySettings.List_ShowExtraInfo)
        {
            //dgItems.Columns.Add(this.CreateDataGridColumn("ExtraInfo", typeof(string), "", "", "DataExtraInfo", true));
            dgItems.Columns.Add(this.CreateDataGridColumn("ExtraInfo", typeof(string), "DataExtraInfo", true));
        }
        dgItems.ItemsSource = this.ItemHosts;
        dgItems.Items.Refresh();

        base.Display();
    }

    private void ReindexItemHosts()
    {
        for (int i = 0; i < this.ItemHosts.Count; i++)
        {
            this.ItemHosts[i].Attachments["Index"] = i;
        }
    }

    private void RefreshItemsAfterCollectionMutation()
    {
        ReindexItemHosts();
        this.RefreshItemsAndCurrentDetail();
    }

    private object prevSelectedItem;
    protected override void AddPrimaryDetailNodes()
    {
        this.ValueNode = this.tdDetail.Nodes.AddRootData(null, this.ValueType, "Value");
        this.KeyNode = this.tdDetail.Nodes.AddRootData(null, this.KeyType, "Key");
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
        if (selectionToken is not null)
        {
            DynHost selectedHost = this.ItemHosts.FirstOrDefault(h => Equals(h.DefArgs[0], selectionToken));
            if (selectedHost is not null)
            {
                this.dgItems.SelectedItem = selectedHost;
                return;
            }
        }

        base.RestoreSelectionToken(selectionToken);
    }

    protected override void dgItems_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (this.prevSelectedItem == this.dgItems.SelectedItem) return;
        this.prevSelectedItem = this.dgItems.SelectedItem;
        ApplyCurrentSelectionToDetailNodes();
    }

    private void ApplyCurrentSelectionToDetailNodes()
    {
        if (this.dgItems.SelectedItem is DynHost selectedHost)
        {
            ApplySelectedItemToDetailNodes(selectedHost);
        }
        else
        {
            ApplyEmptySelectionToDetailNodes();
        }

        RefreshDetailNodesForSelection();
    }

    private void RefreshDetailNodesForSelection()
    {
        // Key only needs a header/value refresh, but Value can change member shape across rows.
        this.KeyNode.ReDisplay();
        this.ValueNode.Display();
    }

    private void ApplySelectedItemToDetailNodes(DynHost selectedHost)
    {
        this.ValueNode.Host = new DynHost(selectedHost.ParentHost, new RenamedDynProperty("Value", selectedHost.DefDp), selectedHost.DefArgs[0]);
        this.KeyNode.Host.Data = selectedHost.DefArgs[0];
    }

    private void ApplyEmptySelectionToDetailNodes()
    {
        this.KeyNode.Host = new DynHost(null, this.KeyType);
        this.KeyNode.Host.DefDp = new NameDynProperty("Key", this.KeyType);
        this.ValueNode.Host = new DynHost(null, this.ValueType);
        this.ValueNode.Host.DefDp = new NameDynProperty("Value", this.ValueType);
    }


    bool DgItems_copyItems()
    {
        return ItemsResultHistoryHelper.TryCopySelectedDictItemsToHistory(this.dgItems.SelectedItems, this.KeyType, this.ValueType);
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
            List<object> keys = new();
            foreach (DynHost host1 in this.dgItems.SelectedItems)
            {
                this.ItemHosts.Remove(host1);
                keys.Add(host1.DefArgs[0]);
            }
            IDictionary dict2 = (IDictionary)this.MyFrame.Host.Data;
            foreach (var key1 in keys)
            {
                dict2.Remove(key1);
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
            IDictionary removed = Activator.CreateInstance(typeof(Dictionary<,>).MakeGenericType(this.KeyType, this.ValueType)) as IDictionary;
            List<object> keys = new();
            foreach (DynHost host1 in this.dgItems.SelectedItems)
            {
                keys.Add(host1.DefArgs[0]);
            }
            IDictionary dict2 = (IDictionary)this.MyFrame.Host.Data;
            foreach (var key in dict2.Keys)
            {
                if (!keys.Contains(key))
                {
                    removed.Add(key, dict2[key]);
                    dict2.Remove(key);
                    int index = this.ItemHosts.FindIndex(h1 => h1.DefArgs[0] == key);
                    this.ItemHosts.RemoveAt(index);
                }
            }
            RefreshItemsAfterCollectionMutation();
            ItemsResultHistoryHelper.AddToHistory(removed, "removed from cropping");
        }
    }


    void DgItems_insertItems(bool insertClone)
    {
        Type itemType = typeof(KeyValue<,>).MakeGenericType(this.KeyType, this.ValueType);
        List<RunResult> choices = ItemsResultHistoryHelper.GetCompatibleDictResults(this.KeyType, this.ValueType);
        if (choices.Count == 0)
        {
            AW.PromptChoice("No result fits base data type.");
            return;
        }
        else
        {
            RunResult choice = AW.SelectOne<RunResult>("Select a result", choices);
            if (choice is null || choice.Result == null) return;
            List<IKeyValue> newItems = new();
            if (choice.Result.GetType() == itemType)
            {
                newItems.Add((IKeyValue)choice.Result);
            }
            else
            {
                foreach (IKeyValue item in (IList)choice.Result)
                {
                    newItems.Add(item);
                }
            }

            DynHost parentHost = this.MyFrame.Host;
            Type kvType = typeof(KeyValue<,>).MakeGenericType(this.KeyType, this.ValueType);
            IList existedKvs = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(kvType));
            IDictionary hostDict = (IDictionary)parentHost.Data;
            foreach (IKeyValue item in newItems)
            {
                if (hostDict.Contains(item.Key))
                {
                    existedKvs.Add(item);
                }
                else
                {
                    if (insertClone)
                    {
                        hostDict.Add(item.Key, SerializeExt.DeepClone(item.Value));
                    }
                    else
                    {
                        hostDict.Add(item.Key, item.Value);
                    }
                }
                DictItemDynProperty dp = new(this.DictType, this.KeyType, this.ValueType);
                this.ItemHosts.Add(new DynHost(parentHost, dp, item.Key));
            }
            Dictionary<object, int> keyIndices = new();
            int index = 0;
            foreach (var key1 in hostDict.Keys)
            {
                keyIndices.Add(key1, index);
                index++;
            }
            int comparison(DynHost host1, DynHost host2)
            {
                object key1 = host1.DefArgs[0];
                object key2 = host2.DefArgs[0];
                int index1 = keyIndices[key1];
                int index2 = keyIndices[key2];
                return index1.CompareTo(index2);
            }
            this.ItemHosts.Sort(comparison);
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
                default:
                    AW.PromptChoice("not implemented yet");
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

}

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
using System.Windows.Controls;
using System.Windows;
using System.Windows.Threading;
using AutoWin.ExtensionMethods;
using Microsoft.VisualBasic;
using AutoWin.ExtensionMethods.Skins;

namespace AutoWin.Display;

public class NodeDisplayer : TreeViewItem
{
    public DynHost Host;
    private IDataChanged m_subscribedDataChangedSource;

    public (TreeDisplayer MyTree, List<NodeDisplayer> MyBranchNodes) GetTreeBranch()
    {
        TreeDisplayer myTree = null; List<NodeDisplayer> myBranchNodes = new();
        myBranchNodes.Add(this);
        DependencyObject dpObj = this;
        do
        {
            dpObj = LogicalTreeHelper.GetParent(dpObj);
            if (dpObj == null) break;
            if (dpObj.GetType() == typeof(NodeDisplayer)) myBranchNodes.Insert(0, (NodeDisplayer)dpObj);
            else if (dpObj.GetType() == typeof(TreeDisplayer))
            {
                myTree = (TreeDisplayer)dpObj;
                break;
            }
        }
        while (true);
        return (myTree, myBranchNodes);
    }

    public HeaderFrame MyFrame
    {
        get
        {
            return (HeaderFrame)this.Header;
        }
        set
        {
            this.Header = value;
        }
    }

    public NodeDisplayer()
    {
        this.Expanded += NodeDisplayer_Expanded;
        this.Collapsed += NodeDisplayer_Collapsed;
    }

    private void NodeDisplayer_Expanded(object sender, System.Windows.RoutedEventArgs e)
    {
        using IDisposable measure = PerformanceTrace.Measure($"Expand node: {this.Host?.DataType.FullName}");
        this.Items.Clear();
        DisplaySettings settings = DisplaySettingsResolver.GetEffectiveSettings(this);
        bool showStaticMembers = settings?.ShowStaticMembers ?? true;
        var dps = this.Host.GetDataProperties(settings?.MemberOrderMode ?? DisplayMemberOrderMode.DefinedOrder, showStaticMembers);
        NodeDisplayer firstAddedNode = null;
        foreach (var dp1 in dps)
        {
            if (CanDisplayExpandedProperty(dp1))
            {
                NodeDisplayer node1 = this.Nodes.AddNode(dp1);
                firstAddedNode ??= node1;
            }
            //node1.Display();
        }
        (firstAddedNode ?? this).BringIntoViewAfterLayout();
        e.Handled = true;
    }

    private static bool CanDisplayExpandedProperty(DynProperty property)
    {
        return property.Params.Length == 0 && !property.IsNotDisplayed();
    }

    internal void BringIntoViewAfterLayout()
    {
        this.Dispatcher.BeginInvoke(new Action(() => this.BringIntoView()), DispatcherPriority.ContextIdle);
    }

    private void NodeDisplayer_Collapsed(object sender, RoutedEventArgs e)
    {
        this.Items.Clear();
        this.Items.Add("to be added");
        e.Handled = true;
    }

    private void SetHeaderMaxSize(TreeView tv, double maxHeightRatio)
    {
        HeaderFrame header = this.MyFrame;
        if (header == null)
            return;
        Point pt = this.TranslatePoint(new Point(0, 0), tv);
        header.MaxHeight = Math.Max(100, tv.ActualHeight * maxHeightRatio);
        header.MaxWidth = Math.Max(180, tv.ActualWidth - pt.X - 45);
    }
    public void SetNodesMaxSize()
    {
        TreeDisplayer td = this.GetTreeBranch().MyTree;
        DisplaySettings settings = DisplaySettingsResolver.GetEffectiveSettings(this);
        rSetNodeSize(td.tvMain, settings?.NodeMaxHeightRatio ?? td.DisplaySettings.NodeMaxHeightRatio);
    }
    internal void rSetNodeSize(TreeView tv, double maxHeightRatio)
    {
        if (Host == null)
            return;
        this.SetHeaderMaxSize(tv, maxHeightRatio);
        NodeDisplayer node;
        foreach (var item1 in this.Items)
        {
            node = item1 as NodeDisplayer;
            if (node != null)
                node.rSetNodeSize(tv, maxHeightRatio);
        }
    }

    private void onHostDataUpdated(object sender, HostDataUpdatedEventArgs e)
    {
        HandleHostUpdate(e?.IsCascadeUpdate == true, e?.OriginContainerType);
    }

    private void onHostDataUpdated(object sender, EventArgs e)
    {
        HandleHostUpdate(isCascadeUpdate: false, originContainerType: null);
    }

    private void HandleHostUpdate(bool isCascadeUpdate, Type originContainerType)
    {
        if (ShouldDeferDisplaySettingsRefresh(isCascadeUpdate, originContainerType))
        {
            return;
        }

        if (isCascadeUpdate) RefreshForCascadeUpdate();
        else RefreshForHostUpdate();
    }

    private bool ShouldDeferDisplaySettingsRefresh(bool isCascadeUpdate, Type originContainerType)
    {
        return isCascadeUpdate
            && originContainerType is not null
            && typeof(DisplaySettings).IsAssignableFrom(originContainerType)
            && this.Host?.DataType != typeof(DisplaySettings);
    }

    private void RefreshForHostUpdate()
    {
        if (this.IsExpanded)
        {
            RebuildNodeDisplay();
            return;
        }

        RefreshCollapsedNodeDisplay();
    }

    private void RefreshForCascadeUpdate()
    {
        if (!this.IsExpanded)
        {
            RefreshCollapsedPlaceholder();
        }
        this.ReDisplay();
    }

    private void RefreshCollapsedNodeDisplay()
    {
        RefreshCollapsedPlaceholder();
        this.ReDisplay();
    }

    public void ReDisplay()
    {
        this.MyFrame.Host = this.Host;
        SyncHostSubscriptions();
        if (!this.IsExpanded)
        {
            RefreshCollapsedPlaceholder();
        }
        this.MyFrame.RefreshHeaderSurface();
    }

    public void Display()
    {
        RebuildNodeDisplay();
    }

    private void RebuildNodeDisplay()
    {
        var branch = GetTreeBranch();
        if (branch.MyTree == null) return;
        ResetDisplayState();
        CreateAndDisplayHeader(branch.MyTree);
        ApplyInitialExpansionState(branch);
    }

    private void ResetDisplayState()
    {
        this.Items.Clear();
        this.IsExpanded = false;
    }

    private void CreateAndDisplayHeader(TreeDisplayer tree)
    {
        HeaderFrame frame1 = new HeaderFrame() { Host = this.Host };
        this.MyFrame = frame1;
        DisplaySettings settings = DisplaySettingsResolver.GetEffectiveSettings(this);
        SetHeaderMaxSize(tree.tvMain, settings?.NodeMaxHeightRatio ?? tree.DisplaySettings.NodeMaxHeightRatio);
        SyncHostSubscriptions();
        frame1.Display();
    }

    private void ApplyInitialExpansionState((TreeDisplayer MyTree, List<NodeDisplayer> MyBranchNodes) branch)
    {
        DisplaySettings settings = DisplaySettingsResolver.GetEffectiveSettings(this);
        if (branch.MyBranchNodes.Count <= (settings?.AutoExpandLevel ?? branch.MyTree.DisplaySettings.AutoExpandLevel))
        {
            this.IsExpanded = true;
        }
        else
        {
            RefreshCollapsedPlaceholder();
        }
    }

    private void SyncHostSubscriptions()
    {
        DynHost host1 = this.Host;
        host1.DataUpdated -= this.onHostDataUpdated;
        host1.DataUpdated += this.onHostDataUpdated;
        if (this.m_subscribedDataChangedSource != null)
        {
            this.m_subscribedDataChangedSource.DataChanged -= this.onHostDataUpdated;
            this.m_subscribedDataChangedSource = null;
        }
        if (host1.Data is IDataChanged dc)
        {
            dc.DataChanged += this.onHostDataUpdated;
            this.m_subscribedDataChangedSource = dc;
        }
    }

    private void RefreshCollapsedPlaceholder()
    {
        this.IsExpanded = false;
        this.Items.Clear();
        DisplaySettings settings = DisplaySettingsResolver.GetEffectiveSettings(this);
        TreeDisplayer tree = this.GetTreeBranch().MyTree;
        bool manualExpandEnabled = settings?.ManualExpandEnabled ?? tree?.DisplaySettings.ManualExpandEnabled ?? true;
        bool showStaticMembers = settings?.ShowStaticMembers ?? true;
        if (this.Host is null)
        {
            return;
        }

        if (manualExpandEnabled && HasExpandableProperty(showStaticMembers))
        {
            this.Items.Add("to be added");
        }
    }

    private bool HasExpandableProperty(bool showStaticMembers)
    {
        foreach (DynProperty property in this.Host.MyDataClass.Properties)
        {
            if (property.Params.Length == 0 && (showStaticMembers || !property.IsStatic) && !property.IsNotDisplayed())
            {
                return true;
            }
        }

        return false;
    }

    public Skin_NodeDisplayerNode Nodes
    {
        get
        {
            return new Skin_NodeDisplayerNode(this);
        }
    }
    [Serializable]
    public class Skin_NodeDisplayerNode : Skin<NodeDisplayer>
    {
        public Skin_NodeDisplayerNode(NodeDisplayer body) : base(body) { }

        public NodeDisplayer this[int nodeIndex]
        {
            get
            {
                return (NodeDisplayer)this.Body.Items[nodeIndex];
            }
        }

        public NodeDisplayer AddNode(DynProperty defDp, int index = -1)
        {
            object hostData;
            DynHost host1;
            if (index < 0) index = this.Body.Items.Count;
            try
            {
                hostData = defDp.GetValue(this.Body.Host);
                host1 = new(this.Body.Host, defDp);
            }
            catch (Exception e1)
            {
                host1 = new(e1.Message, this.Body.Host, defDp);
            }

            NodeDisplayer node1 = new NodeDisplayer();
            this.Body.Items.Insert(index, node1);
            node1.Host = host1;
            node1.Display();
            return node1;
        }

    }

}

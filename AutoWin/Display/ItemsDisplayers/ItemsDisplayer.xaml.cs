using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Intrinsics.Arm;
using System.Security.AccessControl;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Shapes;
using AutoWin.DynType;
using AutoWin.ExtensionMethods;
using System.ComponentModel;

namespace AutoWin.Display;

/// <summary>
/// Interaction logic for ItemsDisplayer.xaml
/// </summary>
public partial class ItemsDisplayer : ContentDisplayer
{
    public bool CanAddRemove, CanMove;
    public List<DynHost> ItemHosts = new();
    protected ItemFilter Filter;
    private readonly Predicate<object> m_filterPredicate;
    private DynHost subscribedHost;
    private readonly List<DynHost> subscribedItemHosts = new();

    protected NodeDisplayer SettingsNode;
    protected NodeDisplayer FilterNode;
    protected bool ShowFilterNode = false;
    protected bool ShowSettingsNode = false;
    internal bool IsFilterNodeShown => this.ShowFilterNode;
    internal bool IsSettingsNodeShown => this.ShowSettingsNode;
    internal int HostDataUpdatedRefreshCount { get; private set; }
    protected virtual bool SupportsBatchRun => false;

    public ItemsDisplayer()
    {
        InitializeComponent();
        void addkb(Key key, ModifierKeys modifier, MenuItem mi)
        {
            InputBindingDelegateCommand cmd1 = new(this.DgItemsGestureAction) { GestureKey = key, GestureModifier = modifier };
            mi.Command = cmd1;
            InputBinding kb = cmd1.GetInputBinding();
            this.dgItems.InputBindings.Add(kb);
            this.dgItems.ContextMenu.InputBindings.Add(kb);
        }

        addkb(Key.C, ModifierKeys.Control, this.cmiItemsCopy);
        addkb(Key.X, ModifierKeys.Control, this.cmiItemsCut);
        addkb(Key.V, ModifierKeys.Control, this.cmiItemsInsert);
        addkb(Key.V, ModifierKeys.Control | ModifierKeys.Shift, this.cmiItemsInsertClone);
        addkb(Key.R, ModifierKeys.Control, this.cmiItemsCrop);
        addkb(Key.Up, ModifierKeys.Control, this.cmiItemsMoveUp);
        addkb(Key.Down, ModifierKeys.Control, this.cmiItemsMoveDown);
        addkb(Key.Home, ModifierKeys.Control, this.cmiItemsMoveHome);
        addkb(Key.End, ModifierKeys.Control, this.cmiItemsMoveEnd);

        this.Filter = new(this);
        this.m_filterPredicate = this.FilterItem;
    }

    private DisplaySettings m_DisplaySettings;
    public DisplaySettings DisplaySettings
    {
        get
        {
            DisplaySettings settings = this.MyFrame?.DisplaySettings ?? GetStandaloneDisplaySettings();
            settings.MyDisplayer = this;
            return settings;
        }
        set
        {
            DisplaySettings settings = value is null ? new DisplaySettings() : SerializeExt.DeepClone(value) as DisplaySettings;
            settings.MyDisplayer = this;
            if (this.MyFrame is not null)
            {
                this.MyFrame.DisplaySettings = settings;
            }
            else
            {
                this.m_DisplaySettings = settings;
                DisplaySettingsMetadata.ConfigureAsStandalone(this.m_DisplaySettings, this);
            }
            this.Display();
        }
    }

    private DisplaySettings GetStandaloneDisplaySettings()
    {
        if (this.m_DisplaySettings is null)
        {
            this.m_DisplaySettings = new();
            DisplaySettingsMetadata.ConfigureAsStandalone(this.m_DisplaySettings, this);
        }

        return this.m_DisplaySettings;
    }

    protected virtual void dgItems_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {

        //do nothing.  Need to override in derived class
    }

    public override void Refresh()
    {
        using IDisposable measure = PerformanceTrace.Measure($"Refresh list: {this.GetType().Name}");
        if (this.dgItems.ItemsSource is null)
        {
            return;
        }

        ICollectionView view1 = CollectionViewSource.GetDefaultView(this.dgItems.ItemsSource);
        Predicate<object> desiredFilter = null;
        if (this.Filter.HasFilterCriteria())
        {
            this.Filter.Prepare();
            desiredFilter = this.m_filterPredicate;
        }

        if (!ReferenceEquals(view1.Filter, desiredFilter))
        {
            view1.Filter = desiredFilter;
        }

        view1.Refresh();
    }

    internal void RefreshSelectedItemOrAll()
    {
        object selectedItem = this.dgItems.SelectedItem;
        if (selectedItem != null && TryRefreshCurrentItem(selectedItem))
        {
            return;
        }
        this.Refresh();
    }

    internal void RefreshItemsAndCurrentDetail()
    {
        this.Refresh();
        if (this.ShowDetail)
        {
            dgItems_SelectionChanged(null, null);
        }
    }

    internal void DisplayPreservingSelection()
    {
        object selectionToken = CaptureSelectionToken();
        this.Display();
        RestoreSelectionToken(selectionToken);
    }

    internal void RefreshSharedDetailNodesPreservingSelection()
    {
        object selectionToken = CaptureSelectionToken();
        RefreshSharedDetailNodes();
        RestoreSelectionToken(selectionToken);
    }

    protected virtual object CaptureSelectionToken()
    {
        return this.dgItems.SelectedItem;
    }

    protected virtual void RestoreSelectionToken(object selectionToken)
    {
        if (selectionToken is not null)
        {
            this.dgItems.SelectedItem = selectionToken;
        }
    }

    private bool TryRefreshCurrentItem(object item)
    {
        bool refreshedAnyBinding = false;
        foreach (DataGridColumn column in this.dgItems.Columns)
        {
            FrameworkElement cellContent = column.GetCellContent(item);
            if (cellContent == null) continue;
            refreshedAnyBinding |= TryUpdateCellBinding(cellContent);
        }
        return refreshedAnyBinding;
    }

    private static bool TryUpdateCellBinding(FrameworkElement cellContent)
    {
        BindingExpression binding = cellContent switch
        {
            TextBlock textBlock => BindingOperations.GetBindingExpression(textBlock, TextBlock.TextProperty),
            TextBox textBox => BindingOperations.GetBindingExpression(textBox, TextBox.TextProperty),
            CheckBox checkBox => BindingOperations.GetBindingExpression(checkBox, ToggleButton.IsCheckedProperty),
            ComboBox comboBox => BindingOperations.GetBindingExpression(comboBox, Selector.SelectedItemProperty),
            _ => null
        };
        if (binding == null) return false;
        binding.UpdateTarget();
        return true;
    }

    private bool FilterItem(object item)
    {
        return this.Filter.IsFilterOk(item as DynHost);
    }

    private void miRefresh_Click(object sender, RoutedEventArgs e)
    {
        this.RefreshItemsAndCurrentDetail();
    }


    /// <summary>
    /// This function will be overriden
    /// </summary>
    public override void Display()
    {
        SyncHostDataUpdatedSubscription();
        FrameworkElement themeTarget = this.MyFrame;
        themeTarget ??= this;
        DisplayThemeResourceApplier.Apply(themeTarget, this.DisplaySettings.Theme);
        this.MyFrame.stackHeader.Visibility = this.DisplaySettings.List_ShowHeader ? Visibility.Visible : Visibility.Collapsed;
        this.menuMain.Visibility = this.DisplaySettings.List_ShowCollectionMenu ? Visibility.Visible : Visibility.Collapsed;
        this.ShowDetail = this.DisplaySettings.List_ShowItemDetails;
        UpdateCollectionToolbarState();
        RebuildDetailNodes();
        this.tdDetail.tbarStaticInLineMethods.Items.Clear();
        //DelegateDynMethod ddm;
        //ddm = new DelegateDynMethod("DisplaySettings", new Action(ShowSettings), Array.Empty<object>());
        //this.tdDetail.AddStaticInLineMethod(ddm, "Display settings");
        //ddm = new DelegateDynMethod("Filter", new Action(ShowFilter), Array.Empty<object>());
        //this.tdDetail.AddStaticInLineMethod(ddm, "Filter");
    }

    private void SyncHostDataUpdatedSubscription()
    {
        DynHost host = this.MyFrame?.Host;
        if (ReferenceEquals(this.subscribedHost, host))
        {
            return;
        }

        if (this.subscribedHost is not null)
        {
            this.subscribedHost.DataUpdated -= Host_DataUpdated;
        }

        this.subscribedHost = host;
        if (this.subscribedHost is not null)
        {
            this.subscribedHost.DataUpdated += Host_DataUpdated;
        }
    }

    private void Host_DataUpdated(DynHost sender, HostDataUpdatedEventArgs e)
    {
        RefreshForCollectionDataUpdate();
    }

    protected void SyncItemHostDataUpdatedSubscriptions()
    {
        foreach (DynHost itemHost in this.subscribedItemHosts)
        {
            itemHost.DataUpdated -= ItemHost_DataUpdated;
        }

        this.subscribedItemHosts.Clear();
        foreach (DynHost itemHost in this.ItemHosts.Where(itemHost => itemHost is not null))
        {
            itemHost.DataUpdated -= ItemHost_DataUpdated;
            itemHost.DataUpdated += ItemHost_DataUpdated;
            this.subscribedItemHosts.Add(itemHost);
        }
    }

    private void ItemHost_DataUpdated(DynHost sender, HostDataUpdatedEventArgs e)
    {
        RefreshForCollectionDataUpdate();
    }

    private void RefreshForCollectionDataUpdate()
    {
        if (!this.Dispatcher.CheckAccess())
        {
            this.Dispatcher.Invoke(RefreshForCollectionDataUpdate);
            return;
        }

        RefreshSelectedItemOrAll();
        this.HostDataUpdatedRefreshCount++;
        if (this.ShowDetail)
        {
            dgItems_SelectionChanged(null, null);
        }
    }

    protected virtual void AddPrimaryDetailNodes()
    {
    }

    protected void RebuildDetailNodes()
    {
        this.tdDetail.Nodes.ClearRootNodes();
        RebuildPrimaryDetailNodes();
        RebuildSharedDetailNodes();
        SyncCurrentSelectionToDetailNodes();
    }

    protected void RebuildPrimaryDetailNodes()
    {
        AddPrimaryDetailNodes();
    }

    protected void RebuildSharedDetailNodes()
    {
        RemoveSharedDetailNodes();
        this.FilterNode = RebuildOptionalDetailNode(
            this.ShowFilterNode,
            this.Filter,
            typeof(ItemFilter),
            "Filter",
            expand: true);

        this.SettingsNode = RebuildOptionalDetailNode(
            this.ShowSettingsNode,
            this.DisplaySettings,
            typeof(DisplaySettings),
            "Display settings",
            expand: true);
    }

    protected void RefreshSharedDetailNodes()
    {
        RebuildSharedDetailNodes();
    }

    protected NodeDisplayer RebuildOptionalDetailNode(bool isVisible, object data, Type dataType, string name, bool expand = false)
    {
        if (!isVisible)
        {
            return null;
        }

        NodeDisplayer node = this.tdDetail.Nodes.AddRootData(data, dataType, name);
        node.IsExpanded = expand;
        return node;
    }

    protected void RemoveSharedDetailNodes()
    {
        RemoveDetailNode(this.FilterNode);
        RemoveDetailNode(this.SettingsNode);
        this.FilterNode = null;
        this.SettingsNode = null;
    }

    protected void RemoveDetailNode(NodeDisplayer node)
    {
        if (node is null)
        {
            return;
        }

        this.tdDetail.Nodes.RemoveRootNode(node);
    }

    protected virtual void SyncCurrentSelectionToDetailNodes()
    {
    }

    internal void ToggleFilterNode()
    {
        this.ShowFilterNode = !this.ShowFilterNode;
        if (this.ShowFilterNode)
        {
            PreferFilterColumn(GetDefaultFilterColumn());
        }
        RefreshSharedDetailNodesPreservingSelection();
        UpdateCollectionToolbarState();
    }

    internal void ShowFilterNodeInDetails()
    {
        if (this.ShowFilterNode)
        {
            PreferFilterColumn(GetDefaultFilterColumn());
            return;
        }

        this.ShowFilterNode = true;
        PreferFilterColumn(GetDefaultFilterColumn());
        RefreshSharedDetailNodesPreservingSelection();
        UpdateCollectionToolbarState();
    }

    internal bool PreferFilterColumn(string fullColumnHeaderStr)
    {
        return this.Filter.PreferColumn(fullColumnHeaderStr);
    }

    protected virtual string GetDefaultFilterColumn()
    {
        return "Item";
    }

    internal void ToggleSettingsNode()
    {
        this.ShowSettingsNode = !this.ShowSettingsNode;
        RefreshSharedDetailNodesPreservingSelection();
        UpdateCollectionToolbarState();
    }

    public bool ShowDetail
    {
        get
        {
            return this.tdDetail.Visibility == Visibility.Visible;
        }
        set
        {
            this.tdDetail.Visibility = value ? Visibility.Visible : Visibility.Collapsed;
            this.splitterDetail.Visibility = value ? Visibility.Visible : Visibility.Collapsed;
            if (value)
            {
                dgItems_SelectionChanged(null, null);
            }
            UpdateCollectionToolbarState();
            if (this.gridData.ColumnDefinitions.Count > 2)
            {
                if (value)
                {
                    if (this.colDetail.Width == GridLength.Auto) this.colDetail.Width = new GridLength(2, GridUnitType.Star);
                    if (this.colSplitter.Width == GridLength.Auto) this.colSplitter.Width = new GridLength(3);
                }
                else
                {
                    if (!(this.colDetail.Width == GridLength.Auto)) this.colDetail.Width = GridLength.Auto;
                    if (!(this.colSplitter.Width == GridLength.Auto)) this.colSplitter.Width = GridLength.Auto;
                }
            }
        }
    }

    private void cmenuColumnHeader_Opened(System.Object sender, System.Windows.RoutedEventArgs e)
    {
        ContextMenu contextMenu = (ContextMenu)sender;
        DataGridColumnHeader dataGridColumnHeader =contextMenu.PlacementTarget as DataGridColumnHeader;
        if (dataGridColumnHeader == null) { return; }
        ColumnBindingPathInfo info =(ColumnBindingPathInfo) dataGridColumnHeader.Tag;
        MenuItem cmi = contextMenu.Items[0] as MenuItem;
        cmi.Header = info.EscapedDisplayStr;
        //TextBlock block1=(TextBlock)contextMenu.Items[0];
        //block1.Text = info.DisplayStr;
    }

    private void cmenuColumnHeader_Click(System.Object sender, System.Windows.RoutedEventArgs e)
    {
        if (e.OriginalSource is not MenuItem) return;
        MenuItem mi = (MenuItem)e.OriginalSource;
        ItemsDisplayerColumnActionHelper.TryHandleColumnHeaderClick(this, (ContextMenu)sender, mi);
    }


    #region "supporting funcs"
    protected Type GetCommonBaseType(IEnumerable list1, Type knownBase = null)
    {
        if (knownBase is null) knownBase = typeof(object);
        Type commonBase = null;
        foreach (var item in list1)
        {
            if (item is not null)
            {
                if (commonBase is null)
                {
                    commonBase = item.GetType();
                    if (commonBase == knownBase) break;
                }
                else
                {
                    while (!commonBase.IsAssignableFrom(item.GetType()))
                    {
                        commonBase = commonBase.BaseType;
                        if (commonBase == knownBase) break;
                    }
                }
            }
        }
        if (commonBase is null) commonBase = knownBase;
        return commonBase;
    }

    protected DataGridColumn CreateDataGridColumn(string fullHeaderStr, Type columnDataType, string memberPath, bool isReadOnly)
    {
        return ItemsDisplayerColumnHelper.CreateDataGridColumn(fullHeaderStr, columnDataType, memberPath, isReadOnly);
    }

    protected void AddSubColumns(DataGridColumn col)
    {
        ItemsDisplayerColumnHelper.AddSubColumns(this, col);
    }

    #endregion

    private void cmenuItems_Opened(object sender, RoutedEventArgs e)
    {
        this.cmiShowDetail.IsChecked = this.ShowDetail;
        if (!this.CanAddRemove)
        {
            this.cmiItemsInsert.IsEnabled = false;
            this.cmiItemsInsertClone.IsEnabled = false;
            this.cmiItemsAddNew.IsEnabled = false;
            this.cmiItemsCut.IsEnabled = false;
        }
        if (!this.CanMove)
        {
            this.cmiItemsMoveDown.IsEnabled = false;
            this.cmiItemsMoveUp.IsEnabled = false;
            this.cmiItemsMoveHome.IsEnabled = false;
            this.cmiItemsMoveEnd.IsEnabled = false;
        }

    }

    private void cmiShowDetail_Click(object sender, RoutedEventArgs e)
    {
        this.ShowDetail = !this.ShowDetail;
    }

    private void bttnRefresh_Click(object sender, RoutedEventArgs e)
    {
        this.RefreshItemsAndCurrentDetail();
    }

    private void bttnShowDetail_Click(object sender, RoutedEventArgs e)
    {
        this.ShowDetail = !this.ShowDetail;
    }

    private void bttnShowFilter_Click(object sender, RoutedEventArgs e)
    {
        this.ToggleFilterNode();
    }

    private void bttnShowSettings_Click(object sender, RoutedEventArgs e)
    {
        this.ToggleSettingsNode();
    }

    private void bttnAddNew_Click(object sender, RoutedEventArgs e)
    {
        cmiItemsAddNew_Click(sender, e);
    }

    private void bttnBatchRun_Click(object sender, RoutedEventArgs e)
    {
        cmiBatchRun_Click(sender, e);
    }

    private void UpdateCollectionToolbarState()
    {
        if (this.bttnShowDetail is null)
        {
            return;
        }

        this.bttnShowDetail.Content = "Detail";
        this.bttnShowFilter.Content = "Filter";
        this.bttnShowSettings.Content = "Settings";
        this.bttnShowDetail.ToolTip = this.ShowDetail ? "Hide the selected item detail pane." : "Show the selected item detail pane.";
        this.bttnShowFilter.ToolTip = this.ShowFilterNode ? "Hide the filter editor." : "Show the filter editor.";
        this.bttnShowSettings.ToolTip = this.ShowSettingsNode ? "Hide display settings." : "Show display settings.";
        this.bttnShowDetail.FontWeight = this.ShowDetail ? FontWeights.SemiBold : FontWeights.Normal;
        this.bttnShowFilter.FontWeight = this.ShowFilterNode ? FontWeights.SemiBold : FontWeights.Normal;
        this.bttnShowSettings.FontWeight = this.ShowSettingsNode ? FontWeights.SemiBold : FontWeights.Normal;
        this.bttnAddNew.IsEnabled = this.CanAddRemove;
        this.bttnAddNew.ToolTip = this.CanAddRemove ? "Add a new item." : "This collection cannot add items.";
        this.bttnBatchRun.Visibility = this.SupportsBatchRun ? Visibility.Visible : Visibility.Collapsed;
        this.bttnBatchRun.ToolTip = "Run a method across selected or all list items.";
    }

    public virtual void DgItemsGestureAction(InputBindingDelegateCommand cmd)
    {
        return;
        //do nothing unless override;
    }
    internal void ShowFilter()
    {
        WinTreeDisplayer win1 = new();
        win1.treeMain.Nodes.AddRootData(this.Filter, this.Filter.GetType(), "List filter");
        win1.Show();
        //if (this.tdDetail.Nodes.IndexOfRootData(this.Filter) < 0)
        //{
        //    this.tdDetail.Nodes.AddRootData(this.Filter);
        //}
    }


    protected virtual void AddNewItem() 
    {
        AW.PromptChoice("to be overriden", "ok");
    }

    private void cmiItemsAddNew_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            this.AddNewItem();
        }
        catch (Exception ex1)
        {
            AW.PromptChoice(ex1.Message, "ok");
        }

    }

    private void cmiConvertTable_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            this.ConvertSelectedToQueryTable();
        }
        catch (Exception ex1)
        {
            AW.PromptChoice(ex1.Message, "ok");
        }
    }

    protected virtual void ConvertSelectedToQueryTable()
    {
        AW.PromptChoice("to be overriden", "ok");
    }

    protected virtual void cmiBatchRun_Click(object sender, RoutedEventArgs e)
    {
        AW.PromptChoice("to be overriden", "ok");
    }

    protected virtual void cmiList_Click(object sender, RoutedEventArgs e)
    {
        //list specific: must overriden by ListDisplayer

    }

    private void dgItems_AutoGeneratingColumn(object sender, DataGridAutoGeneratingColumnEventArgs e)
    {
        
    }

    internal void ShowSettings()
    {
        if (!this.ShowSettingsNode)
        {
            this.ShowSettingsNode = true;
            RebuildDetailNodes();
        }
    }

}

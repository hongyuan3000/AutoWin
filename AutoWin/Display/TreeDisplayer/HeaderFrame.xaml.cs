using AutoWin.DynType;
using AutoWin.ExtensionMethods;
using AutoWin.ExtensionMethods.Skins;
using AutoWin.ReflectionScript;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace AutoWin.Display;

/// <summary>
/// Interaction logic for HeaderFrame.xaml
/// </summary>

public partial class HeaderFrame : UserControl
{
    private const int MaxVisibleInlineActions = 4;
    private static readonly Brush StaticTypeRootForeground = CreateStaticTypeRootForeground();

    public HeaderFrame()
    {
        InitializeComponent();
    }

    private static Brush CreateStaticTypeRootForeground()
    {
        SolidColorBrush brush = new(Color.FromRgb(80, 96, 112));
        brush.Freeze();
        return brush;
    }
    private double lastHeight = double.NaN;
    private bool m_editorMode;
    public bool EditorMode
    {
        get { return m_editorMode; }
        set
        {
            this.m_editorMode = value;
            if (value)
            {
                EnterEditorMode();
            }
            else
            {
                EnterReaderMode();
            }
        }
    }

    private void EnterEditorMode()
    {
        ContentDisplayer editor = EnsureEditorForCurrentHost();
        editor.Display();
        ApplyEditorModeChrome();
    }

    private ContentDisplayer EnsureEditorForCurrentHost()
    {
        ContentDisplayer currentEditor = this.Editor;
        Type expectedEditorType = this.CreateContentEditor().GetType();
        if (currentEditor != null && currentEditor.GetType() == expectedEditorType)
        {
            return currentEditor;
        }

        DisplaySettings oldSettings = (currentEditor as ItemsDisplayer)?.DisplaySettings;
        ContentDisplayer editor = (ContentDisplayer)Activator.CreateInstance(expectedEditorType);
        this.Editor = editor;
        if (oldSettings is not null && editor is ItemsDisplayer dnew)
        {
            dnew.DisplaySettings = oldSettings;
        }
        return editor;
    }

    private void ApplyEditorModeChrome()
    {
        FrameworkElement themeTarget = GetOwningTreeDisplayer();
        themeTarget ??= this;
        DisplayThemeResourceApplier.Apply(themeTarget, this.DisplaySettings.Theme);
        this.blockText.Visibility = Visibility.Collapsed;
        this.trayEditor.Visibility = Visibility.Visible;
        this.tbarMenu.Visibility = Visibility.Visible;
        this.tbarEditorActions.Visibility = this.tbarEditorActions.Items.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        this.tbarInLineMethods.Visibility = this.tbarInLineMethods.Items.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        this.EditorPlaceHolder.Visibility = Visibility.Visible;
        this.ResizeGrip.Visibility = Visibility.Visible;
        this.BorderThickness = new Thickness(2);
        this.SetResourceReference(BorderBrushProperty, DisplayThemeResourceApplier.BorderBrushKey);
    }

    private void EnterReaderMode()
    {
        DynHost host1 = this.Host;
        ResetMemberNameStyle();
        UpdateParsableListButton(host1);
        if (!host1.CanWrite) this.blockMemberName.FontWeight = FontWeights.Normal;
        bool hasError = !string.IsNullOrEmpty(host1.ErrorMessage);
        string msg = hasError ? "[ERROR]" + host1.ErrorMessage : host1.GetDataStr();
        this.blockText.ToolTip = msg;
        this.blockText.Text = msg.Length > 80 ? msg[0..77] + "..." : msg;
        this.blockText.SetResourceReference(
            TextBlock.ForegroundProperty,
            hasError ? DisplayThemeResourceApplier.ErrorBrushKey : DisplayThemeResourceApplier.ValueSummaryForegroundBrushKey);
        if (host1.DefDp is null)
        {
            this.blockMemberName.ToolTip = "DataType = " + host1.DataType.Name;
        }
        else
        {
            this.blockMemberName.ToolTip = "signature=" + host1.DefDp.signature + "\nDataType=" + host1.DataType.Name + "\nDynPropertyType=" + host1.DefDp.GetType().Name + "\nCanRead=" + host1.CanRead.ToString() + "\nCanWrite=" + host1.CanWrite.ToString();
            DisplayMemberDynAttribute dattr = (DisplayMemberDynAttribute)host1.DefDp.Attributes.FirstOrDefault(da => da is DisplayMemberDynAttribute);
            if (dattr != null && dattr.Tooltip != null)    { this.blockMemberName.ToolTip += '\n' + dattr.Tooltip; }
            if (host1.DefDp.IsStatic) this.blockMemberName.FontStyle = FontStyles.Italic;
        }
        ApplyStaticTypeRootCue(host1);
        AppendDisplaySettingsTooltip(host1);
        ApplyReaderToolbarVisibility();
        this.blockText.Visibility = this.DisplaySettings.ShowValueSummary ? Visibility.Visible : Visibility.Collapsed;
        this.blockTypeName.Visibility = this.DisplaySettings.ShowValueSummary ? Visibility.Visible : Visibility.Collapsed;
        this.EditorPlaceHolder.Visibility = Visibility.Collapsed;
        this.ResizeGrip.Visibility = Visibility.Collapsed;
        this.BorderThickness = new Thickness(0);
        this.lastHeight = this.Height;
        this.Height = double.NaN;
    }

    private void ResetMemberNameStyle()
    {
        this.blockMemberName.ClearValue(TextBlock.FontStyleProperty);
        this.blockMemberName.ClearValue(TextBlock.FontWeightProperty);
        this.blockMemberName.ClearValue(TextBlock.ForegroundProperty);
    }

    private void ApplyStaticTypeRootCue(DynHost host)
    {
        if (!ObjectRootHostMetadata.IsStaticTypeRoot(host))
        {
            return;
        }

        this.blockMemberName.Foreground = StaticTypeRootForeground;
        this.blockMemberName.ToolTip = (this.blockMemberName.ToolTip?.ToString() ?? string.Empty)
            + "\nStatic type node: shows static members for " + host.DefType.FullName;
    }

    private void ApplyReaderToolbarVisibility()
    {
        if (this.tbarInLineMethods.Items.Count > 0)
        {
            this.trayEditor.Visibility = Visibility.Visible;
            this.tbarInLineMethods.Visibility = Visibility.Visible;
            this.tbarEditorActions.Visibility = Visibility.Collapsed;
            this.tbarMenu.Visibility = Visibility.Collapsed;
        }
        else
        {
            this.trayEditor.Visibility = Visibility.Collapsed;
            this.tbarEditorActions.Visibility = Visibility.Collapsed;
        }
    }

    private void UpdateParsableListButton(DynHost host1)
    {
        HeaderFrameListSummaryHelper.UpdateButton(this.bttnParsableList, host1);
    }

    public DynHost Host;
    public NodeDisplayer MyNode => this.FindLogicalAncestor<NodeDisplayer>();


    protected ContentDisplayer CreateContentEditor()
    {
        List<Type> semiPrimitives = [typeof(Half), typeof(decimal), typeof(BigInteger), typeof(Half?), typeof(decimal?), typeof(BigInteger?)];
        ContentDisplayer cd1;
        Type defType = this.Host.DefType;
        Type actingType = this.Host.DataType;
        if (ImageDisplaySupport.SupportsType(actingType))
            cd1 = new ImageDisplayer();
        else if (actingType == typeof(ImageSet))
            cd1 = new ImageSetDisplayer();
        else if (actingType == typeof(bool) || actingType ==typeof(bool?))
            cd1 = new BoolDisplayer();
        else if (defType.IsGenericType && defType.GetGenericTypeDefinition() == typeof(Nullable<>) && Nullable.GetUnderlyingType(defType).IsPrimitive)
        {
            cd1 = new PrimitiveDisplayer();
        }
        else if (actingType.IsPrimitive)
            cd1 = new PrimitiveDisplayer();
        else if (semiPrimitives.Contains(actingType))
        {
            cd1 = new PrimitiveDisplayer();
        }
        else if (actingType.IsEnum)
        {
            if (actingType.GetCustomAttributes(typeof(FlagsAttribute), true).Length > 0)
                cd1 = new FlagsDisplayer();
            else
                cd1 = new EnumDisplayer();
        }
        else if (typeof(IDictionary).IsAssignableFrom(actingType))
            cd1 = new DictDisplayer();
        else if (typeof(IList).IsAssignableFrom(actingType))
            cd1 = new ListDisplayer();
        else
            cd1 = new TextDisplayer();
        return cd1;
    }

    private DisplaySettings m_displaySettings;
    public DisplaySettings DisplaySettings
    {
        get
        {
            return DisplaySettingsResolver.GetEffectiveSettings(this) ?? GetStandaloneDisplaySettings();
        }
        set
        {
            TreeDisplayer tree = GetOwningTreeDisplayer();
            if (tree is null)
            {
                this.m_displaySettings = value is null ? new DisplaySettings() : SerializeExt.DeepClone(value) as DisplaySettings;
                DisplaySettingsMetadata.ConfigureAsStandalone(this.m_displaySettings, this);
            }
            else
            {
                tree.DisplaySettings = SerializeExt.DeepClone(value) as DisplaySettings;
            }
        }
    }

    private TreeDisplayer GetOwningTreeDisplayer()
    {
        NodeDisplayer myNode = this.MyNode;
        if (myNode is null) return null;
        return myNode.GetTreeBranch().MyTree;
    }


    public void ApplySettings()
    {
        DisplaySettings settings1 = this.DisplaySettings;
        FrameworkElement themeTarget = GetOwningTreeDisplayer();
        themeTarget ??= this;
        DisplayThemeResourceApplier.Apply(themeTarget, settings1.Theme);
        this.blockText.Visibility = settings1.ShowValueSummary ? Visibility.Visible : Visibility.Collapsed;
        this.blockMemberName.Text = settings1.FallbackMemberName ?? "NoName";
    }
    public void Display(object item)
    {
        this.Host = new DynHost(item, item?.GetType() ?? typeof(object));
    }
    public virtual void Display()
    {
        FrameworkElement themeTarget = GetOwningTreeDisplayer();
        themeTarget ??= this;
        DisplayThemeResourceApplier.Apply(themeTarget, this.DisplaySettings.Theme);
        this.SetResourceReference(BackgroundProperty, DisplayThemeResourceApplier.PanelBackgroundBrushKey);
        this.SetResourceReference(ForegroundProperty, DisplayThemeResourceApplier.HeaderForegroundBrushKey);
        RefreshHeaderSurface();
    }

    internal void RefreshHeaderSurface()
    {
        EnsureHostAttachedMethods();
        RefreshMemberCaption();
        RefreshTypeCaption();
        RefreshMethodActions();
        RefreshMenuVisibility();
        RefreshEditorState();
    }

    internal void RefreshMenuVisibility()
    {
        bool isStaticTypeRoot = ObjectRootHostMetadata.IsStaticTypeRoot(this.Host);
        bool hasData = this.Host?.Data is not null;

        this.miCreateInstance.Visibility = Visibility.Visible;
        this.miReload.Visibility = isStaticTypeRoot ? Visibility.Collapsed : Visibility.Visible;
        this.miSerializeFile.Visibility = !isStaticTypeRoot && hasData ? Visibility.Visible : Visibility.Collapsed;
        this.miDeserializeFile.Visibility = isStaticTypeRoot ? Visibility.Collapsed : Visibility.Visible;
        this.miExportXml.Visibility = !isStaticTypeRoot && hasData ? Visibility.Visible : Visibility.Collapsed;
        this.miSetDefault.Visibility = Visibility.Visible;
        this.miCopyToResult.Visibility = !isStaticTypeRoot && hasData ? Visibility.Visible : Visibility.Collapsed;
        this.miCopyFromResult.Visibility = Visibility.Visible;
        this.miCloneBySerializationFromResult.Visibility = isStaticTypeRoot ? Visibility.Collapsed : Visibility.Visible;
        this.miCopySameNameFieldsFromResult.Visibility = !isStaticTypeRoot && hasData ? Visibility.Visible : Visibility.Collapsed;
        this.miSkins.Visibility = isStaticTypeRoot || !hasData ? Visibility.Collapsed : Visibility.Visible;
    }

    internal void RefreshMemberCaption()
    {
        var branch = MyNode?.GetTreeBranch();
        if (this.Host.DefDp is null)
        {
            NodeDisplayer myNode = this.MyNode;
            if (branch.HasValue && branch.Value.MyTree != null)
            {
                if (branch.Value.MyBranchNodes.Count == 1)
                {
                    TreeView tv = branch.Value.MyTree.tvMain;
                    this.blockMemberName.Text = "Root " + tv.Items.IndexOf(myNode) + ":";
                }
                else
                {
                    NodeDisplayer parentNode = branch.Value.MyBranchNodes[branch.Value.MyBranchNodes.Count - 2];
                    this.blockMemberName.Text = "Branch " + parentNode.Items.IndexOf(myNode) + " : ";
                }
            }
            else
            {
                this.blockMemberName.Text = this.DisplaySettings.FallbackMemberName ?? "NoName:";
            }
        }
        else
        {
            DisplayMemberDynAttribute attr1 = this.Host.DefDp.Attributes.FirstOrDefault(a => a is DisplayMemberDynAttribute) as DisplayMemberDynAttribute;
            if (attr1 != null)
            {
                this.blockMemberName.Text = attr1.DisplayName ?? this.Host.DefDp.Name;
            }
            else
            {
                this.blockMemberName.Text = this.Host.DefDp.Name + ":";
            }
        }
    }

    private void RefreshTypeCaption()
    {
        this.blockTypeName.Text = GetTypeCaption(this.Host);
        this.blockTypeName.ToolTip = GetFullTypeCaption(this.Host);
    }

    private static string GetTypeCaption(DynHost host)
    {
        Type dataType = host?.DataType ?? host?.DefType ?? typeof(object);
        Type defType = host?.DefType;
        if (defType is not null && defType != dataType)
        {
            return dataType.Name + " as " + defType.Name;
        }

        return dataType.Name;
    }

    private static string GetFullTypeCaption(DynHost host)
    {
        Type dataType = host?.DataType ?? host?.DefType ?? typeof(object);
        Type defType = host?.DefType;
        if (defType is not null && defType != dataType)
        {
            return "DataType = " + dataType.FullName + "\nDefType = " + defType.FullName;
        }

        return "DataType = " + dataType.FullName;
    }

    internal void RefreshEditorState()
    {
        DisplaySettings settings1 = this.DisplaySettings;
        this.EditorMode = settings1.OpenInEditorMode || IsMethodRunnerArgumentHost();
    }

    private bool IsMethodRunnerArgumentHost()
    {
        return this.Host?.ParentHost?.Data is MethodRunner
            && this.Host.DefDp?.Name?.StartsWith("Arg", StringComparison.Ordinal) == true;
    }

    internal void RefreshMethodActions()
    {
        this.miMethods.Items.Clear();
        this.tbarInLineMethods.Items.Clear();
        this.tbarEditorActions.Items.Clear();
        List<MenuItem> overflowInlineActions = new();
        if (IsMethodRunnerHost())
        {
            Button argsButton = CreateHeaderActionButton(GetToggleEditorButtonText(), "Toggle all MethodRunner argument editors.");
            argsButton.Click += this.bttnMethodRunnerArgs_Click;
            this.tbarInLineMethods.Items.Add(argsButton);
        }
        foreach (var action in HeaderFrameActionBuilder.BuildMenuMethodActions(this.Host))
        {
            MenuItem mi1 = new() { Header = action.HeaderText, Tag = action.Method };
            if (action.IsStatic) mi1.FontStyle = FontStyles.Italic;
            this.miMethods.Items.Add(mi1);
        }
        foreach (var action in HeaderFrameActionBuilder.BuildInlineMethodActions(this.Host))
        {
            Button button1 = CreateInlineMethodButton(action.DisplayText, action.ToolTip);
            button1.Tag = action.Method;
            button1.Click += this.tbarInLineMethods_Click;
            if (action.Surface == HeaderFrameActionBuilder.InlineActionSurface.Editor)
            {
                this.tbarEditorActions.Items.Add(button1);
            }
            else if (this.tbarInLineMethods.Items.Count < MaxVisibleInlineActions)
            {
                this.tbarInLineMethods.Items.Add(button1);
            }
            else
            {
                overflowInlineActions.Add(CreateInlineOverflowItem(action));
            }
        }
        AddOverflowInlineActions(overflowInlineActions);

        this.tbarInLineMethods.Visibility = this.tbarInLineMethods.Items.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        this.tbarEditorActions.Visibility = this.EditorMode && this.tbarEditorActions.Items.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private MenuItem CreateInlineOverflowItem(HeaderFrameActionBuilder.InlineMethodAction action)
    {
        MenuItem overflowItem = new() { Header = action.DisplayText, Tag = action.Method, ToolTip = action.ToolTip };
        overflowItem.Click += miInlineOverflow_Click;
        return overflowItem;
    }

    private void AddOverflowInlineActions(List<MenuItem> overflowInlineActions)
    {
        if (overflowInlineActions.Count == 0)
        {
            return;
        }

        Menu menu = new();
        MenuItem more = new() { Header = "More", ToolTip = "Additional inline actions" };
        foreach (MenuItem item in overflowInlineActions)
        {
            more.Items.Add(item);
        }
        menu.Items.Add(more);
        this.tbarInLineMethods.Items.Add(menu);
    }

    private Button CreateInlineMethodButton(string content, string toolTip)
    {
        Button button = CreateHeaderActionButton(content, toolTip);
        button.Style = TryFindResource("HeaderFrameInlineActionButtonStyle") as Style;
        return button;
    }

    private Button CreateHeaderActionButton(string content, string toolTip)
    {
        return new Button()
        {
            Content = content,
            ToolTip = toolTip,
            Focusable = false,
            IsTabStop = false,
            Style = TryFindResource("HeaderFrameToolButtonStyle") as Style
        };
    }

    internal void EnsureHostAttachedMethods()
    {
        TreeLocalDisplaySettingsSupport.EnsureAttachedProperties(this.Host, GetOwningTreeDisplayer()?.DisplaySettings ?? GetStandaloneDisplaySettings());
        CollectionHostAttachedMethods.Ensure(this, this.Host);
    }


    public ContentDisplayer Editor
    {
        get
        {
            return (ContentDisplayer)this.EditorPlaceHolder.Content;
        }
        set
        {
            this.EditorPlaceHolder.Content = value;
        }
    }



    private void ResizeGripDragDelta(object aSender, DragDeltaEventArgs aEventArgs)
    {
        TrySetSize(
            this.ActualWidth + aEventArgs.HorizontalChange,
            this.ActualHeight + aEventArgs.VerticalChange);
    }

    private void TrySetSize(double aWidth, double aHeight)
    {
        double minWidth = Math.Max(120, this.gridHeader.ActualWidth);
        double minHeight = Math.Max(40, this.trayEditor.ActualHeight + this.ResizeGrip.ActualHeight);
        if (aWidth < minWidth || aHeight < minHeight)
            return;

        this.Width = aWidth;
        this.Height = aHeight;
    }

    private void cmenuMode_Click(System.Object sender, System.Windows.RoutedEventArgs e)
    {
        MenuItem mi = (MenuItem)e.OriginalSource;
        switch (mi.Name)
        {
            case nameof(cmiAddToResult):
                HeaderFrameResultHelper.AddCurrentDataToHistory(this.Host);
                break;
            case nameof(cmiCopyDataFromResults):
                if (HeaderFrameResultHelper.TrySelectDataFromHistoryIntoHost(this.Host))
                {
                    RefreshAfterHostDataMutation();
                }
                break;
            case nameof(cmiToggleLocalDisplaySettings):
                ToggleLocalDisplaySettingsOverride();
                break;
            case nameof(cmiRenameRootNode):
                RenameRootNode();
                break;
            case nameof(cmiRemoveMe):
                try
                {
                    this.Host.ParentHost.AttachedProperties.Remove(this.Host.DefDp);
                }
                catch (Exception)
                {
                }
                ((ItemsControl)this.MyNode.Parent).Items.Remove(this.MyNode);
                break;
            case nameof(cmiOpenInNewWindow):
                WinTreeDisplayer win1 = TreeWindowFactory.CreateForHost(this.Host, this.DisplaySettings);
                win1.Show();
                break;
            case nameof(cmiShowHost):
                ShowHostInspectionWindow();
                break;
            case nameof(cmiSerializeHost):
                SerializeHostToFile();
                break;
            case nameof(cmiDeserializeHost):
                DeserializeHostFromFile();
                break;
            case nameof(cmiOpenParentInNewWindow):
                DisplaySettings parentSettings = DisplaySettingsResolver.GetEffectiveSettings(this.Host.ParentHost, GetOwningTreeDisplayer()?.DisplaySettings ?? GetStandaloneDisplaySettings());
                WinTreeDisplayer win4 = TreeWindowFactory.CreateForHost(this.Host.ParentHost, parentSettings);
                win4.Show();
                break;
            case nameof(cmiAttachMemberPathProperty):
                string memberPath = AW.PromptText("MemberPath=", default, "use [] for indexed property");
                Type returnType = MemberPath.GetMemberPathType(this.Host.Data, this.Host.DataType, memberPath);
                if (returnType == null) { AW.PromptChoice("Member path does not exists"); return; }
                MemberPathDynProperty dp1 = new(this.Host.DataType, "Data." + memberPath, returnType);
                this.Host.AddExtensionMember(DynHost.CurrentHostExtensionPath, dp1);
                this.MyNode?.Display();
                break;
            case nameof(cmiAttachScriptProperty):
                WinReflectionScriptEditor winScriptMember = new(this.Host)
                {
                    Script = "return this"
                };
                winScriptMember.SavedExtensionMember += (_, _) => this.MyNode?.Display();
                winScriptMember.Show();
                break;
            case nameof(cmiOpenReflectionScriptEditor):
                WinReflectionScriptEditor winReflectionScript = new(this.Host)
                {
                    Script = "return this"
                };
                winReflectionScript.SavedExtensionMember += (_, _) => this.MyNode?.Display();
                winReflectionScript.Show();
                break;
            case nameof(cmiOpenInNewItemsWindow):
                if (this.Host.Data is IDictionary dict1)
                {
                    WinDictDisplayer win5 = new(dict1, null, "Open data in dict windows", this.Host.DefDp?.Name ?? "dict");
                    win5.DictDisplayer.MyFrame.Host.ParentHost = this.Host.ParentHost;
                    win5.Show();
                    break;
                }
                if (this.Host.Data is IList list1)
                {
                    WinListDisplayer win3 = new(list1, null, "Open data in list windows", this.Host.DefDp?.Name ?? "list");
                    win3.ListDisplayer.MyFrame.Host.ParentHost = this.Host.ParentHost;
                    win3.Show();
                }
                break;
            case nameof(cmiRunMethods):
                AW.ShowMethodRunner(this.Host);
                break;
            default:
                break;
        }
    }



    private void miMethods_Click(System.Object sender, System.Windows.RoutedEventArgs e)
    {
        MenuItem item = (MenuItem)e.OriginalSource;
        DynMethod dm = (DynMethod)item.Tag;
        if (dm == null) return;
        HeaderFrameMethodHelper.InvokeAndShowFromMenu(this, this.Host, dm);
    }

    private void miInlineOverflow_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not MenuItem item || item.Tag is not DynMethod dm)
        {
            return;
        }

        HeaderFrameMethodHelper.InvokeAndShowFromToolbar(this.Host, dm);
        RefreshHeaderSurface();
    }

    private void miData_Click(System.Object sender, System.Windows.RoutedEventArgs e)
    {
        MenuItem mi = (MenuItem)e.OriginalSource;
        if (mi.Name == this.miCreateInstance.Name)
        {
            List<Type> assignableTypes = GetCreatableTypesForHost(this.Host);
            if (assignableTypes.Count == 0)
            {
                AW.PromptChoice("No creatable type found");
                return;
            }

            Type type1 = assignableTypes.Count == 1
                ? assignableTypes[0]
                : SelectCreatableType(this.Host, assignableTypes);
            if (type1 == null) return;

            if (type1.IsValueType)
            {
                SetCreatedInstance(Activator.CreateInstance(type1));
                return;
            }

            List<ConstructorInfo> ctors = type1.GetConstructors().ToList();
            ConstructorInfo ctor;
            if (ctors.Count == 0)
            {
                AW.PromptChoice("No public constructor found for " + type1.FullName);
                return;
            }
            else if (ctors.Count == 1)
            {
                ctor=ctors[0];
            } 
            else
            {
                ctor = SelectConstructor(type1, ctors);
                if (ctor == null) return;
            }
                
            ConstructorDynMethod dm = new(DynClass.GetClass(ctor.DeclaringType), ctor);
            if (dm.Params.Length == 0)
            {
                SetCreatedInstance(dm.invoke(null));
            }
            else
            {
                MethodRunner mr = new(dm, null);
                string reply = AW.ShowObjectDialog(mr, "Ok", "Cancel");
                if (reply == "Ok")
                {
                    object lastReturn = dm.invoke(null, mr.GetArgs());
                    SetCreatedInstance(lastReturn);
                }
            }
        }
        else if (mi.Name == miSerializeFile.Name)
        {
            {
                if (this.Host == null || this.Host.Data == null)
                {
                    AW.PromptChoice("Nothing to serialize");
                    return;
                }
                try
                {
                    Microsoft.Win32.SaveFileDialog dlg = new Microsoft.Win32.SaveFileDialog();
                    //dlg.FileName = this.Host.DefDp?.Name + ".ser";
                    dlg.FileName = SuggestedFilename.WithExtension(this.blockMemberName.Text, ".ser");
                    if (dlg.ShowDialog() == true)
                        SerializeExt.SerializeData(dlg.FileName, this.Host.Data);
                }
                catch (Exception ex)
                {
                    AW.PromptChoice(ex.Message);
                }

            }
        }
        else if (mi.Name == miDeserializeFile.Name)
        {
            if (this.Host == null)
            {
                AW.PromptChoice("no host");
                return;
            }
            object tmp;
            try
            {
                Microsoft.Win32.OpenFileDialog dlg = new Microsoft.Win32.OpenFileDialog();
                dlg.Filter = "Serialization Files|*.ser|All Files|*.*";
                if (dlg.ShowDialog().Value)
                    tmp = SerializeExt.DeserializeData(dlg.FileName);
                else
                    return;
                if (this.Host.DefType.IsAssignableFrom(tmp.GetType()) == false)
                {
                    AW.PromptChoice("Not compatible with declared host type"); return;
                }
                this.Host.Data = tmp;
            }
            catch (Exception ex)
            {
                AW.PromptChoice(ex.Message);
            }
        }
        else if (mi.Name == this.miExportXml.Name)
        {
            if (this.Host == null || this.Host.Data == null)
            {
                AW.PromptChoice("Nothing to serialize");
                return;
            }
            try
            {
                Microsoft.Win32.SaveFileDialog dlg = new Microsoft.Win32.SaveFileDialog();
                dlg.FileName = SuggestedFilename.WithExtension(this.Host.DefDp?.Name, ".xml");
                if (dlg.ShowDialog() == true)
                    SerializeExt.XmlSerialize(dlg.FileName, this.Host.Data);
            }
            catch (Exception ex)
            {
                AW.PromptChoice(ex.Message);
            }
        }
        else if (mi.Name == this.miReload.Name)
        {
            this.Host = new DynHost(this.Host.DefDp);
        }
        else if (mi.Name == this.miCopyToResult.Name)
        {
            HeaderFrameResultHelper.AddCurrentMemberDataToHistory(this.Host);
        }
        else if (mi.Name == this.miSetDefault.Name)
        {
            this.Host.Data = default;
            RefreshAfterHostDataMutation();
        }
        else if (mi.Name == this.miCopyFromResult.Name)
        {
            if (HeaderFrameResultHelper.TryCopyDataFromHistoryIntoHost(this.Host))
            {
                RefreshAfterHostDataMutation();
            }
        }
        else if (mi.Name == this.miCloneBySerializationFromResult.Name)
        {
            if (HeaderFrameResultHelper.TryCloneDataFromHistoryIntoHost(this.Host))
            {
                RefreshAfterHostDataMutation();
            }
        }
        else if (mi.Name == this.miCopySameNameFieldsFromResult.Name)
        {
            if (HeaderFrameResultHelper.TryCopySameNameFieldsFromHistoryIntoHost(this.Host))
            {
                RefreshAfterHostDataMutation();
            }
        }
    }

    private void miProperties_Click(System.Object sender, System.Windows.RoutedEventArgs e)
    {
        //MenuItem item = e.OriginalSource;
        //switch (item.Name)
        //{
        //    case object _ when this.miResultExchange.Name:
        //        {
        //            winResultExchange win1 = new winResultExchange();
        //            win1.Show();
        //            break;
        //        }

        //    case object _ when this.miRunner.Name:
        //        {
        //            winMethodRunner win1 = new winMethodRunner(this.Host);
        //            win1.Show();
        //            break;
        //        }
        //}
    }

    private void gridMain_MouseUp(System.Object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
    }
    private void blockMemberName_MouseUp(System.Object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (e.ChangedButton == MouseButton.Left)
        {
            ToggleEditorMode();
            e.Handled = true;
        }
    }

    private void bttnMethodRunnerArgs_Click(object sender, RoutedEventArgs e)
    {
        ToggleMethodRunnerArgumentEditors();
    }

    private void ToggleEditorMode()
    {
        if (IsMethodRunnerHost())
        {
            ToggleMethodRunnerArgumentEditors();
            return;
        }

        this.EditorMode = !this.EditorMode;
    }

    private bool IsMethodRunnerHost()
    {
        return this.Host?.Data is MethodRunner;
    }

    private string GetToggleEditorButtonText()
    {
        if (!IsMethodRunnerHost())
        {
            return this.EditorMode ? "View" : "Edit";
        }

        List<HeaderFrame> argFrames = GetMethodRunnerArgumentFrames().ToList();
        if (argFrames.Count == 0)
        {
            return "View Args";
        }

        return argFrames.Count > 0 && argFrames.All(frame => frame.EditorMode) ? "View Args" : "Edit Args";
    }

    private void ToggleMethodRunnerArgumentEditors()
    {
        NodeDisplayer node = this.MyNode;
        if (node is null)
        {
            return;
        }

        if (!node.IsExpanded)
        {
            node.IsExpanded = true;
        }

        List<HeaderFrame> argFrames = GetMethodRunnerArgumentFrames().ToList();
        bool openEditors = argFrames.Any(frame => !frame.EditorMode);
        foreach (HeaderFrame frame in argFrames)
        {
            frame.EditorMode = openEditors;
        }

        RefreshMethodActions();
    }

    private IEnumerable<HeaderFrame> GetMethodRunnerArgumentFrames()
    {
        NodeDisplayer node = this.MyNode;
        if (node is null)
        {
            yield break;
        }

        foreach (NodeDisplayer child in node.Items.OfType<NodeDisplayer>())
        {
            if (child.Host?.ParentHost?.Data is MethodRunner
                && child.Host.DefDp?.Name?.StartsWith("Arg", StringComparison.Ordinal) == true
                && child.MyFrame is not null)
            {
                yield return child.MyFrame;
            }
        }
    }

    private void tbarInLineMethods_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            bool wasEditorMode = this.EditorMode;
            Button bttn1 = (Button)e.OriginalSource;
            DynMethod dm = (DynMethod)bttn1.Tag;
            HeaderFrameMethodHelper.InvokeAndShowFromToolbar(this.Host, dm);
            if (wasEditorMode)
            {
                RefreshMethodActions();
            }
            else
            {
                RefreshHeaderSurface();
            }

        }
        catch (Exception e1)
        {
            AW.ShowObjectDialog(e1);
        }

    }

    private void cmenuMode_Opened(object sender, RoutedEventArgs e)
    {
        RefreshContextMenuVisibility();
    }

    internal void RefreshContextMenuVisibility()
    {
        bool isStaticTypeRoot = ObjectRootHostMetadata.IsStaticTypeRoot(this.Host);

        this.cmiToggleLocalDisplaySettings.Header = TreeLocalDisplaySettingsSupport.HasLocalOverride(this.Host)
            ? "Hide local display settings"
            : "Show local display settings";
        this.cmiRenameRootNode.Visibility = this.Host.ParentHost is null ? Visibility.Visible : Visibility.Collapsed;
        this.cmiAddToResult.Visibility = isStaticTypeRoot || this.Host.Data is null ? Visibility.Collapsed : Visibility.Visible;
        this.cmiCopyDataFromResults.Visibility = Visibility.Visible;
        this.cmiAttachMemberPathProperty.Visibility = isStaticTypeRoot ? Visibility.Collapsed : Visibility.Visible;
        this.cmiAttachScriptProperty.Visibility = isStaticTypeRoot ? Visibility.Collapsed : Visibility.Visible;
        this.cmiRemoveMe.Visibility = this.Host.ParentHost != null && this.Host.ParentHost.AttachedProperties.Contains(this.Host.DefDp) ? Visibility.Visible : Visibility.Collapsed;
        this.cmiOpenInNewItemsWindow.Visibility = this.Host.Data is IList || this.Host.Data is IDictionary ? Visibility.Visible : Visibility.Collapsed;
        this.cmiOpenParentInNewWindow.Visibility = this.Host.ParentHost is not null ? Visibility.Visible : Visibility.Collapsed;
        this.cmiRunMethods.Visibility = isStaticTypeRoot ? Visibility.Collapsed : Visibility.Visible;
    }

    internal static List<Type> GetCreatableTypes(Type baseType)
    {
        return RuntimeAssemblyCatalog.FindConcreteAssignableTypes(baseType).ToList();
    }

    internal static List<Type> GetCreatableTypesForHost(DynHost host)
    {
        if (ObjectRootHostMetadata.IsStaticTypeRoot(host) && IsDirectlyCreatableType(host.DefType))
        {
            return [host.DefType];
        }

        return GetCreatableTypes(host.DefType);
    }

    internal static Type SelectCreatableType(DynHost host, List<Type> types)
    {
        TypeSelectionItem selected = AW.SelectOne<TypeSelectionItem>(
            GetCreateInstanceTypePrompt(host),
            CreateTypeSelectionItems(types));
        return selected?.Type;
    }

    internal static List<TypeSelectionItem> CreateTypeSelectionItems(IEnumerable<Type> types)
    {
        return types
            .Where(type => type is not null)
            .Select(type => new TypeSelectionItem(type))
            .OrderBy(item => item.Namespace, StringComparer.OrdinalIgnoreCase)
            .ThenBy(item => item.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(item => item.Assembly, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    internal static ConstructorInfo SelectConstructor(Type type, List<ConstructorInfo> constructors)
    {
        ConstructorSelectionItem selected = AW.SelectOne<ConstructorSelectionItem>(
            "Select constructor for " + GetDisplayTypeName(type),
            CreateConstructorSelectionItems(constructors));
        return selected?.Constructor;
    }

    internal static List<ConstructorSelectionItem> CreateConstructorSelectionItems(IEnumerable<ConstructorInfo> constructors)
    {
        return constructors
            .Where(constructor => constructor is not null)
            .Select(constructor => new ConstructorSelectionItem(constructor))
            .OrderBy(item => item.ParameterCount)
            .ThenBy(item => item.Signature, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static bool IsDirectlyCreatableType(Type type)
    {
        return type is not null
            && !type.IsAbstract
            && !type.IsInterface
            && !type.ContainsGenericParameters;
    }

    private void SetCreatedInstance(object instance)
    {
        this.Host.Data = instance;
        RefreshAfterHostDataMutation();
    }

    private void RefreshAfterHostDataMutation()
    {
        if (ObjectRootHostMetadata.IsStaticTypeRoot(this.Host))
        {
            ConvertStaticRootToObjectIfHasData();
        }

        RefreshHeaderSurface();
    }

    private void ConvertStaticRootToObjectIfHasData()
    {
        if (ObjectRootHostMetadata.IsStaticTypeRoot(this.Host) && this.Host.Data is not null)
        {
            ObjectRootHostMetadata.SetRootKind(this.Host, ObjectRootKind.Object);
        }
    }

    internal static string GetCreateInstanceTypePrompt(DynHost host)
    {
        if (ObjectRootHostMetadata.IsStaticTypeRoot(host))
        {
            return "Select implementation of " + GetDisplayTypeName(host.DefType);
        }

        return "Select type to create for " + GetDisplayTypeName(host.DefType);
    }

    private static string GetDisplayTypeName(Type type)
    {
        return type?.FullName ?? type?.Name ?? "object";
    }

    private void ToggleLocalDisplaySettingsOverride()
    {
        if (TreeLocalDisplaySettingsSupport.HasLocalOverride(this.Host))
        {
            TreeLocalDisplaySettingsSupport.RemoveLocalOverride(this.Host);
        }
        else
        {
            TreeLocalDisplaySettingsSupport.GetOrCreateLocalOverride(this.Host, GetOwningTreeDisplayer()?.DisplaySettings ?? GetStandaloneDisplaySettings());
        }

        this.MyNode?.Display();
    }

    private void RenameRootNode()
    {
        if (this.Host?.ParentHost is not null)
        {
            return;
        }

        string currentName = this.Host.DefDp?.Name ?? "NoName";
        string newName = AW.PromptText("Root node name", currentName, "Leave blank to use NoName.", multipleLine: false);
        if (newName is null)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(newName))
        {
            newName = "NoName";
        }

        this.Host.DefDp = new NameDynProperty(newName, this.Host.DefType);
        RefreshHeaderSurface();
    }

    private void ShowHostInspectionWindow()
    {
        WinTreeDisplayer win = new();
        win.Title = "DynHost inspection";
        win.treeMain.Nodes.AddRootData(this.Host, typeof(DynHost), "DynHost");
        win.treeMain.Nodes.AddRootData(this.Host.ExtensionMembers, this.Host.ExtensionMembers.GetType(), "ExtensionMembers");
        win.treeMain.Nodes.AddRootData(this.Host.AttachedProperties, this.Host.AttachedProperties.GetType(), "Transient AttachedProperties");
        win.treeMain.Nodes.AddRootData(this.Host.AttachedMethods, this.Host.AttachedMethods.GetType(), "Transient AttachedMethods");
        win.Show();
    }

    private void SerializeHostToFile()
    {
        if (this.Host is null)
        {
            AW.PromptChoice("No host to serialize");
            return;
        }

        try
        {
            Microsoft.Win32.SaveFileDialog dlg = new()
            {
                FileName = SuggestedFilename.WithExtension(this.Host.DefDp?.Name ?? "DynHost", ".ser"),
                Filter = "Serialization Files|*.ser|All Files|*.*"
            };
            if (dlg.ShowDialog() == true)
            {
                SerializeExt.SerializeData(dlg.FileName, this.Host);
            }
        }
        catch (Exception ex)
        {
            AW.PromptChoice(ex.Message);
        }
    }

    private void DeserializeHostFromFile()
    {
        if (this.Host is null)
        {
            AW.PromptChoice("No host to update");
            return;
        }

        try
        {
            Microsoft.Win32.OpenFileDialog dlg = new()
            {
                Filter = "Serialization Files|*.ser|All Files|*.*"
            };
            if (!dlg.ShowDialog().GetValueOrDefault())
            {
                return;
            }

            if (SerializeExt.DeserializeData(dlg.FileName) is not DynHost loadedHost)
            {
                AW.PromptChoice("Selected file does not contain a DynHost");
                return;
            }

            ApplyDeserializedHost(loadedHost);
        }
        catch (Exception ex)
        {
            AW.PromptChoice(ex.Message);
        }
    }

    private void ApplyDeserializedHost(DynHost loadedHost)
    {
        DynHostApplyResult result = DynHostSerializationApplyService.Apply(this.Host, loadedHost);
        if (!result.Success)
        {
            AW.PromptChoice(result.ErrorMessage);
            return;
        }

        if (result.ReplacementHost is not null)
        {
            this.MyNode.Host = result.ReplacementHost;
        }

        this.MyNode?.Display();
    }

    private void miSkins_Click(object sender, RoutedEventArgs e)
    {
        DynHostSkinSelection selection = new(this.Host);
        if (selection.Skins.Count == 0)
        {
            AW.PromptChoice("No compatible skins found for this host.");
            return;
        }

        string reply = AW.ShowObjectDialog(
            "Select Host Skins",
            new ObjectRootSpec(selection, "Skins"),
            "Ok",
            "Cancel");
        if (reply == "Ok")
        {
            selection.Apply();
            RefreshHeaderSurface();
        }
    }

    private void bttnParsableList_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (HeaderFrameListSummaryHelper.TryEdit(this.bttnParsableList, this.Host))
            {
                RefreshReaderListSummary();
            }
        }
        catch (Exception)
        {

        }
    }

    internal DisplaySettings GetStandaloneDisplaySettings()
    {
        if (this.m_displaySettings is null)
        {
            this.m_displaySettings = new DisplaySettings();
            DisplaySettingsMetadata.ConfigureAsStandalone(this.m_displaySettings, this);
        }

        return this.m_displaySettings;
    }

    private void RefreshReaderListSummary()
    {
        UpdateParsableListButton(this.Host);
        if (!this.EditorMode)
        {
            EnterReaderMode();
        }
    }

    private void AppendDisplaySettingsTooltip(DynHost host)
    {
        DisplaySettings fallbackSettings = GetOwningTreeDisplayer()?.DisplaySettings ?? GetStandaloneDisplaySettings();
        this.blockMemberName.ToolTip = (this.blockMemberName.ToolTip?.ToString() ?? string.Empty)
            + "\n" + DisplaySettingsMetadata.GetEffectiveContextLine(host, fallbackSettings);
    }
}

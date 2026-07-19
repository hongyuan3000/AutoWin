using AutoWin.DynType;
using System;
using System.Windows;
using System.Collections.Generic;
using System.Windows.Controls;
using System.Windows.Media;
using System.Collections;
using System.Reflection;
using System.Xml.Linq;
using System.Linq;
using Forms =System.Windows.Forms;
using AutoWin.ExtensionMethods.Skins;
using System.Diagnostics;
using AutoWin.Display.Support.Demos;

namespace AutoWin.Display;

/// <summary>
/// Interaction logic for TreeDisplayer.xaml
/// </summary>

public partial class TreeDisplayer
{

    private DisplaySettings m_DisplaySettings;
    public DisplaySettings DisplaySettings
    {
        get
        {
            if (this.m_DisplaySettings is null)
            {
                this.m_DisplaySettings = new();
                DisplaySettingsMetadata.ConfigureAsTreeDefault(this.m_DisplaySettings, this);
            }
            return this.m_DisplaySettings;
        }
        set
        {
            this.m_DisplaySettings = new DisplaySettings();
            if (value is not null)
            {
                SerializeExt.CopyFields(value, this.m_DisplaySettings);
            }
            DisplaySettingsMetadata.ConfigureAsTreeDefault(this.m_DisplaySettings, this);
            this.ApplySettings();
        }
    }
    internal protected void ApplySettings()
    {
        this.DisplaySettings.Theme ??= new DisplayTheme();
        DisplayThemeResourceApplier.Apply(this, this.DisplaySettings.Theme);
        this.menuMain.Visibility = this.DisplaySettings.ShowTreeMenu ? Visibility.Visible : Visibility.Collapsed;
        RefreshRootNodes();
    }



    private void resizeNodes()
    {
        foreach (NodeDisplayer node1 in this.tvMain.Items)
            node1.rSetNodeSize(this.tvMain, this.DisplaySettings.NodeMaxHeightRatio);
    }
    private void onTvMain_SizeChanged(System.Object sender, System.Windows.SizeChangedEventArgs e)
    {
        this.resizeNodes();
    }


    public TreeDisplayer()
    {
        // This call is required by the designer.
        InitializeComponent();
        // Add any initialization after the InitializeComponent() call.

        this.tvMain.SizeChanged += this.onTvMain_SizeChanged;
    }

    private DisplaySettings m_settings = new();
    public DisplaySettings Settings => m_settings;




    public Skin_TreeDisplayerNodes Nodes
    {
        get
        {
            return new Skin_TreeDisplayerNodes(this);
        }
    }


    [Serializable()]
    /// <summary>
    /// Skin facade for root-node operations, kept as a typed entry point for IntelliSense and dynamic skin discovery.
    /// </summary>
    public class Skin_TreeDisplayerNodes : Skin<TreeDisplayer>
    {
        public Skin_TreeDisplayerNodes(TreeDisplayer td) : base(td) {; }

        public NodeDisplayer this[int index]
        {
            get
            {
                if (this.Body.tvMain.Items.Count > index) return (NodeDisplayer)this.Body.tvMain.Items[index]; else return null;
            }
            set
            {
                if (index < 0 || index >= this.Body.tvMain.Items.Count)
                {
                    this.Body.tvMain.Items.Add(value);
                    value.Display();
                }
                else
                {
                    this.Body.tvMain.Items[index] = value;
                    value.Display();
                }
            }
        }

        public List<DynHost> RootHosts
        {
            get
            {
                List<DynHost> list1 = new();
                foreach (NodeDisplayer node1 in this.Body.tvMain.Items)
                {
                    list1.Add(node1.MyFrame.Host);
                }
                return list1;
            }
        }

        public DynHost MainHost
        {
            get
            {
                if (this.Body.tvMain.Items.Count == 0) return null;
                return ((NodeDisplayer)this.Body.tvMain.Items[0]).Host;
            }
            set
            {
                this.ClearRootNodes();
                this.AddRootHost(value);
            }
        }

        public object GetMainData()
        {
            return this.MainHost?.Data;
        }
        public NodeDisplayer SetMainData(object data, Type defType = null)
        {
            this.ClearRootNodes();
            if (defType is null) defType = typeof(object);
            DynHost host = new(data, defType);
            return AddRootHost(host, 0);
        }

        public NodeDisplayer AddRootHost(DynHost host, int index = -1)
        {
            if (index < 0) index = this.Body.tvMain.Items.Count;
            NodeDisplayer root1 = new() { Host = host };
            this.Body.tvMain.Items.Insert(index, root1);
            root1.Display();
            root1.BringIntoViewAfterLayout();
            return root1;
        }
        public NodeDisplayer AddRootData(object data, Type defType = null, string name = null, int index = -1)
        {
            if (defType is null) defType = typeof(object);
            DynHost host = new(data, defType);
            if (name is null) name = data?.GetType().Name ?? defType?.Name;
            host.DefDp = new NameDynProperty(name, defType);
            return AddRootHost(host, index);
        }

        public bool RemoveRootNode(NodeDisplayer root1)
        {
            bool existed = this.Body.tvMain.Items.Contains(root1);
            if (existed) this.Body.tvMain.Items.Remove(root1);
            return existed;
        }

        public void RemoveRootNodeAt(int index)
        {
            this.Body.tvMain.Items.RemoveAt(index);
        }

        public void ClearRootNodes()
        {
            this.Body.tvMain.Items.Clear();
        }
        public int Count
        {
            get => this.Body.tvMain.Items.Count;
        }
        public void ReDisplayRootData(object data)
        {
            foreach (NodeDisplayer node1 in this.Body.tvMain.Items)
            {
                if (object.Equals(node1.Host.Data, data))
                {
                    node1.Display();
                }
            }
        }
        public int IndexOfRootData(object data)
        {
            for (int i = 0; i < this.Body.tvMain.Items.Count; i++)
            {
                NodeDisplayer node1 = this.Body.tvMain.Items[i] as NodeDisplayer;
                if (object.Equals(node1.Host.Data, data))
                {
                    return i;
                }
            }
            return -1;
        }
    }






    //private void miView_Click(System.Object sender, System.Windows.RoutedEventArgs e)
    //{
    //    //MenuItem mi1 = e.OriginalSource;
    //    //switch (mi1.Name)
    //    //{
    //    //    case object _ when this.miViewResults.Name:
    //    //        {
    //    //            Result.resultExchange.Add(new Result() { data = 10, note = "mannual add" });
    //    //            Result.resultExchange.Add(new Result() { data = "hello, world", note = "mannual add" });
    //    //            winResultExchange win1 = new winResultExchange();
    //    //            win1.Show();
    //    //            break;
    //    //        }
    //    //}
    //}

    private void miSettings_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            MenuItem mi = (MenuItem)e.OriginalSource;
            switch (mi.Name)
            {
                case nameof(miEditDisplaySettings):
                    OpenSettingsEditor(this.DisplaySettings, typeof(DisplaySettings), "DisplaySettings", "Edit DisplaySettings");
                    break;
                case nameof(miEditDisplayTheme):
                    OpenSettingsEditor(this.DisplaySettings.Theme, typeof(DisplayTheme), "DisplayTheme", "Edit DisplayTheme");
                    break;
                case nameof(miLoadTheme):
                    LoadDisplayTheme();
                    break;
                case nameof(miSaveTheme):
                    SaveDisplayTheme();
                    break;
                case nameof(miRestoreDefaultTheme):
                    this.DisplaySettings.Theme = new DisplayTheme();
                    this.ApplySettings();
                    break;

            }
        }
        catch (Exception ex)
        {
            AW.PromptChoice(ex.Message);
        }
    }

    private void LoadDisplayTheme()
    {
        Microsoft.Win32.OpenFileDialog dlg = new()
        {
            Filter = "AutoWin Theme (*.awtheme.json)|*.awtheme.json|JSON Files (*.json)|*.json|All Files (*.*)|*.*"
        };

        if (!dlg.ShowDialog().GetValueOrDefault())
        {
            return;
        }

        DisplayTheme theme = SerializeExt.JsonDeSerialize<DisplayTheme>(dlg.FileName);
        if (theme is null)
        {
            AW.PromptChoice("The selected file did not contain a display theme.");
            return;
        }

        this.DisplaySettings.Theme = theme;
        this.ApplySettings();
    }

    private void SaveDisplayTheme()
    {
        Microsoft.Win32.SaveFileDialog dlg = new()
        {
            Filter = "AutoWin Theme (*.awtheme.json)|*.awtheme.json|JSON Files (*.json)|*.json|All Files (*.*)|*.*",
            FileName = CreateThemeFileName(this.DisplaySettings.Theme)
        };

        if (!dlg.ShowDialog().GetValueOrDefault())
        {
            return;
        }

        this.DisplaySettings.Theme ??= new DisplayTheme();
        SerializeExt.JsonSerialize(dlg.FileName, this.DisplaySettings.Theme);
    }

    private static string CreateThemeFileName(DisplayTheme theme)
    {
        string name = string.IsNullOrWhiteSpace(theme?.Name) ? "DisplayTheme" : theme.Name;
        foreach (char invalidChar in System.IO.Path.GetInvalidFileNameChars())
        {
            name = name.Replace(invalidChar, '_');
        }

        return $"{name}.awtheme.json";
    }


    private static void OpenSettingsEditor(object data, Type dataType, string rootName, string title)
    {
        WinTreeDisplayer win = new();
        win.Title = title;
        win.MainDisplayer.DisplaySettings = new DisplaySettings()
        {
            ShowTreeMenu = false,
            AutoExpandLevel = 1,
            ShowValueSummary = true,
            OpenInEditorMode = false
        };
        win.MainDisplayer.Nodes.AddRootData(data, dataType, rootName);
        win.Show();
    }


    private void miRootNode_Click(System.Object sender, System.Windows.RoutedEventArgs e)
    {

        try
        {
            MenuItem mi = (MenuItem)e.OriginalSource;
            switch (mi.Name)
            {
                case nameof(miLoadAssembly):
                    LoadAssemblyFromDialog();
                    break;
                case nameof(miAddRootNewEmpty):
                    this.Nodes.AddRootHost(ObjectRootHostFactory.Create(ObjectRootSpec.ForEmpty(typeof(object), "NoName")));
                    break;
                case nameof(miAddRootStaticType):
                    AddStaticTypeRoot();
                    break;
                case nameof(miAddRootLoad):
                    LoadSerializedRoots();
                    break;
                case nameof(miAddRootMe):
                    this.Nodes.AddRootData(this, this.GetType(), "Me");
                    break;
                case nameof(miAddRootPersists):
                    this.Nodes.AddRootData(AW.PersistedVars, AW.PersistedVars.GetType(), nameof(AW.PersistedVars));
                    break;
                case nameof(miAddRootResultQueue):
                    AddResultHistoryRoot();
                    break;
                case nameof(miAddRootSharedVars):
                    this.Nodes.AddRootData(AW.SharedVars, AW.SharedVars.GetType(), nameof(AW.SharedVars));
                    break;
                case nameof(miClearRootNodes):
                    this.Nodes.ClearRootNodes();
                    break;
                case nameof(this.miRootList):
                    IList typedList = TreeRootListFactory.CreateRootDataList(this.Nodes.RootHosts);
                    if (typedList is null) return;
                    WinListDisplayer win1=new WinListDisplayer(typedList,null,"Roots list","Roots");
                    win1.Show();
                    break;
                case nameof(this.miAddRootSave):
                    List<DynMemberProvider> list1 = TreeRootSerializationService.CreateSavePlan(this.Nodes.RootHosts);
                    if (list1.Count == 0) return;
                    WinListDisplayer win2 = CreateRootSavePlanWindow(list1);
                    if (win2.ShowDialog().GetValueOrDefault())
                    {
                        List<DynMemberProvider> selectedRows = win2.SelectedItems.OfType<DynMemberProvider>().ToList();
                        if (selectedRows.Count == 0)
                        {
                            AW.PromptChoice(TreeRootSerializationDialogText.SelectAtLeastOneRootMessage);
                            return;
                        }

                        string rootFolder = SelectRootSaveFolder();
                        if (rootFolder is null) return;

                        List<string> savePaths = TreeRootSerializationService.ResolveSavePaths(selectedRows, rootFolder);
                        savePaths = ResolveSavePathConflicts(savePaths);
                        if (savePaths is null) return;

                        List<TreeRootSaveResult> results = TreeRootSerializationService.SaveRoots(this.Nodes.RootHosts, selectedRows, savePaths);
                        ShowRootSaveResults(results, rootFolder);
                    }
                    break;
                case nameof(miRefreshRootNodes):
                    RefreshRootNodes();
                    break;
                default:
                    break;
            }
            //switch (mi.Header)
            //{
            //    case "Load roots":
            //        {
            //            Microsoft.Win32.OpenFileDialog dlg = new Microsoft.Win32.OpenFileDialog() { Multiselect = true, Filter = "All File(*.*)|*.*" };
            //            string baseName;
            //            if (dlg.ShowDialog)
            //            {
            //                foreach (var filename1 in dlg.FileNames)
            //                {
            //                    baseName = System.IO.Path.GetFileNameWithoutExtension(filename1);
            //                    object obj = hl.Ext.SerializeExt.deserializeData(filename1);
            //                    this.RootExt().add(baseName, obj.GetType(), obj, this.dynCenter);
            //                }
            //            }

            //            break;
            //        }

            //    case "Load zipped roots":
            //        {
            //            Microsoft.Win32.OpenFileDialog dlg = new Microsoft.Win32.OpenFileDialog() { Multiselect = true, Filter = "All File(*.*)|*.*" };
            //            string baseName;
            //            if (dlg.ShowDialog)
            //            {
            //                foreach (var filename1 in dlg.FileNames)
            //                {
            //                    baseName = System.IO.Path.GetFileNameWithoutExtension(filename1);
            //                    object obj = hl.Ext.SerializeExt.gzipDeserializeData(filename1);
            //                    this.RootExt().add(baseName, obj.GetType(), obj, this.dynCenter);
            //                }
            //            }

            //            break;
            //        }

            //    case "Clear":
            //        {
            //            this.RootExt().clear();
            //            break;
            //        }

            //    case "Add new  root node":
            //        {
            //            this.RootExt().add("root", typeof(object), null/* TODO Change to default(_) if this is not a reference type */, this.dynCenter);
            //            break;
            //        }

            //    case "Add Results root node":
            //        {
            //            break;
            //        }

            //    case "Add DynClasses root node":
            //        {
            //            break;
            //        }

            //    case "Refresh":
            //        {
            //            Interaction.MsgBox("to be done");
            //            break;
            //        }

            //    case "Reload":
            //        {
            //            this.RootExt().reload();
            //            break;
            //        }
            //}
        }
        catch (Exception ex)
        {
            AW.PromptChoice(ex.Message);
        }
    }

    private static void LoadAssemblyFromDialog()
    {
        RuntimeAssemblyLoadResult result = AW.LoadAssemblyFromDialog();
        if (!result.Success && !string.Equals(result.ErrorMessage, "Canceled.", StringComparison.Ordinal))
        {
            AW.PromptChoice(result.ErrorMessage);
        }
    }

    private void AddStaticTypeRoot()
    {
        List<Type> types = GetStaticRootTypes();
        if (types.Count == 0)
        {
            AW.PromptChoice("No loaded public type found");
            return;
        }

        TypeSelectionItem selectedItem = AW.SelectOne<TypeSelectionItem>(
            "Select static type",
            HeaderFrame.CreateTypeSelectionItems(types));
        Type selectedType = selectedItem?.Type;
        if (selectedType is null)
        {
            return;
        }

        this.Nodes.AddRootHost(ObjectRootHostFactory.Create(ObjectRootSpec.ForStatic(selectedType, GetDefaultStaticRootName(selectedType))));
    }

    internal static List<Type> GetStaticRootTypes()
    {
        return RuntimeAssemblyCatalog.GetLoadableTypes()
            .Where(type => type is not null && type.IsVisible && !type.ContainsGenericParameters)
            .OrderBy(type => type.FullName ?? type.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    internal static string GetDefaultStaticRootName(Type type)
    {
        return type?.Name ?? "NoName";
    }

    private void ShowRootSaveResults(List<TreeRootSaveResult> results, string rootFolder)
    {
        string prompt = results.Any(result => !result.Success)
            ? TreeRootSerializationDialogText.SaveResultsFailurePrompt
            : TreeRootSerializationDialogText.SaveResultsSuccessPrompt;

        WinListDisplayer win = CreateRootSaveResultsWindow(results, prompt);
        if (win.ShowDialog().GetValueOrDefault() && win.ButtonClicked == TreeRootSerializationDialogText.OpenFolderButton)
        {
            TreeRootSaveResult selectedResult = win.SelectedItem as TreeRootSaveResult;
            OpenRootSaveFolder(TreeRootSaveResultFolderSelector.GetFolderToOpen(selectedResult, rootFolder));
        }
    }

    private static WinListDisplayer CreateRootSavePlanWindow(List<DynMemberProvider> rows)
    {
        WinListDisplayer win = new(
            rows,
            TreeRootSerializationDialogText.SavePlanPrompt,
            TreeRootSerializationDialogText.SavePlanTitle,
            TreeRootSerializationDialogText.SavePlanHostName,
            TreeRootSerializationDialogText.SaveSelectedButton);
        win.SelectAllItems();
        return win;
    }

    private static WinListDisplayer CreateRootSaveResultsWindow(List<TreeRootSaveResult> results, string prompt)
    {
        WinListDisplayer win = new(
            results,
            prompt,
            TreeRootSerializationDialogText.SaveResultsTitle,
            TreeRootSerializationDialogText.SaveResultsHostName,
            TreeRootSerializationDialogText.OpenFolderButton);
        win.SelectFirstItem();
        return win;
    }

    private static void OpenRootSaveFolder(string folder)
    {
        if (string.IsNullOrWhiteSpace(folder)) return;

        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = folder,
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            AW.PromptChoice(ex.Message);
        }
    }

    private List<string> ResolveSavePathConflicts(List<string> savePaths)
    {
        List<string> existingFiles = TreeRootSaveConflictResolver.FindExistingFiles(savePaths);
        if (existingFiles.Count == 0)
        {
            return savePaths;
        }

        WinListDisplayer win = CreateRootSaveConflictWindow(existingFiles);

        if (!win.ShowDialog().GetValueOrDefault())
        {
            return null;
        }

        return TreeRootSerializationDialogText.ResolveConflictChoice(win.ButtonClicked, savePaths);
    }

    private static WinListDisplayer CreateRootSaveConflictWindow(List<string> existingFiles)
    {
        return new WinListDisplayer(
            existingFiles,
            TreeRootSerializationDialogText.ConflictPrompt,
            TreeRootSerializationDialogText.ConflictTitle,
            TreeRootSerializationDialogText.ConflictHostName,
            TreeRootSerializationDialogText.OverwriteAllButton,
            TreeRootSerializationDialogText.AutoSuffixAllButton);
    }

    private string SelectRootSaveFolder()
    {
        Forms.FolderBrowserDialog dialog = new()
        {
            Description = TreeRootSerializationDialogText.SelectFolderDescription,
            UseDescriptionForTitle = true
        };

        return dialog.ShowDialog() == Forms.DialogResult.OK ? dialog.SelectedPath : null;
    }

    private void LoadSerializedRoots()
    {
        try
        {
            Microsoft.Win32.OpenFileDialog dlg = new Microsoft.Win32.OpenFileDialog
            {
                Filter = "Serialization Files|*.ser|All Files|*.*",
                Multiselect = true
            };

            if (!dlg.ShowDialog().GetValueOrDefault())
            {
                return;
            }

            List<TreeRootLoadResult> results = TreeRootSerializationService.LoadRoots(dlg.FileNames);
            foreach (TreeRootLoadResult result in results.Where(r => r.Success && r.Host is not null))
            {
                this.Nodes.AddRootHost(result.Host);
            }

            TreeRootLoadResultHistoryPublisher.PublishSuccessfulLoads(results);
            if (results.Any(result => !result.Success))
            {
                ShowRootLoadResults(results.Where(result => !result.Success).ToList());
            }
        }
        catch (Exception ex)
        {
            AW.PromptChoice(ex.Message);
        }
    }

    private void ShowRootLoadResults(List<TreeRootLoadResult> results)
    {
        string prompt = results.Any(result => !result.Success)
            ? TreeRootSerializationDialogText.LoadResultsFailurePrompt
            : TreeRootSerializationDialogText.LoadResultsSuccessPrompt;

        WinListDisplayer win = CreateRootLoadResultsWindow(results, prompt);
        win.Show();
    }

    private static WinListDisplayer CreateRootLoadResultsWindow(List<TreeRootLoadResult> results, string prompt)
    {
        WinListDisplayer win = new(
            results,
            prompt,
            TreeRootSerializationDialogText.LoadResultsTitle,
            TreeRootSerializationDialogText.LoadResultsHostName);
        win.SelectFirstItem();
        return win;
    }

    private void AddResultHistoryRoot()
    {
        DynHost host = ResultHistoryRootHostFactory.Create();
        this.Nodes.AddRootHost(host);
    }

    private void RefreshRootNodes()
    {
        foreach (NodeDisplayer node in this.tvMain.Items)
        {
            node.Display();
        }
    }

    private void miTest_Click(object sender, RoutedEventArgs e)
    {
        this.Nodes.AddRootData(DemoPersonSamples.CreatePeople());
        DynHost host = new(new object(), typeof(object))
        {
            DefDp = new NameDynProperty("Extension Member Demo", typeof(object))
        };
        host.AddExtensionMember("", new AttachedValueDynProperty("FirstName", "", typeof(string)));
        host.AddExtensionMember("", new AttachedValueDynProperty("Age", 0, typeof(int)));
        this.Nodes.AddRootHost(host);
    }

    //private void stackDynMethod_Click(object sender, RoutedEventArgs e)
    //{
    //    try
    //    {
    //        Button bttn1 = (Button)e.OriginalSource;
    //        DynMethod dm = (DynMethod)bttn1.Tag;
    //        object r = dm.invoke(null, Array.Empty<object>());
    //    }
    //    catch (Exception e1)
    //    {
    //        AW.PromptChoice(e1.Message);
    //    }
    //}

    private void miDynamic_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            MenuItem mi1 = (MenuItem)e.OriginalSource;
            DynMethod dm = (DynMethod)mi1.Tag;
            if (dm is not null)
            {
                InvokeStaticMethod(dm);
            }
        }
        catch (Exception e1)
        {
            AW.PromptChoice(e1.Message);
        }
    }

    private void cmenuTreeView_Click(object sender, RoutedEventArgs e)
    {
        MenuItem cmi = (MenuItem)e.OriginalSource;
        switch (cmi.Name)
        {
            case nameof(cmiRestoreDefaultDisplaySettings):
                this.DisplaySettings = new DisplaySettings();
                break;
            case nameof(cmiNewTreeDisplayerWindow):
                WinTreeDisplayer win1 = new();
                win1.Show();
                break;
            default:
                break;
        }
    }

    private void tbarStaticInLineMethods_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Button bttn1 = (Button)e.OriginalSource;
            DynMethod dm = (DynMethod)bttn1.Tag;
            InvokeStaticMethod(dm);
        }
        catch (Exception e1)
        {
            AW.PromptChoice(e1.Message);
        }
    }

    private void InvokeStaticMethod(DynMethod method)
    {
        object result = InvocationService.Invoke(null, method, Array.Empty<object>(), publishResult: false);
        ResultHistoryService.Current.Insert(0, new RunResult(method, result));
    }

    public void AddStaticInLineMethod(DynMethod dm, string displayText = null, string tooltip = null)
    {
        Button button1 = new() { Content = string.IsNullOrEmpty(displayText) ? dm.Name : displayText, Tag = dm };
        button1.Background = Brushes.LightGray;
        if (!string.IsNullOrEmpty(tooltip)) button1.ToolTip = tooltip;
        button1.Click += this.tbarStaticInLineMethods_Click;
        tbarStaticInLineMethods.Items.Add(button1);
        this.tbarStaticInLineMethods.Visibility = Visibility.Visible;
    }

}

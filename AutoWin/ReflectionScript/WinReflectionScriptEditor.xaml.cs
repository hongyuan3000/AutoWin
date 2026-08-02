using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using AutoWin.Display;
using AutoWin.Display.Support.Demos;
using AutoWin.DynType;
using Microsoft.Win32;

namespace AutoWin.ReflectionScript;

public partial class WinReflectionScriptEditor : Window
{
    private const string EditorTitle = "ReflectionScript Editor";
    private const string TestValuesHelpComment = "// Test values are assigned before the script runs and are not saved to the EM.";
    private static readonly Brush ErrorTextBrush = CreateFrozenBrush(Color.FromRgb(180, 35, 24));
    private readonly ReflectionScriptExtensionMemberEditorService extensionMemberEditorService = new();
    private readonly ReflectionScriptAccessPolicySummary accessPolicySummary = new();
    private readonly ReflectionScriptAccessPolicyEditorService accessPolicyEditorService = new();
    private readonly ReflectionScriptExtensionMemberPeerShareService extensionMemberPeerShareService = new();
    private readonly ReflectionScriptAiPromptService aiPromptService = new();
    private readonly ReflectionScriptCompletionService completionService = new();
    private readonly ReflectionScriptEditorInferenceService editorInferenceService = new();
    private readonly ReflectionScriptEditorRunService editorRunService = new();
    private readonly ReflectionScriptEditorMemberDraftService memberDraftService = new();
    private readonly ReflectionScriptPrototypePackageService prototypePackageService = new();
    private readonly ReflectionScriptPrototypePromotionLifecycleService prototypePromotionLifecycleService = new();
    private readonly Dictionary<string, Type> editorVariableTypes = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Type> scriptInferredVariableTypes = new(StringComparer.Ordinal);
    private readonly Dictionary<Type, ReflectionScriptTypeAccessResult> clrTypeAccessCache = new();
    private readonly Dictionary<string, string> memberTestAssignments = new(StringComparer.Ordinal);
    private ReflectionScriptAnalysisResult currentScriptAnalysis;
    private string currentExtensionMemberKey;
    private string currentScriptDiagnosticText = "Diagnostics: OK";
    private string savedScriptSnapshot = "";
    private string cachedInferenceSource;
    private int cachedInferenceCaret = -1;
    private Dictionary<string, Type> cachedInferenceTypes;
    private bool addReturnToRunResult = true;
    private bool showCompletionDiagnostics;
    private TextBox lastRunErrorTextBox;
    private int? lastRunErrorIndex;
    private int lastRunErrorSelectionLength;
    private Type lastCompiledPrototypeType;
    private string lastCompiledPrototypePackagePath = "";
    private ReflectionScriptEditableMember pendingDraftMember;
    private string pendingDraftSaveHostPath = DynHost.CurrentHostExtensionPath;
    private readonly List<TemporaryScriptDraft> temporaryDrafts = [];
    private TemporaryScriptDraft currentTemporaryDraft;
    private int nextTemporaryDraftNumber = 1;
    private bool suppressMemberSelectionChange;
    private bool closeConfirmed;

    public WinReflectionScriptEditor(DynHost host = null)
    {
        InitializeComponent();
        this.Host = host ?? new DynHost(new object(), typeof(object));
        this.Context = ReflectionScriptExecutionRequestFactory.Create(this.Host, "").Context;
        this.txtScript.PreviewKeyDown += txtScript_PreviewKeyDown;
        this.txtScript.KeyDown += txtScript_KeyDown;
        this.txtScript.KeyUp += txtScript_KeyUp;
        RefreshHostSummary();
        RefreshScriptMemberList();
        CreateTemporaryDraft("return this", select: true);
        RefreshScriptDiagnostics();
        RefreshPolicyView();
        RefreshReceptorView();
        RefreshNoHintsState();
    }

    public DynHost Host { get; }

    public ReflectionScriptContext Context { get; }

    public event EventHandler SavedExtensionMember;

    public string Script
    {
        get => this.txtScript.Text;
        set => this.txtScript.Text = value ?? "";
    }

    public void OpenMemberDraft(ReflectionScriptEditableMember member, string saveHostPath = null, string message = null)
    {
        ArgumentNullException.ThrowIfNull(member);
        CaptureCurrentTestAssignments();
        TemporaryScriptDraft draft = new(
            "[not member " + this.nextTemporaryDraftNumber++ + "]",
            member.Source ?? "",
            member,
            string.IsNullOrWhiteSpace(saveHostPath)
            ? DynHost.CurrentHostExtensionPath
            : saveHostPath);
        this.temporaryDrafts.Add(draft);
        LoadTemporaryDraft(draft);
        RefreshScriptMemberList();
        ShowEditorMessage(message ?? "Draft EM opened. Review and use Save As to create it.");
    }

    internal IReadOnlyDictionary<string, Type> GetInferredVariableTypesForTests(string source)
    {
        this.txtScript.Text = source ?? "";
        this.txtScript.CaretIndex = this.txtScript.Text.Length;
        RefreshScriptDiagnostics();
        RefreshScriptInferredVariableTypes();
        return new Dictionary<string, Type>(this.scriptInferredVariableTypes, StringComparer.Ordinal);
    }

    internal string[] GetHintTextsForTests(string source)
    {
        this.txtScript.Text = source ?? "";
        this.txtScript.CaretIndex = this.txtScript.Text.Length;
        RefreshScriptDiagnostics();
        RefreshHints();
        return this.lboxHints.Items
            .Cast<object>()
            .Select(item => item.ToString() ?? "")
            .ToArray();
    }

    internal string[] GetHintInsertTextsForTests(string source)
    {
        this.txtScript.Text = source ?? "";
        this.txtScript.CaretIndex = this.txtScript.Text.Length;
        RefreshScriptDiagnostics();
        RefreshHints();
        return this.lboxHints.Items
            .OfType<ReflectionScriptHint>()
            .Select(item => item.InsertText)
            .ToArray();
    }

    internal string[] GetDocumentNamesForTests()
    {
        return this.comboScriptMembers.Items
            .OfType<ScriptMemberListItem>()
            .Select(item => item.DisplayName)
            .ToArray();
    }

    internal void CreateTemporaryDraftForTests()
    {
        CreateTemporaryDraft("return this", select: true);
    }

    internal string GetDiagnosticsTextForTests(string source)
    {
        this.txtScript.Text = source ?? "";
        this.txtScript.CaretIndex = this.txtScript.Text.Length;
        RefreshScriptDiagnostics();
        return this.blockDiagnostics.Text ?? "";
    }

    internal string GetTestAssignmentsTextForTests()
    {
        return this.txtTestAssignments.Text;
    }

    internal static (string Text, bool IsActive)[] ParseSignatureHelpSegmentsForTests(string text)
    {
        return ParseSignatureHelpSegments(text).ToArray();
    }

    private void bttnRun_Click(object sender, RoutedEventArgs e)
    {
        RunScript(this.txtScript.Text);
    }

    private void bttnRunSelection_Click(object sender, RoutedEventArgs e)
    {
        RunSelectedOrCurrentLine();
    }

    private void bttnClearOutput_Click(object sender, RoutedEventArgs e)
    {
        SetOutputText("");
    }

    private void bttnCopyOutput_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(this.txtOutput.Text))
        {
            MessageBox.Show(this, "Output is empty.", "ReflectionScript Editor", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        Clipboard.SetText(this.txtOutput.Text);
    }

    private void bttnCopyResults_Click(object sender, RoutedEventArgs e)
    {
        if (ResultHistoryService.Current.GetSnapshot().Count == 0)
        {
            MessageBox.Show(this, "RunResult clipboard is empty.", "ReflectionScript Editor", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        Clipboard.SetText(ReflectionScriptRunResultClipboardFormatter.Format(ResultHistoryService.Current));
    }

    private void bttnAddReturnToResults_Click(object sender, RoutedEventArgs e)
    {
        this.addReturnToRunResult = !this.addReturnToRunResult;
        RefreshAddReturnToResultsVisual();
    }

    private void bttnClearResults_Click(object sender, RoutedEventArgs e)
    {
        ResultHistoryService.Current.Clear();
        ShowEditorMessage("RunResult clipboard cleared.");
    }

    private void bttnSetMaxResults_Click(object sender, RoutedEventArgs e)
    {
        string input = Microsoft.VisualBasic.Interaction.InputBox(
            "Maximum number of shared RunResult entries to keep:",
            "ReflectionScript Editor",
            ResultHistoryService.Current.MaxResults.ToString(System.Globalization.CultureInfo.InvariantCulture));
        if (string.IsNullOrWhiteSpace(input))
        {
            return;
        }

        if (!int.TryParse(input, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out int value)
            || value < 1)
        {
            MessageBox.Show(this, "Max Results must be a positive integer.", "ReflectionScript Editor", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        ResultHistoryService.Current.MaxResults = value;
        ShowEditorMessage("Max RunResult entries set to " + ResultHistoryService.Current.MaxResults + ".");
    }

    private void bttnCopyDiagnostics_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(this.blockDiagnostics.Text))
        {
            MessageBox.Show(this, "Diagnostics are empty.", "ReflectionScript Editor", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        Clipboard.SetText(this.blockDiagnostics.Text);
    }

    private void bttnOpenManual_Click(object sender, RoutedEventArgs e)
    {
        ReflectionScriptManualExcerptService manualService = new();
        if (!manualService.TryGetManualPath(out string manualPath))
        {
            ShowEditorMessage("Error: ReflectionScriptManual.md was not found.");
            return;
        }

        Process.Start(new ProcessStartInfo(manualPath)
        {
            UseShellExecute = true
        });
    }

    private void bttnShowFind_Click(object sender, RoutedEventArgs e)
    {
        FocusFindBox();
    }

    private void bttnCloseFind_Click(object sender, RoutedEventArgs e)
    {
        HideFindBox();
    }

    private void bttnFindNext_Click(object sender, RoutedEventArgs e)
    {
        FindScriptText(forward: true);
    }

    private void bttnFindPrevious_Click(object sender, RoutedEventArgs e)
    {
        FindScriptText(forward: false);
    }

    private void bttnGoToError_Click(object sender, RoutedEventArgs e)
    {
        GoToLastRunError();
    }

    private void txtFind_TextChanged(object sender, TextChangedEventArgs e)
    {
        RefreshFindStatus();
    }

    private void checkFindCase_Changed(object sender, RoutedEventArgs e)
    {
        RefreshFindStatus();
    }

    private void txtFind_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            FindScriptText(forward: Keyboard.Modifiers != ModifierKeys.Shift);
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            HideFindBox();
            e.Handled = true;
        }
        else if (e.Key == Key.F3)
        {
            FindScriptText(forward: Keyboard.Modifiers != ModifierKeys.Shift);
            e.Handled = true;
        }
    }

    private void signatureHelp_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (this.borderSignatureHelp.Visibility != Visibility.Visible)
        {
            return;
        }

        if (e.Delta < 0)
        {
            this.blockSignatureHelp.LineDown();
        }
        else
        {
            this.blockSignatureHelp.LineUp();
        }

        e.Handled = true;
    }

    private void signatureHelp_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Down)
        {
            this.blockSignatureHelp.LineDown();
            e.Handled = true;
        }
        else if (e.Key == Key.Up)
        {
            this.blockSignatureHelp.LineUp();
            e.Handled = true;
        }
        else if (e.Key == Key.PageDown)
        {
            this.blockSignatureHelp.PageDown();
            e.Handled = true;
        }
        else if (e.Key == Key.PageUp)
        {
            this.blockSignatureHelp.PageUp();
            e.Handled = true;
        }
    }

    private void bttnApplyPolicyPreset_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            ReflectionScriptAccessPolicyPreset preset = GetSelectedPolicyPreset();
            string message = this.accessPolicyEditorService.Apply(this.Host, this.Context, preset);
            ClearPolicyDerivedCaches();
            RefreshHints();
            RefreshHostSummary();
            RefreshPolicyView();
            ShowEditorMessage(message);
        }
        catch (Exception ex)
        {
            ShowEditorMessage("Error: " + ex.Message);
        }
    }

    private void bttnCopyPolicyJson_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Clipboard.SetText(ReflectionScriptAccessPolicyJson.Export(this.Host, this.Context.AccessPolicy));
            ShowEditorMessage("Policy JSON copied to clipboard.");
        }
        catch (Exception ex)
        {
            ShowEditorMessage("Error: " + ex.Message);
        }
    }

    private void bttnAllowPolicyRead_Click(object sender, RoutedEventArgs e)
    {
        ApplySelectedPolicyRule(ReflectionScriptAccessCapability.Read);
    }

    private void bttnAllowPolicyReadWrite_Click(object sender, RoutedEventArgs e)
    {
        ApplySelectedPolicyRule(ReflectionScriptAccessCapability.Read | ReflectionScriptAccessCapability.Write);
    }

    private void bttnAllowPolicyExecute_Click(object sender, RoutedEventArgs e)
    {
        ApplySelectedPolicyRule(ReflectionScriptAccessCapability.Execute);
    }

    private void bttnAllowPolicyPeerShare_Click(object sender, RoutedEventArgs e)
    {
        ApplySelectedPolicyRule(ReflectionScriptAccessCapability.PeerShare);
    }

    private void bttnRemovePolicyRule_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            ReflectionScriptPolicyLineTarget target = GetSelectedPolicyLineTarget();
            string message = this.accessPolicyEditorService.RemoveDynRule(this.Host, this.Context, target.Scope, target.MemberName);
            RefreshAfterPolicyEdit(message);
        }
        catch (Exception ex)
        {
            ShowEditorMessage("Error: " + ex.Message);
        }
    }

    private void bttnAddAppLaunchRule_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            string appRule = GetTypedAppLaunchRule();
            ReflectionScriptAppLaunchArgumentMode argumentMode = GetSelectedAppLaunchArgumentMode();
            if (argumentMode == ReflectionScriptAppLaunchArgumentMode.AnyArguments
                && this.accessPolicyEditorService.IsRiskyAnyArgumentsApp(appRule)
                && MessageBox.Show(
                    this,
                    this.accessPolicyEditorService.BuildRiskyAnyArgumentsWarning(appRule) + Environment.NewLine + Environment.NewLine + "Add this Any Args app rule?",
                    "ReflectionScript App Launch Policy",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Warning) != MessageBoxResult.Yes)
            {
                ShowEditorMessage("App launch rule canceled.");
                return;
            }

            string message = this.accessPolicyEditorService.AllowAppLaunchRule(
                this.Host,
                this.Context,
                appRule,
                argumentMode,
                this.txtAppLaunchArguments.Text);
            RefreshAfterPolicyEdit(message);
        }
        catch (Exception ex)
        {
            ShowEditorMessage("Error: " + ex.Message);
        }
    }

    private void bttnRemoveAppLaunchRule_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            string appRule = GetTypedOrSelectedAppLaunchRule();
            string message = this.accessPolicyEditorService.RemoveAppLaunchRule(this.Host, this.Context, appRule);
            RefreshAfterPolicyEdit(message);
        }
        catch (Exception ex)
        {
            ShowEditorMessage("Error: " + ex.Message);
        }
    }

    private void bttnTestAppLaunchRule_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            string appRule = GetTypedOrSelectedAppLaunchRule();
            ReflectionScriptAppLaunchDecision decision =
                this.accessPolicyEditorService.TestAppLaunchRule(this.Host, this.Context, appRule, this.txtAppLaunchArguments.Text);
            ShowEditorMessage(this.accessPolicyEditorService.FormatAppLaunchDecision(decision));
        }
        catch (Exception ex)
        {
            ShowEditorMessage("Error: " + ex.Message);
        }
    }

    private void bttnAppNoArgsPreset_Click(object sender, RoutedEventArgs e)
    {
        SetAppLaunchArgumentMode(ReflectionScriptAppLaunchArgumentMode.NoArguments);
        this.txtAppLaunchArguments.Text = "";
        ShowEditorMessage("App argument policy preset: No Args.");
    }

    private void bttnAppArgsStartPreset_Click(object sender, RoutedEventArgs e)
    {
        SetAppLaunchArgumentMode(ReflectionScriptAppLaunchArgumentMode.StartsWith);
        ShowEditorMessage("App argument policy preset: Args Start. Use the argument/prefix box for the required prefix.");
    }

    private void bttnShowAppLaunchAudit_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            ReflectionScriptAppLauncher launcher = new(this.Host, this.Context.AccessPolicy);
            ShowEditorMessage(this.accessPolicyEditorService.FormatAppLaunchAuditReport(launcher.GetAudit()));
        }
        catch (Exception ex)
        {
            ShowEditorMessage("Error: " + ex.Message);
        }
    }

    private void bttnClearAppLaunchAudit_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            ReflectionScriptAppLauncher launcher = new(this.Host, this.Context.AccessPolicy);
            int count = launcher.ClearAudit();
            ShowEditorMessage("Cleared app launch audit entries: " + count + ".");
        }
        catch (Exception ex)
        {
            ShowEditorMessage("Error: " + ex.Message);
        }
    }

    private void bttnLoadPolicyJson_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            string json = Clipboard.ContainsText() ? Clipboard.GetText() : "";
            LoadPolicyJson(json);
            ShowEditorMessage("Loaded policy JSON from clipboard.");
        }
        catch (Exception ex)
        {
            ShowEditorMessage("Error: " + ex.Message);
        }
    }

    private void bttnSavePolicyFile_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            SaveFileDialog dialog = CreatePolicySaveDialog();
            if (dialog.ShowDialog(this) != true)
            {
                return;
            }

            File.WriteAllText(dialog.FileName, ReflectionScriptAccessPolicyJson.Export(this.Host, this.Context.AccessPolicy));
            ShowEditorMessage("Saved policy JSON: " + dialog.FileName);
        }
        catch (Exception ex)
        {
            ShowEditorMessage("Error: " + ex.Message);
        }
    }

    private void bttnLoadPolicyFile_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            OpenFileDialog dialog = CreatePolicyOpenDialog();
            if (dialog.ShowDialog(this) != true)
            {
                return;
            }

            LoadPolicyJson(File.ReadAllText(dialog.FileName));
            ShowEditorMessage("Loaded policy JSON: " + dialog.FileName);
        }
        catch (Exception ex)
        {
            ShowEditorMessage("Error: " + ex.Message);
        }
    }

    private void bttnShareExtensionMembers_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            int count = this.extensionMemberPeerShareService.ExportPublicExtensionMembers(
                this.Host,
                this.Context.AccessPolicy).Count;
            Clipboard.SetText(this.extensionMemberPeerShareService.ExportPublicExtensionMembersJson(
                this.Host,
                this.Context.AccessPolicy));
            ShowEditorMessage("Shared ReflectionScript EM code clones to clipboard. Count: " + count + ".");
        }
        catch (Exception ex)
        {
            ShowEditorMessage("Error: " + ex.Message);
        }
    }

    private void bttnReceiveExtensionMembers_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            string json = Clipboard.ContainsText() ? Clipboard.GetText() : "";
            IReadOnlyList<ReflectionScriptExtensionMemberPeerSharePreviewItem> previewItems =
                this.extensionMemberPeerShareService.PreviewImportExtensionMembersJson(
                    this.Host,
                    json,
                    this.Context.AccessPolicy);
            WinReflectionScriptPeerShareImportPreview previewWindow = new(previewItems)
            {
                Owner = this
            };
            if (previewWindow.ShowDialog() != true)
            {
                ShowEditorMessage("Receive EM canceled.");
                return;
            }

            ReflectionScriptResult dependencyResult = this.extensionMemberPeerShareService.ValidateImportSelection(
                this.Host,
                previewWindow.SelectedMembers);
            if (!dependencyResult.Success)
            {
                ShowEditorMessage("Error: " + dependencyResult.ErrorMessage);
                return;
            }

            ReflectionScriptExtensionMemberPeerShareResult result = this.extensionMemberPeerShareService.ImportPublicExtensionMembersDetailed(
                this.Host,
                previewWindow.SelectedMembers,
                this.Context.AccessPolicy);
            RefreshScriptMemberList();
            ClearPolicyDerivedCaches();
            RefreshHints();
            RefreshHostSummary();
            RefreshPolicyView();
            RefreshReceptorView();
            this.SavedExtensionMember?.Invoke(this, EventArgs.Empty);
            ShowEditorMessage("Received EM clones. " + FormatPeerShareResult(result));
        }
        catch (Exception ex)
        {
            ShowEditorMessage("Error: " + ex.Message);
        }
    }

    private void comboScriptMembers_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (this.suppressMemberSelectionChange
            || this.comboScriptMembers.SelectedItem is not ScriptMemberListItem selected
            || IsCurrentDocument(selected))
        {
            return;
        }

        if (!ConfirmCurrentDocumentChange("open " + selected.DisplayName))
        {
            SelectCurrentDocumentInCombo();
            return;
        }

        if (selected.Draft is not null)
        {
            LoadTemporaryDraft(selected.Draft);
        }
        else if (!string.IsNullOrWhiteSpace(selected.Key))
        {
            OpenScriptMember(selected.Key);
        }

        RefreshMemberInfo();
    }

    private void bttnNewMember_Click(object sender, RoutedEventArgs e)
    {
        if (!ConfirmCurrentDocumentChange("create a new script"))
        {
            return;
        }

        CreateTemporaryDraft("return this", select: true);
        ShowEditorMessage("Created " + this.currentTemporaryDraft.Name + ". It will be discarded when this editor closes unless saved as an EM.");
    }

    private void bttnShowHostTree_Click(object sender, RoutedEventArgs e)
    {
        WinTreeDisplayer window = TreeWindowFactory.CreateForHost(this.Host, settings: null);
        window.Owner = this;
        window.Show();
    }

    private void bttnRefreshReceptor_Click(object sender, RoutedEventArgs e)
    {
        RefreshReceptorView();
    }

    private void bttnShowReceptorSafetyReport_Click(object sender, RoutedEventArgs e)
    {
        if (!TryGetSelectedReceptorOffer(out ReceptorOfferListItem item))
        {
            return;
        }

        try
        {
            string report = CreateEmReceptor().GetSafetyReport(item.OfferId);
            this.txtReceptorReport.Text = report;
            ShowEditorMessage("Generated EM receptor safety report.");
        }
        catch (Exception ex)
        {
            ShowEditorMessage("Error: " + ex.Message);
        }
    }

    private void bttnAcceptReceptorOffer_Click(object sender, RoutedEventArgs e)
    {
        if (!TryGetSelectedReceptorOffer(out ReceptorOfferListItem item))
        {
            return;
        }

        try
        {
            ReflectionScriptExtensionMemberPeerShareResult result = CreateEmReceptor().Accept(item.OfferId);
            RefreshScriptMemberList();
            ClearPolicyDerivedCaches();
            RefreshHints();
            RefreshHostSummary();
            RefreshPolicyView();
            RefreshReceptorView(item.OfferId);
            this.SavedExtensionMember?.Invoke(this, EventArgs.Empty);
            ShowEditorMessage("Accepted EM receptor offer. " + FormatPeerShareResult(result));
        }
        catch (Exception ex)
        {
            ShowEditorMessage("Error: " + ex.Message);
        }
    }

    private void bttnTryRunReceptorOffer_Click(object sender, RoutedEventArgs e)
    {
        if (!TryGetSelectedReceptorOffer(out ReceptorOfferListItem item))
        {
            return;
        }

        try
        {
            ReflectionScriptExtensionMemberOffer offer = CreateEmReceptor().Get(item.OfferId);
            string defaultMember = offer?.Members?.FirstOrDefault()?.Key ?? "";
            defaultMember = DynHost.GetExtensionMemberLocalName(defaultMember);
            string memberName = Microsoft.VisualBasic.Interaction.InputBox(
                "Member to trial-run from the selected offer:",
                "ReflectionScript Receptor Trial",
                defaultMember);
            if (string.IsNullOrWhiteSpace(memberName))
            {
                ShowEditorMessage("Try Run canceled.");
                return;
            }

            MessageBoxResult overrideResult = MessageBox.Show(
                this,
                "Allow data-type compatibility override for this trial run?",
                "ReflectionScript Receptor Trial",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);
            ReflectionScriptExtensionMemberTrialResult result = overrideResult == MessageBoxResult.Yes
                ? CreateEmReceptor().TryRunWithCompatibilityOverride(item.OfferId, memberName.Trim())
                : CreateEmReceptor().TryRun(item.OfferId, memberName.Trim());
            RefreshReceptorView(item.OfferId);
            ShowEditorMessage(ReflectionScriptReceptorPresenter.FormatTrialResult(result));
        }
        catch (Exception ex)
        {
            ShowEditorMessage("Error: " + ex.Message);
        }
    }

    private void bttnRejectReceptorOffer_Click(object sender, RoutedEventArgs e)
    {
        if (!TryGetSelectedReceptorOffer(out ReceptorOfferListItem item))
        {
            return;
        }

        bool rejected = CreateEmReceptor().Reject(item.OfferId, "Rejected from editor.");
        RefreshReceptorView(item.OfferId);
        ShowEditorMessage(rejected ? "Rejected EM receptor offer." : "EM receptor offer not found.");
    }

    private void bttnRemoveReceptorOffer_Click(object sender, RoutedEventArgs e)
    {
        if (!TryGetSelectedReceptorOffer(out ReceptorOfferListItem item))
        {
            return;
        }

        bool removed = CreateEmReceptor().Remove(item.OfferId);
        RefreshReceptorView();
        ShowEditorMessage(removed ? "Removed EM receptor offer." : "EM receptor offer not found.");
    }

    private void bttnClearReceptorOffers_Click(object sender, RoutedEventArgs e)
    {
        CreateEmReceptor().Clear();
        RefreshReceptorView();
        ShowEditorMessage("Cleared EM receptor offers.");
    }

    private void lboxReceptorOffers_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        RefreshSelectedReceptorOfferReport();
    }

    private void bttnReclassifyMainFork_Click(object sender, RoutedEventArgs e)
    {
        if (!TryGetSelectedScriptMemberKey(out string key))
        {
            return;
        }

        string localName = DynHost.GetExtensionMemberLocalName(key);
        ReflectionScriptExtensionMemberIdentity identity = ReflectionScriptExtensionMemberIdentity.Parse(localName);
        string defaultForkName = CreateSuggestedForkName(identity.RootName);
        string forkName = Microsoft.VisualBasic.Interaction.InputBox(
            "Rename selected main-fork EM into an explicit fork.\n\n"
            + "Current: " + key + "\n"
            + "Example result: " + identity.RootName + "__" + defaultForkName,
            "Reclassify Main Fork",
            defaultForkName);
        if (string.IsNullOrWhiteSpace(forkName))
        {
            ShowEditorMessage("Reclassify main fork canceled.");
            return;
        }

        if (!this.extensionMemberEditorService.TryReclassifyMainFork(
            this.Host,
            key,
            forkName,
            out ReflectionScriptEditableMember saved,
            out string errorMessage))
        {
            ShowEditorMessage("Error: " + errorMessage);
            return;
        }

        if (string.Equals(this.currentExtensionMemberKey, key, StringComparison.Ordinal))
        {
            SetEditorMember(saved, updateScriptText: false);
        }

        RefreshScriptMemberList(saved.ExtensionMemberKey);
        RefreshScriptDiagnostics();
        RefreshHints();
        RefreshHostSummary();
        RefreshPolicyView();
        ShowEditorMessage("Reclassified EM fork: " + key + " -> " + saved.ExtensionMemberKey);
        this.SavedExtensionMember?.Invoke(this, EventArgs.Empty);
    }

    private void bttnIdentityReport_Click(object sender, RoutedEventArgs e)
    {
        ShowEditorMessage(this.extensionMemberEditorService.CreateIdentityReport(this.Host));
    }

    private bool TryGetSelectedScriptMemberKey(out string key)
    {
        key = (this.comboScriptMembers.SelectedItem as ScriptMemberListItem)?.Key;
        if (!string.IsNullOrWhiteSpace(key))
        {
            return true;
        }

        ShowEditorMessage("Select a saved ReflectionScript extension member.");
        return false;
    }

    private void bttnSaveToMember_Click(object sender, RoutedEventArgs e)
    {
        if (!CanSaveCurrentScript())
        {
            return;
        }

        List<ScriptMemberListItem> destinations = this.extensionMemberEditorService.ListScriptMembers(this.Host)
            .Select(member => new ScriptMemberListItem(member))
            .ToList();
        ScriptMemberListItem destination = AW.SelectOne<ScriptMemberListItem>(
            "Select the existing ReflectionScript member to replace.",
            destinations);
        string key = destination?.Key;
        if (string.IsNullOrWhiteSpace(key))
        {
            ShowEditorMessage("Save To canceled.");
            return;
        }

        try
        {
            if (!this.extensionMemberEditorService.TryLoad(this.Host, key, out ReflectionScriptEditableMember existingMember, out string loadError))
            {
                ShowEditorMessage("Error: " + loadError);
                return;
            }

            ReflectionScriptMemberMetadataEditModel model = this.extensionMemberEditorService.CreateMetadataModel(this.Host, existingMember);
            this.extensionMemberEditorService.ApplyDependencySuggestions(this.Host, model, this.txtScript.Text);
            WinReflectionScriptMemberMetadataEditor metadataEditor = new(model)
            {
                Owner = this
            };
            if (metadataEditor.ShowDialog() != true)
            {
                return;
            }

            if (!string.Equals(model.Name?.Trim(), existingMember.Name, StringComparison.Ordinal))
            {
                ShowEditorMessage("Save To cannot rename a member. Use Save As for a new member name.");
                return;
            }

            if (!this.extensionMemberEditorService.TryCreateEditableMember(
                this.Host,
                model,
                this.txtScript.Text,
                out ReflectionScriptEditableMember member,
                out string errorMessage))
            {
                ShowEditorMessage("Error: " + errorMessage);
                return;
            }

            ReflectionScriptResult dependencyResult = this.extensionMemberEditorService.ValidateEditableMemberDependencies(this.Host, member);
            if (!dependencyResult.Success)
            {
                ShowEditorMessage("Dependency error: " + dependencyResult.DisplayErrorMessage);
                return;
            }

            ReflectionScriptEditableMember saved = this.extensionMemberEditorService.SaveAsDerivedFrom(
                this.Host,
                DynHost.GetExtensionMemberHostPath(key),
                member,
                key,
                "ScriptCodeEdit");
            TemporaryScriptDraft savedDraft = this.currentTemporaryDraft;
            SetEditorMember(saved, updateScriptText: false);
            if (savedDraft is not null)
            {
                this.temporaryDrafts.Remove(savedDraft);
                this.currentTemporaryDraft = null;
            }
            this.pendingDraftMember = null;
            this.pendingDraftSaveHostPath = DynHost.CurrentHostExtensionPath;
            MarkScriptClean();
            RefreshScriptMemberList(saved.ExtensionMemberKey);
            ShowEditorMessage("Saved: " + saved.ExtensionMemberKey);
            this.SavedExtensionMember?.Invoke(this, EventArgs.Empty);
            RefreshHints();
            RefreshHostSummary();
            RefreshPolicyView();
        }
        catch (Exception ex)
        {
            ShowEditorMessage("Error: " + ex.Message);
        }
    }

    private void bttnSaveMember_Click(object sender, RoutedEventArgs e)
    {
        SaveCurrentMemberSource();
    }

    private void SaveCurrentMemberSource()
    {
        if (!CanSaveCurrentScript())
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(this.currentExtensionMemberKey))
        {
            bttnSaveAsMember_Click(this, new RoutedEventArgs());
            return;
        }

        try
        {
            ReflectionScriptEditableMember saved = this.extensionMemberEditorService.SaveSource(
                this.Host,
                this.currentExtensionMemberKey,
                this.txtScript.Text);
            SetEditorMember(saved, updateScriptText: false);
            MarkScriptClean();
            RefreshScriptMemberList(saved.ExtensionMemberKey);
            ShowEditorMessage("Saved: " + saved.ExtensionMemberKey);
            this.SavedExtensionMember?.Invoke(this, EventArgs.Empty);
            RefreshHints();
            RefreshHostSummary();
            RefreshPolicyView();
        }
        catch (Exception ex)
        {
            ShowEditorMessage("Error: " + ex.Message);
        }
    }

    private void bttnSaveAsMember_Click(object sender, RoutedEventArgs e)
    {
        if (!CanSaveCurrentScript())
        {
            return;
        }

        try
        {
            ReflectionScriptMemberMetadataEditModel model;
            string saveHostPath;
            if (this.pendingDraftMember is not null && string.IsNullOrWhiteSpace(this.currentExtensionMemberKey))
            {
                saveHostPath = this.pendingDraftSaveHostPath;
                model = this.extensionMemberEditorService.CreateMetadataModel(this.Host, this.pendingDraftMember);
            }
            else
            {
                model = this.memberDraftService.CreateSaveAsMetadataModel(
                    this.Host,
                    this.currentExtensionMemberKey,
                    this.extensionMemberEditorService,
                    out saveHostPath);
            }

            this.extensionMemberEditorService.ApplyDependencySuggestions(this.Host, model, this.txtScript.Text);
            WinReflectionScriptMemberMetadataEditor metadataEditor = new(model)
            {
                Owner = this
            };
            if (metadataEditor.ShowDialog() != true)
            {
                return;
            }

            if (!this.extensionMemberEditorService.TryCreateEditableMember(
                this.Host,
                model,
                this.txtScript.Text,
                out ReflectionScriptEditableMember member,
                out string errorMessage))
            {
                ShowEditorMessage("Error: " + errorMessage);
                return;
            }

            ReflectionScriptResult dependencyResult = this.extensionMemberEditorService.ValidateEditableMemberDependencies(this.Host, member);
            if (!dependencyResult.Success)
            {
                ShowEditorMessage("Dependency error: " + dependencyResult.DisplayErrorMessage);
                return;
            }

            string derivativeSourceKey = this.pendingDraftMember is null
                ? this.currentExtensionMemberKey
                : null;
            TemporaryScriptDraft savedDraft = this.currentTemporaryDraft;
            ReflectionScriptEditableMember saved = string.IsNullOrWhiteSpace(derivativeSourceKey)
                ? this.extensionMemberEditorService.SaveAs(this.Host, saveHostPath, member)
                : this.extensionMemberEditorService.SaveAsDerivedFrom(
                    this.Host,
                    saveHostPath,
                    member,
                    derivativeSourceKey,
                    "ScriptDerivative");
            SetEditorMember(saved, updateScriptText: false);
            if (savedDraft is not null)
            {
                this.temporaryDrafts.Remove(savedDraft);
                this.currentTemporaryDraft = null;
            }
            this.pendingDraftMember = null;
            this.pendingDraftSaveHostPath = DynHost.CurrentHostExtensionPath;
            MarkScriptClean();
            RefreshScriptMemberList(saved.ExtensionMemberKey);
            ShowEditorMessage("Saved as: " + saved.ExtensionMemberKey);
            this.SavedExtensionMember?.Invoke(this, EventArgs.Empty);
            RefreshHints();
            RefreshHostSummary();
            RefreshPolicyView();
        }
        catch (Exception ex)
        {
            ShowEditorMessage("Error: " + ex.Message);
        }
    }

    private void bttnInsertDemoEmScript_Click(object sender, RoutedEventArgs e)
    {
        InsertDemoEmScript();
    }

    private void bttnInsertEncounterDemoScript_Click(object sender, RoutedEventArgs e)
    {
        InsertEncounterDemoScript();
    }

    private void bttnAiAssist_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            WinReflectionScriptAiPromptEditor promptEditor = new(
                this.aiPromptService,
                () => new ReflectionScriptAiPromptRequest
                {
                    Host = this.Host,
                    Context = this.Context,
                    CurrentExtensionMemberKey = this.currentExtensionMemberKey,
                    ScriptSource = this.txtScript.Text,
                    TestAssignments = this.txtTestAssignments.Text
                })
            {
                Owner = this
            };
            promptEditor.ShowDialog();
            if (promptEditor.DidChangeGoal || promptEditor.DidApplyProposal)
            {
                RefreshScriptMemberList();
                RefreshHints();
                RefreshHostSummary();
                RefreshPolicyView();
                this.SavedExtensionMember?.Invoke(this, EventArgs.Empty);
            }
        }
        catch (Exception ex)
        {
            ShowEditorMessage("Error: " + ex.Message);
        }
    }

    private void InsertDemoEmScript()
    {
        const string template = """
            propertyOptions = emOptions()
            propertyOptions.Summary = "Demo property generated from script."
            propertyOptions.Usage = "host.ScriptDemoDisplayName"
            propertyOptions.Notes = "Created by the Insert Demo EM editor helper."
            propertyOptions.PeerShare = true
            propertyOptions.DisplayName = "Script Demo Display Name"
            propertyOptions.Tooltip = "ReflectionScript generated property."
            propertyOptions.DisplayOrder = 10

            p = property {
                get {
                    return this.ToString()
                }
            }
            host.em.AddProperty("ScriptDemoDisplayName", p, {string}, propertyOptions)
            
            helloOptions = emOptions()
            helloOptions.Summary = "Demo parameterless method generated from script."
            helloOptions.Usage = "host.ScriptDemoHello()"
            helloOptions.Dependencies = ["ScriptDemoDisplayName"]
            helloOptions.PeerShare = true
            helloOptions.DisplayName = "Script Demo Hello"
            helloOptions.Tooltip = "ReflectionScript generated parameterless method."
            helloOptions.DisplayOrder = 11

            hello = method() {
                return "Hello " + host.ScriptDemoDisplayName
            }
            host.em.AddMethod("ScriptDemoHello", hello, {string}, helloOptions)
            
            greetingOptions = emOptions()
            greetingOptions.Summary = "Demo parameterized method generated from script."
            greetingOptions.Usage = "host.ScriptDemoGreeting(\"Welcome\")"
            greetingOptions.Dependencies = ["ScriptDemoDisplayName", "ScriptDemoHello"]
            greetingOptions.ArgDefaultValues = ["!"]
            greetingOptions.PeerShare = true
            greetingOptions.DisplayName = "Script Demo Greeting"
            greetingOptions.Tooltip = "ReflectionScript generated parameterized method."
            greetingOptions.DisplayOrder = 12

            greeting = method(prefix: {string}, suffix: {string}) {
                return prefix + ": " + host.ScriptDemoDisplayName + suffix
            }
            host.em.AddMethod("ScriptDemoGreeting", greeting, {string}, greetingOptions)

            identityOptions = emOptions()
            identityOptions.Summary = "Main-fork identity demo property generated from script."
            identityOptions.Usage = "host.ScriptDemoIdentity"
            identityOptions.Notes = "The main EM name stays as the human script surface; code identity is tracked by fingerprint metadata."
            identityOptions.PeerShare = true

            identityProperty = property {
                get {
                    return "identity demo for " + host.ScriptDemoDisplayName
                }
            }
            host.em.AddProperty("ScriptDemoIdentity", identityProperty, {string}, identityOptions)

            forkOptions = emOptions()
            forkOptions.Summary = "Experimental fork of the identity demo property."
            forkOptions.Usage = "host.em.GetValue(\"ScriptDemoIdentity__trialA\")"
            forkOptions.Notes = "Non-main forks stay explicit so normal host.ScriptDemoIdentity access remains stable."
            forkOptions.PeerShare = true

            forkProperty = property {
                get {
                    return "trial fork for " + host.ScriptDemoDisplayName
                }
            }
            host.em.AddProperty("ScriptDemoIdentity__trialA", forkProperty, {string}, forkOptions)
            
            meta = host.em.GetMeta("ScriptDemoGreeting")
            identityMeta = host.em.GetMeta("ScriptDemoIdentity__trialA")
            return meta.Name + " | deps=" + meta.Dependencies.Length + " | result=" + host.ScriptDemoGreeting("Welcome") + " | fork=" + identityMeta.Name
            """;

        InsertTemplateAtCaret(template);
    }

    private void InsertEncounterDemoScript()
    {
        const string template = """
            skillName = "SharedImportGreeting"
            offer = host.emReceptor.FindPendingByMember(skillName)
            if offer == null {
                offer = host.emReceptor.ReceiveFrom(otherHost, skillName, "encounter demo")
            }

            print("Offer " + offer.OfferId + " members: " + offer.GetMemberNames().Length)
            summary = host.emReceptor.GetCompatibilitySummary(offer.OfferId)
            print("Compatibility: " + summary.Message)

            decision = host.emReceptor.TryAcceptAfterTrial(offer.OfferId, skillName, ["Encounter"], true)
            print("Decision " + decision.Status + " trialCount=" + offer.TrialCount)

            if decision.Accepted {
                print("Accepted " + decision.ImportedCount + " EMs")
                return decision.Trial.ReturnValue
            } else {
                return "Not accepted: " + decision.ErrorMessage
            }
            """;

        InsertTemplateAtCaret(template);
    }

    private void InsertTemplateAtCaret(string template)
    {
        bool isWholeDocumentSelected = this.txtScript.SelectionLength == this.txtScript.Text.Length
            && this.txtScript.Text.Length > 0;
        int insertionIndex = isWholeDocumentSelected
            ? this.txtScript.CaretIndex
            : this.txtScript.SelectionStart;
        string prefix = GetTemplatePrefix(this.txtScript.Text, insertionIndex);
        string insertText = prefix + template;
        int caretOffset = insertText.Length;

        if (isWholeDocumentSelected)
        {
            this.txtScript.SelectionStart = insertionIndex;
            this.txtScript.SelectionLength = 0;
        }

        this.txtScript.SelectedText = insertText;
        this.txtScript.CaretIndex = insertionIndex + caretOffset;
        this.txtScript.Focus();
        RefreshScriptDiagnostics();
        RefreshHints();
    }

    private static string GetTemplatePrefix(string text, int index)
    {
        if (index <= 0 || string.IsNullOrEmpty(text))
        {
            return "";
        }

        char previous = text[Math.Min(index, text.Length) - 1];
        return previous is '\r' or '\n' ? "" : Environment.NewLine;
    }

    private void bttnImportDemoExtensionMembers_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            DynHost sourceHost = CreateDependencyImportDemoSourceHost();
            this.Context.Variables["otherHost"] = sourceHost;

            ReflectionScriptExtensionMemberInspector inspector = new(this.Host, this.Context.AccessPolicy);
            ReflectionScriptExtensionMemberPeerSharePreviewItem[] previewItems =
                inspector.PreviewWithDependencies(sourceHost, "SharedImportGreeting");
            WinReflectionScriptPeerShareImportPreview previewWindow = new(previewItems)
            {
                Owner = this,
                Title = "Import Demo ReflectionScript EMs"
            };
            if (previewWindow.ShowDialog() != true)
            {
                ShowEditorMessage("Import demo EM canceled. The demo source host is available as variable otherHost.");
                return;
            }

            ReflectionScriptResult dependencyResult = this.extensionMemberPeerShareService.ValidateImportSelection(
                this.Host,
                previewWindow.SelectedMembers);
            if (!dependencyResult.Success)
            {
                ShowEditorMessage("Error: " + dependencyResult.ErrorMessage);
                return;
            }

            ReflectionScriptExtensionMemberPeerShareResult result = this.extensionMemberPeerShareService.ImportPublicExtensionMembersDetailed(
                this.Host,
                previewWindow.SelectedMembers,
                this.Context.AccessPolicy);
            RefreshScriptMemberList();
            ClearPolicyDerivedCaches();
            RefreshHints();
            RefreshHostSummary();
            RefreshPolicyView();
            this.SavedExtensionMember?.Invoke(this, EventArgs.Empty);
            ShowEditorMessage("Imported demo dependency-aware EMs. " + FormatPeerShareResult(result)
                + " The source host is available as variable otherHost.");
        }
        catch (Exception ex)
        {
            ShowEditorMessage("Error: " + ex.Message);
        }
    }

    private void bttnImportFromHost_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (!TryGetOtherHost(out DynHost sourceHost, out string errorMessage))
            {
                ShowEditorMessage(errorMessage);
                return;
            }

            ReflectionScriptExtensionMemberInspector inspector = new(this.Host, this.Context.AccessPolicy);
            ReflectionScriptExtensionMemberMeta[] importableMembers = inspector.ListImportableFrom(sourceHost);
            if (importableMembers.Length == 0)
            {
                ShowEditorMessage("otherHost has no visible importable ReflectionScript EMs.");
                return;
            }

            WinReflectionScriptImportFromHostSelector selector = new(importableMembers)
            {
                Owner = this
            };
            if (selector.ShowDialog() != true)
            {
                ShowEditorMessage("Import from host canceled.");
                return;
            }

            ImportFromSourceHost(sourceHost, selector.SelectedMember.LocalName, "Imported EM from otherHost. ");
        }
        catch (Exception ex)
        {
            ShowEditorMessage("Error: " + ex.Message);
        }
    }

    private void bttnExportPrototypePackage_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (TryExportPrototypePackage(out ReflectionScriptPrototypePackageResult result, showCancelMessage: true))
            {
                ShowEditorMessage(FormatPrototypePackageExportResult(result));
            }
        }
        catch (Exception ex)
        {
            ShowEditorMessage("Error: " + ex.Message);
        }
    }

    private void bttnBuildPrototypeCandidate_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (!TryBuildPrototypeCandidate(out ReflectionScriptPrototypePackageResult package, out ReflectionScriptPrototypeCompileResult compile))
            {
                return;
            }

            ShowEditorMessage(FormatPrototypeCandidateBuildResult(package, compile));
        }
        catch (Exception ex)
        {
            ShowEditorMessage("Error: " + ex.Message);
        }
    }

    private void bttnBuildAndPromotePrototypeCandidate_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (!TryBuildPrototypeCandidate(out ReflectionScriptPrototypePackageResult package, out ReflectionScriptPrototypeCompileResult compile))
            {
                return;
            }

            if (compile?.Success != true || compile.GeneratedType is null)
            {
                ShowEditorMessage(FormatPrototypeCandidateBuildResult(package, compile));
                return;
            }

            PromoteCurrentHostToType(compile.GeneratedType, compile.GeneratedTypeFullName, package.PackageDirectory);
        }
        catch (Exception ex)
        {
            ShowEditorMessage("Error: " + ex.Message);
        }
    }

    private bool TryBuildPrototypeCandidate(
        out ReflectionScriptPrototypePackageResult package,
        out ReflectionScriptPrototypeCompileResult compile)
    {
        package = null;
        compile = null;
        if (!TryExportPrototypePackage(out package, showCancelMessage: true))
        {
            return false;
        }

        compile = new ReflectionScriptPrototypeCompiler().CompilePackage(
            package.PackageDirectory,
            new ReflectionScriptPrototypeCompileOptions
            {
                CompileOptions = new ReflectionScriptGeneratedSourceCompileOptions
                {
                    TimeoutMilliseconds = 120000
                }
            });
        if (compile.GeneratedType is not null)
        {
            this.lastCompiledPrototypeType = compile.GeneratedType;
            this.lastCompiledPrototypePackagePath = package.PackageDirectory;
        }

        return true;
    }

    private void bttnCompilePrototypePackage_Click(object sender, RoutedEventArgs e)
    {
        OpenFileDialog dialog = new()
        {
            Title = "Select prototype.json",
            Filter = "AutoWin prototype manifest|prototype.json|JSON files|*.json|All files|*.*",
            CheckFileExists = true
        };
        if (dialog.ShowDialog(this) != true)
        {
            ShowEditorMessage("Prototype package compile canceled.");
            return;
        }

        try
        {
            ReflectionScriptPrototypeCompileResult result = new ReflectionScriptPrototypeCompiler().CompilePackage(
                dialog.FileName,
                new ReflectionScriptPrototypeCompileOptions
                {
                    CompileOptions = new ReflectionScriptGeneratedSourceCompileOptions
                    {
                        TimeoutMilliseconds = 120000
                    }
                });
            if (result.GeneratedType is not null)
            {
                this.lastCompiledPrototypeType = result.GeneratedType;
                this.lastCompiledPrototypePackagePath = Directory.Exists(dialog.FileName)
                    ? dialog.FileName
                    : Path.GetDirectoryName(Path.GetFullPath(dialog.FileName)) ?? "";
            }

            ShowEditorMessage(FormatPrototypeCompileResult(result));
        }
        catch (Exception ex)
        {
            ShowEditorMessage("Error: " + ex.Message);
        }
    }

    private void bttnInspectPrototypePackage_Click(object sender, RoutedEventArgs e)
    {
        OpenFileDialog dialog = new()
        {
            Title = "Select prototype.json",
            Filter = "AutoWin prototype manifest|prototype.json|JSON files|*.json|All files|*.*",
            CheckFileExists = true
        };
        if (dialog.ShowDialog(this) != true)
        {
            ShowEditorMessage("Prototype package inspection canceled.");
            return;
        }

        try
        {
            ReflectionScriptPrototypePackageSnapshot snapshot = this.prototypePackageService.LoadPackage(dialog.FileName);
            StringBuilder text = new(FormatPrototypePackageSnapshotResult(snapshot));
            if (snapshot.PrototypeSnapshotExists)
            {
                MessageBoxResult openSnapshot = MessageBox.Show(
                    this,
                    "Open the saved prototype snapshot host in a new ReflectionScript editor?",
                    "Open Prototype Snapshot",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Question);
                if (openSnapshot == MessageBoxResult.Yes)
                {
                    ReflectionScriptPrototypeSnapshotHostLoadResult load =
                        this.prototypePackageService.LoadPrototypeSnapshotHost(dialog.FileName);
                    text.AppendLine();
                    text.AppendLine(load.Success
                        ? "Snapshot host opened in a new editor."
                        : "Snapshot host could not be opened.");
                    text.AppendLine("Snapshot load status: " + load.Status);
                    if (!string.IsNullOrWhiteSpace(load.Message))
                    {
                        text.AppendLine("Snapshot load message: " + load.Message);
                    }

                    if (load.Success)
                    {
                        WinReflectionScriptEditor snapshotEditor = new(load.Host)
                        {
                            Owner = this,
                            Title = "Prototype Snapshot - "
                                + (snapshot.PrototypeManifest?.GeneratedClass ?? Path.GetFileName(snapshot.PackageDirectory))
                        };
                        snapshotEditor.Show();
                    }
                }
            }

            ShowEditorMessage(text.ToString().TrimEnd());
        }
        catch (Exception ex)
        {
            ShowEditorMessage("Error: " + ex.Message);
        }
    }

    private void bttnRestorePrototypeSnapshot_Click(object sender, RoutedEventArgs e)
    {
        OpenFileDialog dialog = new()
        {
            Title = "Select prototype.json",
            Filter = "AutoWin prototype manifest|prototype.json|JSON files|*.json|All files|*.*",
            CheckFileExists = true
        };
        if (dialog.ShowDialog(this) != true)
        {
            ShowEditorMessage("Prototype snapshot restore canceled.");
            return;
        }

        try
        {
            ReflectionScriptPrototypeSnapshotHostLoadResult load =
                this.prototypePackageService.LoadPrototypeSnapshotHost(dialog.FileName);
            if (!load.Success)
            {
                ShowEditorMessage("Snapshot restore failed." + Environment.NewLine
                    + "Status: " + load.Status + Environment.NewLine
                    + "Message: " + load.Message);
                return;
            }

            ReflectionScriptPrototypeSnapshotRestoreService restoreService = new();
            ReflectionScriptPrototypeSnapshotRestoreResult preview = restoreService.PreviewRestore(this.Host, load.Host);
            ShowEditorMessage(FormatPrototypeSnapshotRestoreResult(preview, "Snapshot restore preview"));
            if (!preview.Success)
            {
                return;
            }

            MessageBoxResult confirm = MessageBox.Show(
                this,
                "Copy saved snapshot state into this host's current data instance?" + Environment.NewLine + Environment.NewLine
                    + "Snapshot type: " + preview.SnapshotTypeName + Environment.NewLine
                    + "Target type: " + preview.TargetTypeName + Environment.NewLine
                    + "Will copy: " + (preview.StateCloneReport?.CopiedCount ?? 0) + Environment.NewLine
                    + "Will skip: " + (preview.StateCloneReport?.SkippedCount ?? 0) + Environment.NewLine
                    + "Errors: " + (preview.StateCloneReport?.ErrorCount ?? 0) + Environment.NewLine + Environment.NewLine
                    + "The target object reference is preserved; only same-name shallow state is copied.",
                "Restore Prototype Snapshot",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);
            if (confirm != MessageBoxResult.Yes)
            {
                ShowEditorMessage("Prototype snapshot restore canceled.");
                return;
            }

            ReflectionScriptPrototypeSnapshotRestoreResult result = restoreService.Restore(this.Host, load.Host);
            if (result.Success)
            {
                RefreshScriptMemberList();
                RefreshScriptDiagnostics();
                RefreshScriptInferredVariableTypes();
                RefreshHints();
                RefreshHostSummary();
                RefreshPolicyView();
                this.SavedExtensionMember?.Invoke(this, EventArgs.Empty);
            }

            ShowEditorMessage(FormatPrototypeSnapshotRestoreResult(result, "Snapshot restore result"));
        }
        catch (Exception ex)
        {
            ShowEditorMessage("Error: " + ex.Message);
        }
    }

    private void bttnRollbackPrototypePromotion_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            ReflectionScriptPrototypePromotionReport[] reports =
                this.prototypePromotionLifecycleService.GetHostPromotionReports(this.Host);
            if (reports.Length == 0)
            {
                ShowEditorMessage("No promotion reports are attached to this host.");
                return;
            }

            ReflectionScriptPrototypePromotionReport latest = reports
                .OrderByDescending(report => report.PromotedUtc)
                .First();
            MessageBoxResult confirm = MessageBox.Show(
                this,
                "Rollback this host to the snapshot from the latest promotion report?" + Environment.NewLine + Environment.NewLine
                    + "Package: " + latest.PackageDirectory + Environment.NewLine
                    + "Generated type: " + latest.GeneratedTypeFullName + Environment.NewLine
                    + "Promoted UTC: " + latest.PromotedUtc.ToString("u") + Environment.NewLine + Environment.NewLine
                    + "This replaces DynHost.Data with the saved snapshot object and restores the snapshot EM inventory.",
                "Rollback Prototype Promotion",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);
            if (confirm != MessageBoxResult.Yes)
            {
                ShowEditorMessage("Prototype promotion rollback canceled.");
                return;
            }

            ReflectionScriptPrototypePromotionRollbackResult result =
                this.prototypePromotionLifecycleService.Rollback(this.Host, latest);
            if (result.Success)
            {
                RefreshScriptMemberList();
                RefreshScriptDiagnostics();
                RefreshScriptInferredVariableTypes();
                RefreshHints();
                RefreshHostSummary();
                RefreshPolicyView();
                this.SavedExtensionMember?.Invoke(this, EventArgs.Empty);
            }

            ShowEditorMessage(FormatPrototypePromotionRollbackResult(result));
        }
        catch (Exception ex)
        {
            ShowEditorMessage("Error: " + ex.Message);
        }
    }

    private bool TryExportPrototypePackage(
        out ReflectionScriptPrototypePackageResult result,
        bool showCancelMessage)
    {
        result = null;
        int scriptMemberCount = CountCurrentHostScriptMembers();
        if (scriptMemberCount == 0)
        {
            ShowEditorMessage("No current-host ReflectionScript EMs are available to export.");
            return false;
        }

        WinReflectionScriptPrototypeExportOptions optionsWindow = new(
            FormatTraceTypeName(this.Host.DataType ?? this.Host.DefType),
            this.prototypePackageService.ComputePrototypeHash(
                this.Host,
                new ReflectionScriptPrototypePackageOptions
                {
                    GenerationMode = ReflectionScriptCSharpGenerationMode.InheritedClass
                })[..12],
            CreateDefaultPrototypeClassName(),
            "AutoWin.Generated",
            CreateCurrentDataTypeClassName(),
            this.Host.DataType?.Namespace ?? this.Host.DefType?.Namespace ?? "AutoWin.Generated",
            GetDefaultPrototypePackageRoot(),
            BuildPrototypeExportMemberPreviews())
        {
            Owner = this
        };
        if (optionsWindow.ShowDialog() != true)
        {
            if (showCancelMessage)
            {
                ShowEditorMessage("Prototype package export canceled.");
            }

            return false;
        }

        ReflectionScriptPrototypeExportOptionsSelection selection = optionsWindow.Selection;
        result = this.prototypePackageService.SavePackage(
            this.Host,
            selection.PackageRoot,
            new ReflectionScriptPrototypePackageOptions
            {
                PackageName = selection.PackageName,
                Namespace = selection.Namespace,
                ClassName = selection.ClassName,
                GenerationMode = selection.GenerationMode,
                EmLibraryRoot = GetDefaultEmLibraryRoot()
            });
        return true;
    }

    private void bttnPromoteCurrentHostToCompiledType_Click(object sender, RoutedEventArgs e)
    {
        string defaultTypeName = this.lastCompiledPrototypeType?.FullName ?? "";
        string typeName = Microsoft.VisualBasic.Interaction.InputBox(
            "Loaded compiled evolved type name:",
            "Promote Current Host",
            defaultTypeName);
        if (string.IsNullOrWhiteSpace(typeName))
        {
            ShowEditorMessage("Promote current host canceled.");
            return;
        }

        Type replacementType = RuntimeAssemblyCatalog.FindType(typeName.Trim());
        if (replacementType is null)
        {
            ShowEditorMessage("Compiled type was not found. Compile/load the prototype package first, then retry: " + typeName.Trim());
            return;
        }

        try
        {
            PromoteCurrentHostToType(replacementType, replacementType.FullName, this.lastCompiledPrototypePackagePath);
        }
        catch (Exception ex)
        {
            ShowEditorMessage("Error: " + ex.Message);
        }
    }

    private void bttnLoadExternalPrototypeCandidate_Click(object sender, RoutedEventArgs e)
    {
        OpenFileDialog dialog = new()
        {
            Title = "Select external prototype.json or compiled DLL",
            Filter = "Prototype manifest or DLL|prototype.json;*.dll|Prototype manifest|prototype.json|Compiled assembly|*.dll|All files|*.*",
            CheckFileExists = true
        };
        if (dialog.ShowDialog(this) != true)
        {
            ShowEditorMessage("External prototype candidate load canceled.");
            return;
        }

        try
        {
            string extension = Path.GetExtension(dialog.FileName);
            if (string.Equals(extension, ".dll", StringComparison.OrdinalIgnoreCase))
            {
                LoadExternalPrototypeCandidateFromAssembly(dialog.FileName);
                return;
            }

            ReflectionScriptPrototypeCandidateRegistry registry = new();
            ReflectionScriptPrototypeCandidate candidate = registry.ReadCandidateForPackage(this.Host, dialog.FileName);
            if (candidate is null)
            {
                ShowEditorMessage("No compiled prototype candidate was found for: " + dialog.FileName);
                return;
            }

            ReflectionScriptPrototypeCandidateLoadResult load = registry.LoadGeneratedType(candidate);
            if (!load.Success)
            {
                ShowEditorMessage("Error: " + load.ErrorMessage + Environment.NewLine + Environment.NewLine
                    + FormatPrototypeCandidateDetail(candidate, this.prototypePackageService, this.prototypePromotionLifecycleService));
                return;
            }

            this.lastCompiledPrototypeType = load.GeneratedType;
            this.lastCompiledPrototypePackagePath = candidate.PackageDirectory;
            string detail = FormatPrototypeCandidateDetail(candidate, this.prototypePackageService, this.prototypePromotionLifecycleService);
            MessageBoxResult promote = MessageBox.Show(
                this,
                "External prototype candidate loaded." + Environment.NewLine + Environment.NewLine
                    + "Promote this host to " + candidate.GeneratedTypeFullName + "?",
                "Load External Prototype Candidate",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);
            if (promote == MessageBoxResult.Yes)
            {
                PromoteCurrentHostToType(load.GeneratedType, candidate.DisplayName, candidate.PackageDirectory, candidate);
                return;
            }

            ShowEditorMessage("External prototype candidate loaded." + Environment.NewLine + Environment.NewLine + detail);
        }
        catch (Exception ex)
        {
            ShowEditorMessage("Error: " + ex.Message);
        }
    }

    private void bttnPrototypeCandidates_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            string packageRoot = GetDefaultPrototypePackageRoot();
            ReflectionScriptPrototypeCandidateRegistry registry = new();
            List<ReflectionScriptPrototypeCandidate> candidates = registry
                .ListCandidatesForHost(this.Host, packageRoot)
                .Where(candidate => candidate.CanPromote)
                .ToList();
            if (candidates.Count == 0)
            {
                ShowEditorMessage("No compiled prototype candidates found for this host under: " + packageRoot);
                return;
            }

            WinListDisplayer picker = new(
                candidates,
                "Select a compiled prototype candidate to promote this host.",
                "Prototype Candidates",
                this.Host.DataType?.Name ?? this.Host.DefType?.Name ?? "Host",
                "Inspect",
                "Promote")
            {
                Owner = this
            };
            picker.SelectFirstItem();
            if (picker.ShowDialog() != true)
            {
                ShowEditorMessage("Prototype candidate promotion canceled.");
                return;
            }

            if (picker.SelectedItem is not ReflectionScriptPrototypeCandidate candidate)
            {
                ShowEditorMessage("Select a prototype candidate to promote.");
                return;
            }

            if (string.Equals(picker.ButtonClicked, "Inspect", StringComparison.Ordinal))
            {
                ShowEditorMessage(FormatPrototypeCandidateDetail(candidate, this.prototypePackageService, this.prototypePromotionLifecycleService));
                return;
            }

            if (!string.Equals(picker.ButtonClicked, "Promote", StringComparison.Ordinal))
            {
                ShowEditorMessage("Prototype candidate promotion canceled.");
                return;
            }

            ReflectionScriptPrototypeCandidateLoadResult load = registry.LoadGeneratedType(candidate);
            if (!load.Success)
            {
                ShowEditorMessage("Error: " + load.ErrorMessage);
                return;
            }

            PromoteCurrentHostToType(load.GeneratedType, candidate.DisplayName, candidate.PackageDirectory, candidate);
        }
        catch (Exception ex)
        {
            ShowEditorMessage("Error: " + ex.Message);
        }
    }

    private void bttnShowHostEvolutionHistory_Click(object sender, RoutedEventArgs e)
    {
        ShowEditorMessage(FormatHostEvolutionHistory(this.Host, this.prototypePromotionLifecycleService));
    }

    private void bttnPrunePrototypeCandidates_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            string packageRoot = GetDefaultPrototypePackageRoot();
            ReflectionScriptPrototypeCandidateRegistry registry = new();
            List<ReflectionScriptPrototypeCandidate> candidates = registry.ListCandidates(packageRoot).ToList();
            if (candidates.Count == 0)
            {
                ShowEditorMessage("No compiled prototype candidates found under: " + packageRoot);
                return;
            }

            ReflectionScriptPrototypeCandidateDeleteOptions deleteOptions = PromptPrototypeCandidateDeleteOptions();
            candidates = registry.FilterDeleteCandidates(candidates, deleteOptions).ToList();
            if (candidates.Count == 0)
            {
                ShowEditorMessage("No compiled prototype candidates matched the prune filters.");
                return;
            }

            WinListDisplayer picker = new(
                candidates,
                "Select compiled prototype candidate packages to delete.",
                "Prune Prototype Candidates",
                "Prototype Candidates",
                "Delete Selected")
            {
                Owner = this
            };
            picker.SelectFirstItem();
            if (picker.ShowDialog() != true || !string.Equals(picker.ButtonClicked, "Delete Selected", StringComparison.Ordinal))
            {
                ShowEditorMessage("Prototype candidate pruning canceled.");
                return;
            }

            List<ReflectionScriptPrototypeCandidate> selected = picker.SelectedItems
                .OfType<ReflectionScriptPrototypeCandidate>()
                .ToList();
            if (selected.Count == 0)
            {
                ShowEditorMessage("Select one or more prototype candidates to delete.");
                return;
            }

            MessageBoxResult confirm = MessageBox.Show(
                this,
                "Delete " + selected.Count + " compiled prototype candidate package"
                    + (selected.Count == 1 ? "" : "s")
                    + " from:" + Environment.NewLine
                    + packageRoot + Environment.NewLine + Environment.NewLine
                    + "Package folders, generated source, scripts, snapshots, and compiled DLLs in those folders will be removed.",
                "Prune Prototype Candidates",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);
            if (confirm != MessageBoxResult.Yes)
            {
                ShowEditorMessage("Prototype candidate pruning canceled.");
                return;
            }

            ReflectionScriptPrototypeCandidateDeleteResult[] results = selected
                .Select(candidate => registry.DeleteCandidatePackage(candidate, packageRoot, deleteOptions))
                .ToArray();
            ShowEditorMessage(FormatPrototypeCandidateDeleteResults(results));
        }
        catch (Exception ex)
        {
            ShowEditorMessage("Error: " + ex.Message);
        }
    }

    private ReflectionScriptPrototypeCandidateDeleteOptions PromptPrototypeCandidateDeleteOptions()
    {
        string hashPrefix = Microsoft.VisualBasic.Interaction.InputBox(
            "Optional prototype hash prefix filter. Leave blank to show all compiled candidates.",
            "Prune Prototype Candidates",
            "");
        string recSitePrefix = Microsoft.VisualBasic.Interaction.InputBox(
            "Optional prototype recsite prefix filter. Leave blank to show all compiled candidates.",
            "Prune Prototype Candidates",
            "");
        string olderThanDaysText = Microsoft.VisualBasic.Interaction.InputBox(
            "Optional age filter in days. Only candidates compiled before this many days ago will be shown. Leave blank for no age filter.",
            "Prune Prototype Candidates",
            "");
        int olderThanDays = 0;
        if (!string.IsNullOrWhiteSpace(olderThanDaysText)
            && (!int.TryParse(olderThanDaysText.Trim(), System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out olderThanDays)
                || olderThanDays < 0))
        {
            olderThanDays = 0;
        }

        MessageBoxResult keepNewest = MessageBox.Show(
            this,
            "Keep the newest compiled package for each prototype hash while pruning older matching packages?",
            "Prune Prototype Candidates",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);

        return new ReflectionScriptPrototypeCandidateDeleteOptions
        {
            PrototypeHashPrefix = hashPrefix?.Trim() ?? "",
            PrototypeRecSitePrefix = recSitePrefix?.Trim() ?? "",
            CompiledBeforeUtc = olderThanDays > 0 ? DateTime.UtcNow.AddDays(-olderThanDays) : null,
            KeepNewestForPrototypeHash = keepNewest == MessageBoxResult.Yes
        };
    }

    private void bttnLocatePrototypeScriptSource_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            string packageRoot = GetDefaultPrototypePackageRoot();
            ReflectionScriptPrototypeSourceLocator locator = new();
            ReflectionScriptPrototypeSourceLookupResult result;
            List<ScriptSourceMemberListItem> sourceMembers = GetScriptSourceAttributedMembers().ToList();
            if (sourceMembers.Count > 0)
            {
                WinListDisplayer picker = new(
                    sourceMembers,
                    "Select a generated compiled member to trace back to its ReflectionScript source.",
                    "Locate Script Source",
                    this.Host.DataType?.Name ?? this.Host.DefType?.Name ?? "Host",
                    "Locate")
                {
                    Owner = this
                };
                picker.SelectFirstItem();
                if (picker.ShowDialog() != true || !string.Equals(picker.ButtonClicked, "Locate", StringComparison.Ordinal))
                {
                    ShowEditorMessage("Script source lookup canceled.");
                    return;
                }

                if (picker.SelectedItem is not ScriptSourceMemberListItem selectedMember)
                {
                    ShowEditorMessage("Select a generated member to locate.");
                    return;
                }

                result = locator.FindByMember(selectedMember.Member, packageRoot);
            }
            else
            {
                string scriptHash = Microsoft.VisualBasic.Interaction.InputBox(
                    "Script hash from ScriptSourceDyn:",
                    "Locate Script Source",
                    "");
                if (string.IsNullOrWhiteSpace(scriptHash))
                {
                    ShowEditorMessage("Script source lookup canceled.");
                    return;
                }

                result = locator.FindByScriptHash(packageRoot, scriptHash.Trim());
            }

            ShowEditorMessage(FormatPrototypeSourceLookupResult(result));
        }
        catch (Exception ex)
        {
            ShowEditorMessage("Error: " + ex.Message);
        }
    }

    private void bttnInspectEmLibrary_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            string libraryRoot = Microsoft.VisualBasic.Interaction.InputBox(
                "EM library root:",
                "Inspect EM Library",
                GetDefaultEmLibraryRoot());
            if (string.IsNullOrWhiteSpace(libraryRoot))
            {
                ShowEditorMessage("EM library inspection canceled.");
                return;
            }

            Directory.CreateDirectory(libraryRoot);
            string query = Microsoft.VisualBasic.Interaction.InputBox(
                "Search by script hash, EM name, package path, or source text. Leave blank for summary.",
                "Inspect EM Library",
                "");
            ReflectionScriptEmLibraryIndex index = new ReflectionScriptEmLibraryService().LoadIndex(libraryRoot);
            ShowEditorMessage(FormatEmLibraryIndex(index, libraryRoot, query));
        }
        catch (Exception ex)
        {
            ShowEditorMessage("Error: " + ex.Message);
        }
    }

    private void bttnOpenEmLibraryScript_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            string libraryRoot = Microsoft.VisualBasic.Interaction.InputBox(
                "EM library root:",
                "Open EM Library Script",
                GetDefaultEmLibraryRoot());
            if (string.IsNullOrWhiteSpace(libraryRoot))
            {
                ShowEditorMessage("Open EM library script canceled.");
                return;
            }

            string defaultQuery = GetCurrentMemberLocalName();
            string query = Microsoft.VisualBasic.Interaction.InputBox(
                "Search by script hash, EM name, package path, or source text.",
                "Open EM Library Script",
                defaultQuery);
            if (string.IsNullOrWhiteSpace(query))
            {
                ShowEditorMessage("Open EM library script canceled.");
                return;
            }

            ReflectionScriptEmLibraryIndex index = new ReflectionScriptEmLibraryService().LoadIndex(libraryRoot);
            List<EmLibraryScriptListItem> matches = BuildEmLibraryScriptListItems(index, libraryRoot, query)
                .Take(200)
                .ToList();
            if (matches.Count == 0)
            {
                ShowEditorMessage("No EM library scripts matched: " + query);
                return;
            }

            WinListDisplayer picker = new(
                matches,
                "Select an EM library script to open as a draft. Use Save As after reviewing metadata.",
                "Open EM Library Script",
                "EM Library",
                "Open Draft")
            {
                Owner = this
            };
            picker.SelectFirstItem();
            if (picker.ShowDialog() != true || !string.Equals(picker.ButtonClicked, "Open Draft", StringComparison.Ordinal))
            {
                ShowEditorMessage("Open EM library script canceled.");
                return;
            }

            if (picker.SelectedItem is not EmLibraryScriptListItem selected)
            {
                ShowEditorMessage("Select an EM library script to open.");
                return;
            }

            string source = TryReadShortText(selected.ScriptFile, maxLength: 2_000_000);
            if (string.IsNullOrWhiteSpace(source))
            {
                ShowEditorMessage("Selected EM library script is empty or unavailable: " + selected.ScriptFile);
                return;
            }

            string compareText = FormatEmLibraryScriptCompare(selected, source);
            ShowEditorMessage(compareText);
            MessageBoxResult openConfirm = MessageBox.Show(
                this,
                "Open this EM library script as a Save As draft?" + Environment.NewLine + Environment.NewLine
                    + "EM: " + (string.IsNullOrWhiteSpace(selected.ExtensionMemberKey) ? selected.LocalName : selected.ExtensionMemberKey) + Environment.NewLine
                    + "Signature: " + selected.Signature + Environment.NewLine
                    + (string.IsNullOrWhiteSpace(selected.CurrentHostMember)
                        ? "No current-host script has the same hash."
                        : "Current host has same hash: " + selected.CurrentHostMember),
                "Open EM Library Script",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);
            if (openConfirm != MessageBoxResult.Yes)
            {
                ShowEditorMessage("Open EM library script canceled." + Environment.NewLine + compareText);
                return;
            }

            if (!TryCreateEmLibraryDraft(selected, source, out ReflectionScriptEditableMember draft, out string draftMessage))
            {
                ShowEditorMessage("Error: " + draftMessage);
                return;
            }

            OpenMemberDraft(
                draft,
                DynHost.CurrentHostExtensionPath,
                "EM library script opened as a draft." + Environment.NewLine
                    + draftMessage + Environment.NewLine
                    + FormatEmLibraryScriptListItem(selected));
        }
        catch (Exception ex)
        {
            ShowEditorMessage("Error: " + ex.Message);
        }
    }

    private void LoadExternalPrototypeCandidateFromAssembly(string assemblyPath)
    {
        RuntimeAssemblyLoadResult load = RuntimeAssemblyCatalog.TryLoadAssembly(assemblyPath);
        if (!load.Success)
        {
            ShowEditorMessage("Assembly load failed: " + load.ErrorMessage);
            return;
        }

        List<ExternalPrototypeTypeListItem> candidates = RuntimeAssemblyCatalog.GetLoadableTypes(load.Assembly)
            .Where(type => type.IsClass && !type.IsAbstract)
            .Select(type => new ExternalPrototypeTypeListItem(type, this.Host))
            .Where(item => item.HasPrototypeAttribute || item.CanPromote)
            .OrderByDescending(item => item.CanPromote)
            .ThenByDescending(item => item.HasPrototypeAttribute)
            .ThenBy(item => item.FullName, StringComparer.Ordinal)
            .ToList();
        if (candidates.Count == 0)
        {
            ShowEditorMessage("Assembly loaded, but no prototype-like concrete types were found: " + assemblyPath);
            return;
        }

        WinListDisplayer picker = new(
            candidates,
            "Select an external compiled type to load or promote.",
            "External Prototype Candidate",
            Path.GetFileName(assemblyPath),
            "Inspect",
            "Promote")
        {
            Owner = this
        };
        picker.SelectFirstItem();
        if (picker.ShowDialog() != true)
        {
            ShowEditorMessage("External prototype candidate load canceled.");
            return;
        }

        if (picker.SelectedItem is not ExternalPrototypeTypeListItem selected)
        {
            ShowEditorMessage("Select an external compiled type.");
            return;
        }

        this.lastCompiledPrototypeType = selected.Type;
        this.lastCompiledPrototypePackagePath = "";
        if (string.Equals(picker.ButtonClicked, "Inspect", StringComparison.Ordinal))
        {
            ShowEditorMessage(FormatExternalPrototypeTypeDetail(selected, assemblyPath));
            return;
        }

        if (!selected.CanPromote)
        {
            ShowEditorMessage("Selected type is not assignable to this host definition type." + Environment.NewLine
                + FormatExternalPrototypeTypeDetail(selected, assemblyPath));
            return;
        }

        PromoteCurrentHostToType(selected.Type, selected.FullName, null);
    }

    private void PromoteCurrentHostToType(
        Type replacementType,
        string displayName,
        string packageDirectoryOrRoot = null,
        ReflectionScriptPrototypeCandidate candidate = null)
    {
        ReflectionScriptPrototypeHotSwapService hotSwapService = new();
        ReflectionScriptPrototypeHotSwapResult preflight = hotSwapService.PreviewHotSwap(this.Host, replacementType);
        string preflightReport = FormatPrototypeHotSwapPreflightResult(preflight);
        if (!preflight.Success)
        {
            ShowEditorMessage(preflightReport);
            return;
        }

        ReflectionScriptPrototypePromotionReconcileResult reconcilePreview =
            new ReflectionScriptPrototypePromotionReconciler().Preview(this.Host, replacementType, packageDirectoryOrRoot);
        string auditReport = FormatPrototypePromotionAuditResult(preflight, reconcilePreview);
        ShowEditorMessage(auditReport);
        MessageBoxResult confirm = MessageBox.Show(
            this,
            "Replace this host's current data instance with:" + Environment.NewLine
                + replacementType.FullName + Environment.NewLine + Environment.NewLine
                + "State copy preflight:" + Environment.NewLine
                + "Copied: " + (preflight.StateCloneReport?.CopiedCount ?? 0) + Environment.NewLine
                + "Skipped: " + (preflight.StateCloneReport?.SkippedCount ?? 0) + Environment.NewLine
                + "Errors: " + (preflight.StateCloneReport?.ErrorCount ?? 0) + Environment.NewLine + Environment.NewLine
                + "Dynamic EM reconciliation:" + Environment.NewLine
                + "Will remove: " + reconcilePreview.RemovedCount + Environment.NewLine
                + "Will keep: " + reconcilePreview.KeptCount + Environment.NewLine + Environment.NewLine
                + "The existing instance state will be shallow-copied into the new instance." + Environment.NewLine
                + "DynHost.Data will point to the new object after promotion." + Environment.NewLine
                + "Existing CLR references outside this host are not rewritten.",
            string.IsNullOrWhiteSpace(displayName) ? "Promote Current Host" : "Promote " + displayName,
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning);
        if (confirm != MessageBoxResult.Yes)
        {
            ShowEditorMessage("Promote current host canceled.");
            return;
        }

        ReflectionScriptPrototypeHotSwapResult result = hotSwapService.HotSwap(this.Host, preflight.ReplacementData);
        if (result.Success)
        {
            ReflectionScriptPrototypePromotionReconcileResult reconcile =
                new ReflectionScriptPrototypePromotionReconciler().Reconcile(this.Host, replacementType, packageDirectoryOrRoot);
            ReflectionScriptPrototypePromotionReport promotionReport =
                this.prototypePromotionLifecycleService.SavePromotionReport(
                    this.Host,
                    packageDirectoryOrRoot,
                    replacementType,
                    result,
                    reconcile,
                    candidate);
            RefreshScriptMemberList();
            RefreshScriptDiagnostics();
            RefreshScriptInferredVariableTypes();
            RefreshHints();
            RefreshHostSummary();
            RefreshPolicyView();
            this.SavedExtensionMember?.Invoke(this, EventArgs.Empty);
            ShowEditorMessage(FormatPrototypeHotSwapResult(result) + Environment.NewLine + Environment.NewLine
                + FormatPrototypePromotionReconcileResult(reconcile) + Environment.NewLine + Environment.NewLine
                + FormatPrototypePromotionReport(promotionReport));
            return;
        }

        ShowEditorMessage(FormatPrototypeHotSwapResult(result));
    }

    private void bttnReceiveFromHostToReceptor_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (!TryGetOtherHost(out DynHost sourceHost, out string errorMessage))
            {
                ShowEditorMessage(errorMessage);
                return;
            }

            ReflectionScriptExtensionMemberInspector inspector = new(this.Host, this.Context.AccessPolicy);
            ReflectionScriptExtensionMemberMeta[] importableMembers = inspector.ListImportableFrom(sourceHost);
            if (importableMembers.Length == 0)
            {
                ShowEditorMessage("otherHost has no visible receivable ReflectionScript EMs.");
                return;
            }

            WinReflectionScriptImportFromHostSelector selector = new(importableMembers)
            {
                Owner = this,
                Title = "Receive ReflectionScript EM To Receptor"
            };
            if (selector.ShowDialog() != true)
            {
                ShowEditorMessage("Receive to receptor canceled.");
                return;
            }

            ReflectionScriptExtensionMemberOffer offer = CreateEmReceptor().ReceiveFrom(
                sourceHost,
                selector.SelectedMember.LocalName,
                "Received from otherHost via editor.");
            RefreshReceptorView(offer.OfferId);
            this.tabRightPane.SelectedItem = this.tabReceptor;
            ShowEditorMessage("Received EM offer into receptor. Offer: " + offer.OfferId + "; members: " + offer.MemberCount + ".");
        }
        catch (Exception ex)
        {
            ShowEditorMessage("Error: " + ex.Message);
        }
    }

    private bool TryGetOtherHost(out DynHost sourceHost, out string errorMessage)
    {
        sourceHost = null;
        errorMessage = null;
        if (!this.Context.Variables.TryGetValue("otherHost", out object value) || value is not DynHost host)
        {
            errorMessage = "No source DynHost is available. Run or assign otherHost first, or use Import Demo EM to create one.";
            return false;
        }

        sourceHost = host;
        return true;
    }

    private IEnumerable<ScriptSourceMemberListItem> GetScriptSourceAttributedMembers()
    {
        HashSet<Type> types = [];
        AddType(this.Host.Data?.GetType());
        AddType(this.Host.DataType);
        AddType(this.lastCompiledPrototypeType);

        HashSet<string> seen = new(StringComparer.Ordinal);
        foreach (Type type in types)
        {
            foreach (MemberInfo member in type.GetMembers(BindingFlags.Public | BindingFlags.Instance))
            {
                if (member.MemberType is not (MemberTypes.Method or MemberTypes.Property))
                {
                    continue;
                }

                ScriptSourceDynAttribute attribute = member.GetCustomAttribute<ScriptSourceDynAttribute>(inherit: false);
                if (attribute is null)
                {
                    continue;
                }

                RecSiteDynAttribute recSite = member.GetCustomAttribute<RecSiteDynAttribute>(inherit: false);
                string key = type.AssemblyQualifiedName + "|" + member.MemberType + "|" + member.Name + "|" + attribute.ScriptHash;
                if (seen.Add(key))
                {
                    yield return new ScriptSourceMemberListItem(type, member, attribute.ScriptHash, recSite);
                }
            }
        }

        void AddType(Type type)
        {
            if (type is not null)
            {
                types.Add(type);
            }
        }
    }

    private void ImportFromSourceHost(DynHost sourceHost, string memberName, string successPrefix)
    {
        ReflectionScriptExtensionMemberInspector inspector = new(this.Host, this.Context.AccessPolicy);
        ReflectionScriptExtensionMemberPeerSharePreviewItem[] previewItems =
            inspector.PreviewWithDependencies(sourceHost, memberName);
        WinReflectionScriptPeerShareImportPreview previewWindow = new(previewItems)
        {
            Owner = this,
            Title = "Import ReflectionScript EMs From Host"
        };
        if (previewWindow.ShowDialog() != true)
        {
            ShowEditorMessage("Import from host canceled.");
            return;
        }

        ReflectionScriptResult dependencyResult = this.extensionMemberPeerShareService.ValidateImportSelection(
            this.Host,
            previewWindow.SelectedMembers);
        if (!dependencyResult.Success)
        {
            ShowEditorMessage("Error: " + dependencyResult.ErrorMessage);
            return;
        }

        ReflectionScriptExtensionMemberPeerShareResult result = this.extensionMemberPeerShareService.ImportPublicExtensionMembersDetailed(
            this.Host,
            previewWindow.SelectedMembers,
            this.Context.AccessPolicy);
        RefreshScriptMemberList();
        ClearPolicyDerivedCaches();
        RefreshHints();
        RefreshHostSummary();
        RefreshPolicyView();
        this.SavedExtensionMember?.Invoke(this, EventArgs.Empty);
        ShowEditorMessage(successPrefix + FormatPeerShareResult(result));
    }

    private void txtScript_SelectionChanged(object sender, RoutedEventArgs e)
    {
        RefreshCompletionDiagnostics();
        RefreshFindStatus();
    }

    private void txtScript_TextChanged(object sender, TextChangedEventArgs e)
    {
        InvalidateInferenceCache();
        RefreshScriptDiagnostics();
        RefreshFindStatus();
        RefreshDirtyState();
    }

    private void bttnShowCompletionDiagnostics_Click(object sender, RoutedEventArgs e)
    {
        this.showCompletionDiagnostics = this.bttnShowCompletionDiagnostics?.IsChecked == true;
        RefreshCompletionDiagnostics();
    }

    private void txtScript_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.N && Keyboard.Modifiers == ModifierKeys.Control)
        {
            bttnNewMember_Click(this, new RoutedEventArgs());
            e.Handled = true;
            return;
        }

        if (e.Key == Key.S && Keyboard.Modifiers == ModifierKeys.Control)
        {
            SaveCurrentMemberSource();
            e.Handled = true;
            return;
        }

        if (e.Key == Key.F && Keyboard.Modifiers == ModifierKeys.Control)
        {
            FocusFindBox();
            e.Handled = true;
            return;
        }

        if (e.Key == Key.F3)
        {
            FindScriptText(forward: Keyboard.Modifiers != ModifierKeys.Shift);
            e.Handled = true;
            return;
        }

        if (IsCtrlSpaceKey(e))
        {
            RefreshHints();
            e.Handled = true;
            return;
        }

        if (TryHandleHintDismissKey(e.Key))
        {
            e.Handled = true;
            return;
        }

        if (IsTabKey(e) && Keyboard.Modifiers == ModifierKeys.None && TryInsertSelectedHint())
        {
            e.Handled = true;
            return;
        }

        if (IsEnterKey(e) && Keyboard.Modifiers == ModifierKeys.Control)
        {
            RunScript(this.txtScript.Text);
            e.Handled = true;
            return;
        }

        if (IsEnterKey(e) && Keyboard.Modifiers == (ModifierKeys.Control | ModifierKeys.Shift))
        {
            RunSelectedOrCurrentLine();
            e.Handled = true;
        }
    }

    private void txtScript_KeyDown(object sender, KeyEventArgs e)
    {
        if (IsCtrlSpaceKey(e))
        {
            RefreshHints();
            e.Handled = true;
        }
    }

    private void txtScript_KeyUp(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.OemPeriod || e.Key == Key.Decimal)
        {
            RefreshHints();
        }
        else if (IsCompletionFilterKey(e.Key))
        {
            RefreshFilteredHints();
        }
        else if (e.Key == Key.OemOpenBrackets || IsInTypeCompletion())
        {
            RefreshHints();
        }
    }

    private void lboxHints_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (this.lboxHints.SelectedItem is not ReflectionScriptHint hint)
        {
            return;
        }

        InsertHint(hint);
        this.lboxHints.SelectedItem = null;
    }

    private void lboxHints_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (IsTabKey(e) && TryInsertSelectedHint())
        {
            e.Handled = true;
            return;
        }

        if (e.Key == Key.Escape)
        {
            ClearHints();
            e.Handled = true;
        }
    }

    private void tabRightPane_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (this.tabRightPane.SelectedItem == this.tabPolicy)
        {
            RefreshPolicyView();
        }
        else if (this.tabRightPane.SelectedItem == this.tabReceptor)
        {
            RefreshReceptorView();
        }
    }

    private void RefreshHints()
    {
        RefreshScriptInferredVariableTypes();
        this.lboxHints.Items.Clear();
        ReflectionScriptCompletionRequest request = GetCurrentCompletionRequest();
        foreach (ReflectionScriptHint hint in FilterHints(GetHints(request.Target), request.Partial))
        {
            this.lboxHints.Items.Add(hint);
        }

        RefreshNoHintsState();
        RefreshCompletionDiagnostics();
    }

    private void RefreshFilteredHints()
    {
        ReflectionScriptCompletionRequest request = GetCurrentCompletionRequest();
        if (string.IsNullOrWhiteSpace(request.Target) && string.IsNullOrWhiteSpace(request.Partial))
        {
            ClearHints();
            RefreshCompletionDiagnostics();
            return;
        }

        RefreshHints();
    }

    private bool TryInsertFirstHint()
    {
        ReflectionScriptCompletionRequest request = GetCurrentCompletionRequest();
        if (string.IsNullOrWhiteSpace(request.Target) && string.IsNullOrWhiteSpace(request.Partial))
        {
            return false;
        }

        RefreshHints();
        if (this.lboxHints.Items.Count == 0 || this.lboxHints.Items[0] is not ReflectionScriptHint hint)
        {
            return false;
        }

        InsertHint(hint);
        return true;
    }

    private bool TryInsertSelectedHint()
    {
        if (this.lboxHints.SelectedItem is not ReflectionScriptHint hint)
        {
            return TryInsertFirstHint();
        }

        InsertHint(hint);
        this.lboxHints.SelectedItem = null;
        return true;
    }

    private bool TryHandleHintDismissKey(Key key)
    {
        if (this.lboxHints.Items.Count == 0 || Keyboard.Modifiers != ModifierKeys.None || key != Key.Escape)
        {
            return false;
        }

        return ClearHints();
    }

    private bool ClearHints()
    {
        this.lboxHints.Items.Clear();
        RefreshNoHintsState();
        return true;
    }

    private void RefreshNoHintsState()
    {
        if (this.blockNoHints is null || this.lboxHints is null)
        {
            return;
        }

        ReflectionScriptCompletionRequest request = GetCurrentCompletionRequest();
        bool hasCompletionContext = !string.IsNullOrWhiteSpace(request.Target)
            || !string.IsNullOrWhiteSpace(request.Partial);
        this.blockNoHints.Visibility = hasCompletionContext && this.lboxHints.Items.Count == 0
            ? Visibility.Visible
            : Visibility.Collapsed;
    }

    private void FocusFindBox()
    {
        this.panelFind.Visibility = Visibility.Visible;
        string selectedText = this.txtScript.SelectedText;
        if (!string.IsNullOrWhiteSpace(selectedText) && !selectedText.Contains('\r') && !selectedText.Contains('\n'))
        {
            this.txtFind.Text = selectedText;
        }

        this.txtFind.Focus();
        this.txtFind.SelectAll();
    }

    private void HideFindBox()
    {
        this.panelFind.Visibility = Visibility.Collapsed;
        this.txtScript.Focus();
    }

    private void FindScriptText(bool forward)
    {
        string needle = this.txtFind.Text;
        if (string.IsNullOrEmpty(needle))
        {
            FocusFindBox();
            return;
        }

        string haystack = this.txtScript.Text ?? "";
        if (haystack.Length == 0)
        {
            RefreshFindStatus();
            return;
        }

        StringComparison comparison = GetFindComparison();
        int start = forward
            ? this.txtScript.SelectionStart + this.txtScript.SelectionLength
            : this.txtScript.SelectionStart - 1;
        int match = FindScriptText(haystack, needle, start, forward, comparison);
        if (match < 0)
        {
            match = FindScriptText(haystack, needle, forward ? 0 : haystack.Length - 1, forward, comparison);
        }

        if (match < 0)
        {
            RefreshFindStatus();
            MessageBox.Show(this, "No matches found.", "ReflectionScript Editor", MessageBoxButton.OK, MessageBoxImage.Information);
            this.txtFind.Focus();
            this.txtFind.SelectAll();
            return;
        }

        this.txtScript.Focus();
        this.txtScript.Select(match, needle.Length);
        this.txtScript.ScrollToLine(this.txtScript.GetLineIndexFromCharacterIndex(match));
        RefreshFindStatus();
    }

    private StringComparison GetFindComparison()
    {
        return this.checkFindCase?.IsChecked == true
            ? StringComparison.Ordinal
            : StringComparison.OrdinalIgnoreCase;
    }

    private void RefreshFindStatus()
    {
        if (this.blockFindStatus is null)
        {
            return;
        }

        string needle = this.txtFind?.Text ?? "";
        string haystack = this.txtScript?.Text ?? "";
        if (string.IsNullOrEmpty(needle) || haystack.Length == 0)
        {
            this.blockFindStatus.Text = "";
            return;
        }

        int[] matches = GetFindMatches(haystack, needle, GetFindComparison()).ToArray();
        if (matches.Length == 0)
        {
            this.blockFindStatus.Text = "0/0";
            return;
        }

        int selectionStart = this.txtScript.SelectionStart;
        int currentIndex = Array.FindIndex(matches, match => match == selectionStart);
        if (currentIndex < 0)
        {
            currentIndex = Array.FindLastIndex(matches, match => match < selectionStart);
        }

        this.blockFindStatus.Text = (Math.Max(0, currentIndex) + 1) + "/" + matches.Length;
    }

    private static IEnumerable<int> GetFindMatches(string haystack, string needle, StringComparison comparison)
    {
        int index = 0;
        while (index <= haystack.Length)
        {
            int match = haystack.IndexOf(needle, index, comparison);
            if (match < 0)
            {
                yield break;
            }

            yield return match;
            index = match + Math.Max(1, needle.Length);
        }
    }

    private static int FindScriptText(string haystack, string needle, int start, bool forward, StringComparison comparison)
    {
        if (forward)
        {
            start = Math.Clamp(start, 0, haystack.Length);
            return haystack.IndexOf(needle, start, comparison);
        }

        start = Math.Clamp(start, 0, Math.Max(0, haystack.Length - 1));
        return haystack.LastIndexOf(needle, start, comparison);
    }

    private void RunSelectedOrCurrentLine()
    {
        bool hasSelection = HasSelectedScript();
        int sourceOffset = 0;
        string source = hasSelection
            ? this.txtScript.SelectedText
            : GetCurrentLineText(out sourceOffset);
        if (hasSelection)
        {
            sourceOffset = this.txtScript.SelectionStart;
        }

        if (string.IsNullOrWhiteSpace(source))
        {
            return;
        }

        RunScript(source, sourceOffset);
    }

    private void RunScript(string source, int sourceOffset = 0)
    {
        if (!TryValidateCurrentMemberDependenciesForRun())
        {
            return;
        }

        ReflectionScriptEditorRunResult runResult = this.editorRunService.Run(new ReflectionScriptEditorRunRequest
        {
            Host = this.Host,
            Context = this.Context,
            Source = source,
            TestAssignments = this.txtTestAssignments.Text,
            CurrentExtensionMemberKey = this.currentExtensionMemberKey,
            AddReturnToRunResult = this.addReturnToRunResult
        });
        SetOutputText(runResult.DiagnosticsText, runResult.Result?.Success != true);

        if (runResult.ErrorTarget == ReflectionScriptEditorRunErrorTarget.TestAssignments)
        {
            SelectRunErrorLocation(runResult.Result, this.txtTestAssignments.Text, this.txtTestAssignments, 0);
            RefreshHostSummary();
            RefreshReceptorView();
            return;
        }
        else if (runResult.ErrorTarget == ReflectionScriptEditorRunErrorTarget.Script)
        {
            SelectRunErrorLocation(runResult.Result, source, this.txtScript, sourceOffset);
        }

        RefreshHostSummary();
        RefreshScriptMemberList(runResult.SelectedCreatedExtensionMemberKey);
        RefreshHints();
        RefreshPolicyView();
        RefreshReceptorView();
    }

    private void SelectRunErrorLocation(ReflectionScriptResult result, string executedSource, TextBox targetTextBox, int targetOffset)
    {
        if (result is null
            || targetTextBox is null
            || !TryGetSourceIndexFromLocation(executedSource, result.ErrorLocation, out int errorIndex))
        {
            return;
        }

        ScriptSelection selection = GetRunErrorSelection(result, executedSource, errorIndex);
        int targetIndex = Math.Clamp(targetOffset + selection.Start, 0, targetTextBox.Text?.Length ?? 0);
        int maxLength = Math.Max(0, (targetTextBox.Text?.Length ?? 0) - targetIndex);
        StoreLastRunError(targetTextBox, targetIndex, Math.Min(selection.Length, maxLength));
        GoToLastRunError();
    }

    private void StoreLastRunError(TextBox targetTextBox, int targetIndex, int selectionLength)
    {
        this.lastRunErrorTextBox = targetTextBox;
        this.lastRunErrorIndex = targetIndex;
        this.lastRunErrorSelectionLength = Math.Max(0, selectionLength);
        if (this.bttnGoToError is not null)
        {
            this.bttnGoToError.IsEnabled = true;
        }
    }

    private void ClearLastRunError()
    {
        this.lastRunErrorTextBox = null;
        this.lastRunErrorIndex = null;
        this.lastRunErrorSelectionLength = 0;
        if (this.bttnGoToError is not null)
        {
            this.bttnGoToError.IsEnabled = false;
        }
    }

    private void GoToLastRunError()
    {
        if (this.lastRunErrorTextBox is null || this.lastRunErrorIndex is not int targetIndex)
        {
            MessageBox.Show(this, "No runtime error location is available.", "ReflectionScript Editor", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        targetIndex = Math.Clamp(targetIndex, 0, this.lastRunErrorTextBox.Text?.Length ?? 0);
        this.lastRunErrorTextBox.Focus();
        this.lastRunErrorTextBox.Select(targetIndex, Math.Min(this.lastRunErrorSelectionLength, Math.Max(0, this.lastRunErrorTextBox.Text.Length - targetIndex)));
        this.lastRunErrorTextBox.ScrollToLine(this.lastRunErrorTextBox.GetLineIndexFromCharacterIndex(targetIndex));
    }

    private static ScriptSelection GetRunErrorSelection(ReflectionScriptResult result, string source, int errorIndex)
    {
        source ??= "";
        errorIndex = Math.Clamp(errorIndex, 0, source.Length);
        string memberName = TryReadErrorMemberName(result?.ErrorMessage);
        if (!string.IsNullOrWhiteSpace(memberName))
        {
            int memberIndex = source.IndexOf(memberName, errorIndex, StringComparison.Ordinal);
            if (memberIndex >= 0)
            {
                return new ScriptSelection(memberIndex, memberName.Length);
            }
        }

        if (result?.ErrorMessage?.StartsWith("Division by zero.", StringComparison.Ordinal) == true)
        {
            int divisionIndex = source.IndexOf("/0", errorIndex, StringComparison.Ordinal);
            if (divisionIndex >= 0)
            {
                return ExpandExpressionSelection(source, divisionIndex);
            }
        }

        return ExpandTokenSelection(source, errorIndex);
    }

    private static string TryReadErrorMemberName(string message)
    {
        if (string.IsNullOrWhiteSpace(message))
        {
            return "";
        }

        string[] prefixes =
        [
            "Member not found:",
            "Function not found:",
            "Constructor not found:",
            "Access denied:"
        ];
        foreach (string prefix in prefixes)
        {
            if (message.StartsWith(prefix, StringComparison.Ordinal))
            {
                return message[prefix.Length..].Trim();
            }
        }

        return "";
    }

    private static ScriptSelection ExpandExpressionSelection(string source, int index)
    {
        int start = index;
        while (start > 0 && !IsExpressionSelectionBoundary(source[start - 1]))
        {
            start--;
        }

        int end = index;
        while (end < source.Length && !IsExpressionSelectionBoundary(source[end]))
        {
            end++;
        }

        return new ScriptSelection(start, Math.Max(1, end - start));
    }

    private static ScriptSelection ExpandTokenSelection(string source, int index)
    {
        if (string.IsNullOrEmpty(source))
        {
            return new ScriptSelection(0, 0);
        }

        index = Math.Clamp(index, 0, source.Length - 1);
        while (index < source.Length && char.IsWhiteSpace(source[index]))
        {
            index++;
        }

        if (index >= source.Length)
        {
            return new ScriptSelection(source.Length, 0);
        }

        int start = index;
        while (start > 0 && IsTokenSelectionChar(source[start - 1]))
        {
            start--;
        }

        int end = index;
        while (end < source.Length && IsTokenSelectionChar(source[end]))
        {
            end++;
        }

        if (end == start)
        {
            end = Math.Min(source.Length, start + 1);
        }

        return new ScriptSelection(start, end - start);
    }

    private static bool IsTokenSelectionChar(char c)
    {
        return char.IsLetterOrDigit(c) || c == '_' || c == '.';
    }

    private static bool IsExpressionSelectionBoundary(char c)
    {
        return char.IsWhiteSpace(c) || c is ',' or ';' or ')' or '}' or ']';
    }

    private static bool TryGetSourceIndexFromLocation(string source, string location, out int index)
    {
        index = 0;
        if (!TryParseSourceLocation(location, out int line, out int column))
        {
            return false;
        }

        source ??= "";
        line = Math.Max(1, line);
        column = Math.Max(1, column);
        int currentLine = 1;
        int currentColumn = 1;
        for (int i = 0; i < source.Length; i++)
        {
            if (currentLine == line && currentColumn == column)
            {
                index = i;
                return true;
            }

            if (source[i] == '\r')
            {
                currentLine++;
                currentColumn = 1;
                if (i + 1 < source.Length && source[i + 1] == '\n')
                {
                    i++;
                }
            }
            else if (source[i] == '\n')
            {
                currentLine++;
                currentColumn = 1;
            }
            else
            {
                currentColumn++;
            }
        }

        if (currentLine == line && currentColumn == column)
        {
            index = source.Length;
            return true;
        }

        return false;
    }

    private static bool TryParseSourceLocation(string location, out int line, out int column)
    {
        line = 0;
        column = 0;
        if (string.IsNullOrWhiteSpace(location))
        {
            return false;
        }

        string[] parts = location.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        return parts.Length >= 2
            && TryReadTrailingInt(parts[0], out line)
            && TryReadTrailingInt(parts[1], out column);
    }

    private static bool TryReadTrailingInt(string text, out int value)
    {
        value = 0;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        int end = text.Length - 1;
        while (end >= 0 && char.IsWhiteSpace(text[end]))
        {
            end--;
        }

        int start = end;
        while (start >= 0 && char.IsDigit(text[start]))
        {
            start--;
        }

        return start < end && int.TryParse(text[(start + 1)..(end + 1)], out value);
    }

    private bool TryValidateCurrentMemberDependenciesForRun()
    {
        if (string.IsNullOrWhiteSpace(this.currentExtensionMemberKey))
        {
            return true;
        }

        if (!this.extensionMemberEditorService.TryLoad(this.Host, this.currentExtensionMemberKey, out ReflectionScriptEditableMember member, out _))
        {
            return true;
        }

        ReflectionScriptResult dependencyResult = this.extensionMemberEditorService.ValidateEditableMemberDependencies(this.Host, member);
        if (dependencyResult.Success)
        {
            return true;
        }

        SetOutputText("Status: Dependency error"
            + Environment.NewLine
            + "EM: " + this.currentExtensionMemberKey
            + Environment.NewLine
            + "Error: " + dependencyResult.DisplayErrorMessage, isError: true);
        return false;
    }

    private void OpenScriptMember(string extensionMemberKey)
    {
        if (!this.extensionMemberEditorService.TryLoad(this.Host, extensionMemberKey, out ReflectionScriptEditableMember member, out string errorMessage))
        {
            ShowEditorMessage("Error: " + errorMessage);
            return;
        }

        this.currentTemporaryDraft = null;
        this.pendingDraftMember = null;
        this.pendingDraftSaveHostPath = DynHost.CurrentHostExtensionPath;
        SetEditorMember(member, updateScriptText: true);
        ShowEditorMessage("Opened: " + member.ExtensionMemberKey);
        RefreshHostSummary();
        RefreshMemberInfo();
    }

    private void SetEditorMember(ReflectionScriptEditableMember member, bool updateScriptText)
    {
        string currentTestAssignments = this.txtTestAssignments.Text;
        CaptureCurrentTestAssignments();
        this.currentExtensionMemberKey = member.ExtensionMemberKey;
        string testAssignments = updateScriptText
            ? this.memberTestAssignments.GetValueOrDefault(member.ExtensionMemberKey)
            : currentTestAssignments;
        ConfigureEditorMemberContext(member, testAssignments);
        if (!string.IsNullOrWhiteSpace(member.ExtensionMemberKey))
        {
            this.memberTestAssignments[member.ExtensionMemberKey] = this.txtTestAssignments.Text;
        }

        if (updateScriptText)
        {
            this.txtScript.Text = member.Source ?? "";
            MarkScriptClean();
        }
    }

    private void ConfigureEditorMemberContext(
        ReflectionScriptEditableMember member,
        string existingTestAssignments = null)
    {
        this.editorVariableTypes.Clear();
        if (member.Kind == ReflectionScriptEditableMemberKind.Method)
        {
            foreach ((string ParamName, Type ParamType) parameter in member.Parameters ?? [])
            {
                if (!string.IsNullOrWhiteSpace(parameter.ParamName))
                {
                    this.editorVariableTypes[parameter.ParamName] = parameter.ParamType ?? typeof(object);
                }
            }

        }

        string assignments = this.memberDraftService.EnsureTestAssignments(
            member,
            RemoveTestValuesHelpComment(existingTestAssignments));
        SetTestAssignments(assignments);
    }

    private static DynHost CreateDependencyImportDemoSourceHost()
    {
        DemoPerson sourcePerson = new()
        {
            FirstName = "Shared",
            LastName = "Source",
            City = "Peer City"
        };
        DynHost sourceHost = new(sourcePerson);
        ReflectionScriptAccessPolicy.SetForeignHost(sourceHost);

        ReflectionScriptExtensionMemberFactory.AddProperty(
            sourceHost,
            DynHost.CurrentHostExtensionPath,
            "SharedImportBase",
            typeof(string),
            "return \"shared base from \" + this.ToString()",
            new ReflectionScriptExtensionMemberOptions
            {
                Summary = "Dependency EM for testing dependency-aware import.",
                Usage = "host.SharedImportBase",
                Notes = "Created by the editor demo import source host.",
                AdditionalAttributes =
                [
                    new PeerAccessibleDynAttribute(),
                    new DisplayMemberDynAttribute
                    {
                        DisplayName = "Shared Import Base",
                        Tooltip = "Dependency imported from a demo peer host."
                    }
                ]
            });

        ReflectionScriptExtensionMemberFactory.AddMethod(
            sourceHost,
            DynHost.CurrentHostExtensionPath,
            "SharedImportGreeting",
            typeof(string),
            [("prefix", typeof(string))],
            "return prefix + \": \" + host.SharedImportBase + \" -> \" + this.ToString()",
            new ReflectionScriptExtensionMemberOptions
            {
                Summary = "Parameterized root EM for testing dependency-aware import and trial arguments.",
                Usage = "host.SharedImportGreeting(\"Encounter\")",
                Notes = "Imports with SharedImportBase through ReflectionScriptDependencyDynAttribute and exercises TryRunArgs.",
                Dependencies = ["SharedImportBase"],
                AdditionalAttributes =
                [
                    new PeerAccessibleDynAttribute(),
                    new DisplayMemberDynAttribute
                    {
                        DisplayName = "Shared Import Greeting",
                        Tooltip = "Dependency-aware ReflectionScript method demo."
                    }
                ]
            });

        return sourceHost;
    }

    private static string FormatPeerShareResult(ReflectionScriptExtensionMemberPeerShareResult result)
    {
        result ??= new ReflectionScriptExtensionMemberPeerShareResult();
        return "Imported: " + result.ImportedCount
            + "; compatibility overrides: " + result.CompatibilityOverrideCount
            + "; skipped incompatible data type: " + result.SkippedIncompatibleDataTypeCount
            + "; skipped private conflicts: " + result.SkippedPrivateConflictCount
            + "; skipped incompatible conflicts: " + result.SkippedIncompatibleConflictCount
            + "; skipped non-script: " + result.SkippedNonScriptCount
            + "; skipped safety: " + result.SkippedSafetyCount
            + "; skipped invalid: " + result.SkippedNullCount
            + "; rows: " + (result.Items?.Length ?? 0) + ".";
    }

    private void RefreshAddReturnToResultsVisual()
    {
        if (this.iconAddReturnToResults is not null)
        {
            this.iconAddReturnToResults.Visibility = this.addReturnToRunResult
                ? Visibility.Visible
                : Visibility.Hidden;
        }
    }

    private string CreateSuggestedForkName(string rootName)
    {
        HashSet<string> existingForks = new(this.Host.ExtensionMembers.Keys
            .Select(DynHost.GetExtensionMemberLocalName)
            .Select(ReflectionScriptExtensionMemberIdentity.Parse)
            .Where(identity => string.Equals(identity.RootName, rootName, StringComparison.Ordinal) && identity.HasMinorPart)
            .Select(identity => identity.Minor),
            StringComparer.Ordinal);

        for (int i = 1; i < 1000; i++)
        {
            string candidate = "f" + i;
            if (!existingForks.Contains(candidate))
            {
                return candidate;
            }
        }

        return "fork";
    }

    private void RefreshScriptMemberList(string selectedKey = null)
    {
        IReadOnlyList<ReflectionScriptEditableMember> members = this.extensionMemberEditorService.ListScriptMembers(this.Host);
        Dictionary<string, int> signatureCounts = members
            .GroupBy(ScriptMemberListItem.CreateSignature, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.Count(), StringComparer.Ordinal);
        Dictionary<string, int> signatureIndexes = new(StringComparer.Ordinal);

        this.suppressMemberSelectionChange = true;
        try
        {
            this.comboScriptMembers.Items.Clear();
            foreach (TemporaryScriptDraft draft in this.temporaryDrafts)
            {
                this.comboScriptMembers.Items.Add(new ScriptMemberListItem(draft));
            }

            foreach (ReflectionScriptEditableMember member in members)
            {
                string signature = ScriptMemberListItem.CreateSignature(member);
                int index = signatureIndexes.TryGetValue(signature, out int currentIndex) ? currentIndex + 1 : 1;
                signatureIndexes[signature] = index;
                this.comboScriptMembers.Items.Add(new ScriptMemberListItem(
                    member,
                    signatureCounts[signature] > 1 ? index : 0));
            }

            SelectCurrentDocumentInCombo(selectedKey);
        }
        finally
        {
            this.suppressMemberSelectionChange = false;
        }

        RefreshMemberInfo();
    }

    private void RefreshScriptDiagnostics()
    {
        if (this.txtScript is null || this.blockDiagnostics is null)
        {
            return;
        }

        this.currentScriptAnalysis = ReflectionScriptScriptAnalyzer.Default.Analyze(
            this.txtScript.Text,
            new ReflectionScriptAnalysisOptions
            {
                KnownSameHostExtensionMemberNames = this.Host?.ExtensionMembers.Keys
                    .Where(IsCurrentHostMemberName)
                    .ToArray()
                    ?? []
            });

        ReflectionScriptIssue[] errors = this.currentScriptAnalysis.Issues
            .Where(issue => issue.Severity == ReflectionScriptIssueSeverity.Error)
            .ToArray();
        ReflectionScriptIssue[] warnings = this.currentScriptAnalysis.Issues
            .Where(issue => issue.Severity == ReflectionScriptIssueSeverity.Warning)
            .ToArray();
        string[] identityWarnings = GetMainForkAmbiguityDiagnostics();
        if (errors.Length > 0)
        {
            this.blockDiagnostics.Foreground = Brushes.DarkRed;
            this.currentScriptDiagnosticText = "Diagnostics: " + string.Join(" | ", errors.Select(FormatIssueDiagnostic));
        }
        else if (warnings.Length > 0 || identityWarnings.Length > 0)
        {
            this.blockDiagnostics.Foreground = Brushes.DarkGoldenrod;
            this.currentScriptDiagnosticText = "Diagnostics: " + string.Join(
                " | ",
                warnings.Select(FormatIssueDiagnostic).Concat(identityWarnings));
        }
        else if (this.currentScriptAnalysis.DependencyCandidates.Count > 0)
        {
            this.blockDiagnostics.Foreground = Brushes.DarkSlateGray;
            this.currentScriptDiagnosticText = "Diagnostics: OK | detected dependencies: "
                + string.Join(", ", this.currentScriptAnalysis.DependencyCandidates);
        }
        else
        {
            this.blockDiagnostics.Foreground = Brushes.DarkGreen;
            this.currentScriptDiagnosticText = "Diagnostics: OK";
        }

        RefreshCompletionDiagnostics();
        UpdateSaveButtonState(errors.Length == 0);
    }

    private string[] GetMainForkAmbiguityDiagnostics()
    {
        if (this.Host?.ExtensionMembers is null)
        {
            return [];
        }

        return ReflectionScriptExtensionMemberIdentity.FindAmbiguousMainForks(
                this.Host.ExtensionMembers.Keys
                    .Where(DynHost.IsCurrentHostExtensionKey))
            .Select(group => "EM identity root '" + group.RootName + "' has ambiguous main forks: "
                + string.Join(", ", group.Matches)
                + ". Reclassify one as " + group.RootName + "__fork.")
            .ToArray();
    }

    private static string FormatIssueDiagnostic(ReflectionScriptIssue issue)
    {
        if (issue is null)
        {
            return "";
        }

        string text = issue.DisplayMessage;
        string code = string.IsNullOrWhiteSpace(issue.Code) ? "" : issue.Code;
        string kind = string.IsNullOrWhiteSpace(issue.Kind) ? "" : issue.Kind;
        if (!string.IsNullOrWhiteSpace(kind) || !string.IsNullOrWhiteSpace(code))
        {
            text += " [" + (string.IsNullOrWhiteSpace(kind) ? "" : kind)
                + (string.IsNullOrWhiteSpace(code) ? "" : ":" + code)
                + "]";
        }

        if (!string.IsNullOrWhiteSpace(issue.MemberName))
        {
            text += " member=" + issue.MemberName;
        }

        return text;
    }

    private void RefreshCompletionDiagnostics()
    {
        if (this.txtScript is null || this.blockDiagnostics is null)
        {
            return;
        }

        RefreshScriptInferredVariableTypes();
        ReflectionScriptCompletionRequest request = GetCurrentCompletionRequest();
        string text = this.currentScriptDiagnosticText + FormatInferredVariableDiagnostics();
        if (this.showCompletionDiagnostics)
        {
            text += " | completion: " + FormatCompletionMode(request)
                + " target='" + request.Target + "'"
                + " partial='" + request.Partial + "'"
                + " replaceStart=" + request.ReplaceStart
                + " hints=" + (this.lboxHints?.Items.Count ?? 0);
        }

        this.blockDiagnostics.Text = text;
        RefreshSignatureHelp();
    }

    private static string FormatCompletionMode(ReflectionScriptCompletionRequest request)
    {
        if (request.Target == "{")
        {
            return "type";
        }

        if (request.Target.StartsWith(ReflectionScriptCompletionService.ConstructorCompletionTargetPrefix, StringComparison.Ordinal))
        {
            return "constructor";
        }

        if (string.IsNullOrWhiteSpace(request.Target))
        {
            return string.IsNullOrWhiteSpace(request.Partial) ? "none" : "root";
        }

        return "member:" + request.Target;
    }

    private string FormatInferredVariableDiagnostics()
    {
        if (this.scriptInferredVariableTypes.Count == 0)
        {
            return "";
        }

        string text = string.Join(", ", this.scriptInferredVariableTypes
            .OrderBy(variable => variable.Key, StringComparer.OrdinalIgnoreCase)
            .Select(variable => variable.Key + " : " + FormatHintTypeName(variable.Value)));
        return " | inferred: " + text;
    }

    private void RefreshSignatureHelp()
    {
        ReflectionScriptSignatureRequest request = this.completionService.GetSignatureRequest(this.txtScript.Text, this.txtScript.CaretIndex);
        if (request is null || !TryBuildSignatureText(request, out string signatureText))
        {
            SetSignatureHelpText("");
            this.borderSignatureHelp.Visibility = Visibility.Collapsed;
            return;
        }

        SetSignatureHelpText(signatureText);
        this.borderSignatureHelp.Visibility = Visibility.Visible;
    }

    private void SetSignatureHelpText(string text)
    {
        Paragraph paragraph = new() { Margin = new Thickness(0) };
        foreach ((string segmentText, bool isActive) in ParseSignatureHelpSegments(text))
        {
            paragraph.Inlines.Add(new Run(segmentText)
            {
                Foreground = isActive ? ErrorTextBrush : SystemColors.ControlTextBrush,
                FontWeight = isActive ? FontWeights.SemiBold : FontWeights.Normal
            });
        }

        this.blockSignatureHelp.Document = new FlowDocument(paragraph) { PagePadding = new Thickness(0) };
    }

    private static IEnumerable<(string Text, bool IsActive)> ParseSignatureHelpSegments(string text)
    {
        const string startMarker = ">> ";
        const string endMarker = " <<";
        text ??= "";
        int position = 0;
        while (position < text.Length)
        {
            int start = text.IndexOf(startMarker, position, StringComparison.Ordinal);
            if (start < 0)
            {
                yield return (text[position..], false);
                yield break;
            }

            if (start > position)
            {
                yield return (text[position..start], false);
            }

            int contentStart = start + startMarker.Length;
            int end = text.IndexOf(endMarker, contentStart, StringComparison.Ordinal);
            if (end < 0)
            {
                yield return (text[start..], false);
                yield break;
            }

            yield return (text[contentStart..end], true);
            position = end + endMarker.Length;
        }
    }

    private bool TryBuildSignatureText(ReflectionScriptSignatureRequest request, out string text)
    {
        text = null;
        if (request.MemberTarget.StartsWith(ReflectionScriptCompletionService.ConstructorCompletionTargetPrefix, StringComparison.Ordinal))
        {
            string typeLiteral = request.MemberTarget[ReflectionScriptCompletionService.ConstructorCompletionTargetPrefix.Length..];
            if (TryResolveTypeLiteral(typeLiteral, out Type constructorType))
            {
                System.Reflection.ConstructorInfo[] constructors = constructorType.GetConstructors()
                    .OrderBy(constructor => constructor.GetParameters().Length)
                    .ToArray();
                string[] signatures = constructors
                    .Where(constructor => IsCallableAtArgument(constructor.GetParameters(), request.ActiveArgumentIndex))
                    .Select(constructor => FormatConstructorSignature(constructorType, constructor, request.ActiveArgumentIndex))
                    .ToArray();
                text = FormatSignatureOverloads(signatures, constructors.Length, request.ActiveArgumentIndex);
                return !string.IsNullOrWhiteSpace(text);
            }
        }

        if (string.IsNullOrWhiteSpace(request.MemberTarget))
        {
            if (TryBuildBuiltInSignatureText(request, out text)
                || TryBuildGlobalFunctionSignatureText(request, out text)
                || TryBuildLocalFunctionSignatureText(request, out text))
            {
                return true;
            }
        }

        if (TryBuildDynSignatureText(request, out text))
        {
            return true;
        }

        if (TryBuildClrSignatureText(request, out text))
        {
            return true;
        }

        return false;
    }

    private static bool TryBuildBuiltInSignatureText(ReflectionScriptSignatureRequest request, out string text)
    {
        text = request.MemberName switch
        {
            "print" => "print(" + FormatActiveParameter("value" + (request.ActiveArgumentIndex + 1) + " : object", true) + ", ...) : void"
                + FormatActiveArgumentSuffix(request.ActiveArgumentIndex, Math.Max(1, request.ActiveArgumentIndex + 1)),
            "sleep" => "sleep(" + FormatActiveParameter("milliseconds : Int32", request.ActiveArgumentIndex == 0) + ") : void"
                + FormatActiveArgumentSuffix(request.ActiveArgumentIndex, 1),
            "cast" => "cast("
                + FormatActiveParameter("targetType : Type", request.ActiveArgumentIndex == 0)
                + ", "
                + FormatActiveParameter("value : object", request.ActiveArgumentIndex == 1)
                + ") : object"
                + FormatActiveArgumentSuffix(request.ActiveArgumentIndex, 2),
            "emOptions" => "emOptions() : ReflectionScriptExtensionMemberDefinitionOptions"
                + FormatActiveArgumentSuffix(request.ActiveArgumentIndex, 0),
            _ => null
        };
        return text is not null;
    }

    private bool TryBuildGlobalFunctionSignatureText(ReflectionScriptSignatureRequest request, out string text)
    {
        if (!this.Context.GlobalFunctions.TryGetValue(request.MemberName, out ReflectionScriptGlobalFunction function)
            || !IsCallableAtArgument(function.Parameters.Count, request.ActiveArgumentIndex))
        {
            text = null;
            return false;
        }

        text = function.Name + "(" + string.Join(", ", function.Parameters.Select((parameter, index) =>
                FormatActiveParameter(
                    parameter.Name + " : " + FormatHintTypeName(parameter.Type),
                    index == request.ActiveArgumentIndex))) + ") : " + FormatHintTypeName(function.ReturnType)
            + FormatActiveArgumentSuffix(request.ActiveArgumentIndex, function.Parameters.Count)
            + Environment.NewLine
            + "Matching overloads: 1 of 1 for argument " + (request.ActiveArgumentIndex + 1);
        return true;
    }

    private bool TryBuildLocalFunctionSignatureText(ReflectionScriptSignatureRequest request, out string text)
    {
        ReflectionScriptAnalysisResult analysis = ReflectionScriptScriptAnalyzer.Default.Analyze(this.txtScript.Text);
        ReflectionScriptLocalFunction function = analysis.LocalFunctions
            .FirstOrDefault(function => string.Equals(function.Name, request.MemberName, StringComparison.Ordinal));
        if (function is null || !IsCallableAtArgument(function.TypedParameters.Length, request.ActiveArgumentIndex))
        {
            text = null;
            return false;
        }

        text = function.Name + "(" + string.Join(", ", function.TypedParameters.Select((parameter, index) =>
                FormatActiveParameter(FormatLocalFunctionParameterHint(parameter), index == request.ActiveArgumentIndex))) + ")"
            + FormatActiveArgumentSuffix(request.ActiveArgumentIndex, function.TypedParameters.Length)
            + Environment.NewLine
            + "Matching overloads: 1 of 1 for argument " + (request.ActiveArgumentIndex + 1);
        return true;
    }

    private bool TryBuildDynSignatureText(ReflectionScriptSignatureRequest request, out string text)
    {
        DynHost targetHost = request.MemberTarget switch
        {
            "host" => this.Host,
            "root" => this.Host.RootHost,
            "this" => this.Host,
            _ => null
        };

        if (targetHost is null)
        {
            text = null;
            return false;
        }

        DynMethod[] methods = GetDynSignatureMethods(targetHost, request.MemberTarget, request.MemberName).ToArray();
        string[] signatures = methods
            .Where(method => IsCallableAtArgument(method, request.ActiveArgumentIndex))
            .Select(method => FormatDynMethodSignature(method, request.ActiveArgumentIndex))
            .ToArray();
        text = FormatSignatureOverloads(signatures, methods.Length, request.ActiveArgumentIndex);
        return !string.IsNullOrWhiteSpace(text);
    }

    private IEnumerable<DynMethod> GetDynSignatureMethods(DynHost host, string target, string memberName)
    {
        if (target is "host" or "root")
        {
            if (host.ExtensionMembers.TryGetValue(memberName, out DynMember extensionMember)
                && extensionMember is DynMethod extensionMethod)
            {
                yield return extensionMethod;
            }

            foreach (DynMethod method in host.AttachedMethods.Where(method => string.Equals(method.Name, memberName, StringComparison.Ordinal)))
            {
                yield return method;
            }
        }

        foreach (DynMethod method in host.MyDataClass.Methods.Where(method => string.Equals(method.Name, memberName, StringComparison.Ordinal)))
        {
            yield return method;
        }
    }

    private bool TryBuildClrSignatureText(ReflectionScriptSignatureRequest request, out string text)
    {
        Type targetType = null;
        System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Public;
        if (TryResolveTypeLiteral(request.MemberTarget, out Type staticType))
        {
            targetType = staticType;
            flags |= System.Reflection.BindingFlags.Static;
        }
        else if (!string.IsNullOrWhiteSpace(request.MemberTarget) && TryInferExpressionType(request.MemberTarget, out Type instanceType))
        {
            targetType = instanceType;
            flags |= System.Reflection.BindingFlags.Instance;
        }

        if (targetType is null)
        {
            text = null;
            return false;
        }

        System.Reflection.MethodInfo[] methods = targetType.GetMethods(flags)
            .Where(method => !method.IsSpecialName && string.Equals(method.Name, request.MemberName, StringComparison.Ordinal))
            .OrderBy(method => method.GetParameters().Length)
            .ToArray();
        string[] signatures = methods
            .Where(method => IsCallableAtArgument(method.GetParameters(), request.ActiveArgumentIndex))
            .Select(method => FormatClrMethodSignature(method, request.ActiveArgumentIndex))
            .ToArray();
        text = FormatSignatureOverloads(signatures, methods.Length, request.ActiveArgumentIndex);
        return !string.IsNullOrWhiteSpace(text);
    }

    private IEnumerable<ReflectionScriptHint> GetActiveEnumArgumentHints()
    {
        foreach (Type enumType in TryGetActiveEnumArgumentTypes().Distinct())
        {
            string typeLiteral = "{" + enumType.FullName + "}";
            foreach (string name in Enum.GetNames(enumType))
            {
                yield return new ReflectionScriptHint(
                    typeLiteral + "." + name,
                    "enum value : " + FormatHintTypeName(enumType),
                    name + " : " + FormatHintTypeName(enumType),
                    matchText: name,
                    sortText: "0_enum_" + enumType.FullName + "_" + name);
            }
        }
    }

    private IEnumerable<Type> TryGetActiveEnumArgumentTypes()
    {
        ReflectionScriptSignatureRequest request = this.completionService.GetSignatureRequest(this.txtScript.Text, this.txtScript.CaretIndex);
        if (request is null)
        {
            yield break;
        }

        foreach (Type type in GetActiveArgumentTypes(request))
        {
            Type enumType = Nullable.GetUnderlyingType(type) ?? type;
            if (enumType?.IsEnum == true)
            {
                yield return enumType;
            }
        }
    }

    private IEnumerable<Type> GetActiveArgumentTypes(ReflectionScriptSignatureRequest request)
    {
        if (request.MemberTarget.StartsWith(ReflectionScriptCompletionService.ConstructorCompletionTargetPrefix, StringComparison.Ordinal))
        {
            string typeLiteral = request.MemberTarget[ReflectionScriptCompletionService.ConstructorCompletionTargetPrefix.Length..];
            if (TryResolveTypeLiteral(typeLiteral, out Type constructorType))
            {
                foreach (System.Reflection.ConstructorInfo constructor in constructorType.GetConstructors())
                {
                    if (TryGetActiveClrParameterType(constructor.GetParameters(), request.ActiveArgumentIndex, out Type parameterType))
                    {
                        yield return parameterType;
                    }
                }
            }

            yield break;
        }

        if (string.IsNullOrWhiteSpace(request.MemberTarget))
        {
            ReflectionScriptAnalysisResult analysis = ReflectionScriptScriptAnalyzer.Default.Analyze(this.txtScript.Text);
            ReflectionScriptLocalFunction function = analysis.LocalFunctions
                .FirstOrDefault(function => string.Equals(function.Name, request.MemberName, StringComparison.Ordinal));
            if (function is not null && request.ActiveArgumentIndex >= 0 && request.ActiveArgumentIndex < function.TypedParameters.Length)
            {
                yield return function.TypedParameters[request.ActiveArgumentIndex].Type;
            }

            yield break;
        }

        DynHost targetHost = request.MemberTarget switch
        {
            "host" => this.Host,
            "root" => this.Host.RootHost,
            "this" => this.Host,
            _ => null
        };

        if (targetHost is not null)
        {
            foreach (DynMethod method in GetDynSignatureMethods(targetHost, request.MemberTarget, request.MemberName))
            {
                if (method is MethodWrapperDynMethod wrappedMethod)
                {
                    if (TryGetActiveClrParameterType(wrappedMethod.Method.GetParameters(), request.ActiveArgumentIndex, out Type parameterType))
                    {
                        yield return parameterType;
                    }

                    continue;
                }

                (string ParamName, Type ParamType)[] parameters = method.Params ?? [];
                if (request.ActiveArgumentIndex >= 0 && request.ActiveArgumentIndex < parameters.Length)
                {
                    yield return parameters[request.ActiveArgumentIndex].ParamType;
                }
            }
        }

        Type targetType = null;
        System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Public;
        if (TryResolveTypeLiteral(request.MemberTarget, out Type staticType))
        {
            targetType = staticType;
            flags |= System.Reflection.BindingFlags.Static;
        }
        else if (!string.IsNullOrWhiteSpace(request.MemberTarget) && TryInferExpressionType(request.MemberTarget, out Type instanceType))
        {
            targetType = instanceType;
            flags |= System.Reflection.BindingFlags.Instance;
        }

        if (targetType is null)
        {
            yield break;
        }

        foreach (System.Reflection.MethodInfo method in targetType.GetMethods(flags)
            .Where(method => !method.IsSpecialName && string.Equals(method.Name, request.MemberName, StringComparison.Ordinal)))
        {
            if (TryGetActiveClrParameterType(method.GetParameters(), request.ActiveArgumentIndex, out Type parameterType))
            {
                yield return parameterType;
            }
        }
    }

    private static bool TryGetActiveClrParameterType(System.Reflection.ParameterInfo[] parameters, int activeArgumentIndex, out Type parameterType)
    {
        parameterType = null;
        if (parameters.Length == 0)
        {
            return false;
        }

        int index = Math.Min(Math.Max(activeArgumentIndex, 0), parameters.Length - 1);
        System.Reflection.ParameterInfo parameter = parameters[index];
        if (index == parameters.Length - 1
            && activeArgumentIndex >= index
            && parameter.GetCustomAttributes(typeof(ParamArrayAttribute), inherit: false).Length > 0)
        {
            parameterType = parameter.ParameterType.GetElementType();
            return parameterType is not null;
        }

        if (activeArgumentIndex >= parameters.Length)
        {
            return false;
        }

        parameterType = parameter.ParameterType;
        return true;
    }

    private static string FormatSignatureOverloads(string[] signatures, int totalOverloadCount, int activeArgumentIndex)
    {
        signatures ??= [];
        if (signatures.Length == 0)
        {
            return "";
        }

        string body = string.Join(Environment.NewLine, signatures);
        if (totalOverloadCount <= 1)
        {
            return body;
        }

        return "Matching overloads: " + signatures.Length + " of " + totalOverloadCount + " for argument " + (activeArgumentIndex + 1)
            + Environment.NewLine
            + body;
    }

    private static bool IsCallableAtArgument(System.Reflection.ParameterInfo[] parameters, int activeArgumentIndex)
    {
        return parameters.Any(parameter => parameter.GetCustomAttributes(typeof(ParamArrayAttribute), inherit: false).Length > 0)
            || activeArgumentIndex < parameters.Length
            || parameters.Length == 0 && activeArgumentIndex == 0;
    }

    private static bool IsCallableAtArgument(int parameterCount, int activeArgumentIndex)
    {
        return activeArgumentIndex < parameterCount || parameterCount == 0 && activeArgumentIndex == 0;
    }

    private static bool IsCallableAtArgument(DynMethod method, int activeArgumentIndex)
    {
        return method is MethodWrapperDynMethod wrappedMethod
            ? IsCallableAtArgument(wrappedMethod.Method.GetParameters(), activeArgumentIndex)
            : activeArgumentIndex < (method.Params?.Length ?? 0)
                || method.Params?.Length == 0 && activeArgumentIndex == 0;
    }

    private static string FormatConstructorSignature(Type type, System.Reflection.ConstructorInfo constructor, int activeArgumentIndex)
    {
        System.Reflection.ParameterInfo[] parameters = constructor.GetParameters();
        return type.Name + "(" + string.Join(", ", parameters.Select((parameter, index) =>
                FormatActiveParameter(FormatClrParameterHint(parameter), IsActiveParameter(parameters, index, activeArgumentIndex)))) + ")"
            + FormatActiveArgumentSuffix(activeArgumentIndex, parameters.Length);
    }

    private static string FormatClrMethodSignature(System.Reflection.MethodInfo method, int activeArgumentIndex)
    {
        System.Reflection.ParameterInfo[] parameters = method.GetParameters();
        return method.Name + "(" + string.Join(", ", parameters.Select((parameter, index) =>
                FormatActiveParameter(FormatClrParameterHint(parameter), IsActiveParameter(parameters, index, activeArgumentIndex)))) + ") : " + FormatHintTypeName(method.ReturnType)
            + FormatActiveArgumentSuffix(activeArgumentIndex, parameters.Length);
    }

    private static string FormatDynMethodSignature(DynMethod method, int activeArgumentIndex)
    {
        if (method is MethodWrapperDynMethod wrappedMethod)
        {
            return FormatClrMethodSignature(wrappedMethod.Method, activeArgumentIndex);
        }

        (string ParamName, Type ParamType)[] parameters = method.Params ?? [];
        return method.Name + "(" + string.Join(", ", parameters.Select((parameter, index) =>
            FormatActiveParameter(FormatDynParameterHint(method, index), index == activeArgumentIndex))) + ") : " + FormatHintTypeName(method.ReturnType)
            + FormatActiveArgumentSuffix(activeArgumentIndex, parameters.Length);
    }

    private static string FormatActiveArgumentSuffix(int activeArgumentIndex, int parameterCount)
    {
        return " [arg " + (activeArgumentIndex + 1) + "/" + Math.Max(parameterCount, activeArgumentIndex + 1) + "]";
    }

    private static bool IsActiveParameter(System.Reflection.ParameterInfo[] parameters, int parameterIndex, int activeArgumentIndex)
    {
        if (parameterIndex == activeArgumentIndex)
        {
            return true;
        }

        return parameters.Length > 0
            && parameterIndex == parameters.Length - 1
            && activeArgumentIndex >= parameterIndex
            && parameters[parameterIndex].GetCustomAttributes(typeof(ParamArrayAttribute), inherit: false).Length > 0;
    }

    private static string FormatActiveParameter(string text, bool isActive)
    {
        return isActive ? ">> " + text + " <<" : text;
    }

    private void UpdateSaveButtonState(bool canSave)
    {
        if (this.bttnSaveMember is not null)
        {
            this.bttnSaveMember.IsEnabled = canSave;
            this.bttnSaveMember.ToolTip = canSave
                ? "Save current script back to the opened ReflectionScript extension member"
                : "Resolve analyzer diagnostics before saving";
        }

        if (this.bttnSaveToMember is not null)
        {
            this.bttnSaveToMember.IsEnabled = canSave;
            this.bttnSaveToMember.ToolTip = canSave
                ? "Save current script to selected ReflectionScript extension member"
                : "Resolve analyzer diagnostics before saving";
        }

        if (this.bttnSaveAsMember is not null)
        {
            this.bttnSaveAsMember.IsEnabled = canSave;
            this.bttnSaveAsMember.ToolTip = canSave
                ? "Save current script as a new ReflectionScript extension member"
                : "Resolve analyzer diagnostics before saving";
        }
    }

    private bool CanSaveCurrentScript()
    {
        RefreshScriptDiagnostics();
        if (this.currentScriptAnalysis?.Success == false)
        {
            ShowEditorMessage("Resolve analyzer diagnostics before saving: " + this.currentScriptAnalysis.ErrorMessage);
            return false;
        }

        return true;
    }

    private bool IsScriptDirty()
    {
        return !string.Equals(this.txtScript.Text ?? "", this.savedScriptSnapshot ?? "", StringComparison.Ordinal);
    }

    private void MarkScriptClean()
    {
        this.savedScriptSnapshot = this.txtScript?.Text ?? "";
        RefreshDirtyState();
    }

    private void RefreshDirtyState()
    {
        if (this.txtScript is null)
        {
            return;
        }

        string documentName = this.currentTemporaryDraft?.Name
            ?? (string.IsNullOrWhiteSpace(this.currentExtensionMemberKey)
                ? ""
                : DynHost.GetExtensionMemberLocalName(this.currentExtensionMemberKey));
        this.Title = EditorTitle
            + (string.IsNullOrWhiteSpace(documentName) ? "" : " - " + documentName)
            + (IsScriptDirty() ? " *" : "");
    }

    private bool ConfirmCurrentDocumentChange(string action)
    {
        CaptureCurrentTestAssignments();
        if (!IsScriptDirty())
        {
            CaptureCurrentTemporaryDraft(checkpoint: false);
            return true;
        }

        MessageBoxResult result = MessageBox.Show(
            this,
            "Before you " + action + ":\n\n"
                + (this.currentTemporaryDraft is null
                    ? "The current member has unsaved changes.\n\nYes: save changes\nNo: discard changes\nCancel: remain here"
                    : "The current temporary script has changes.\n\nYes: save it as an EM\nNo: keep it as a temporary draft\nCancel: remain here"),
            "ReflectionScript Editor",
            MessageBoxButton.YesNoCancel,
            MessageBoxImage.Warning);
        if (result == MessageBoxResult.Cancel)
        {
            return false;
        }

        if (result == MessageBoxResult.Yes)
        {
            SaveCurrentMemberSource();
            return !IsScriptDirty();
        }

        if (this.currentTemporaryDraft is not null)
        {
            CaptureCurrentTemporaryDraft(checkpoint: true);
        }

        return true;
    }

    private void CaptureCurrentTemporaryDraft(bool checkpoint)
    {
        if (this.currentTemporaryDraft is null)
        {
            return;
        }

        this.currentTemporaryDraft.Source = this.txtScript.Text ?? "";
        this.currentTemporaryDraft.CaretIndex = this.txtScript.CaretIndex;
        this.currentTemporaryDraft.TestAssignments = this.txtTestAssignments.Text ?? "";
        if (checkpoint)
        {
            this.currentTemporaryDraft.CheckpointSource = this.currentTemporaryDraft.Source;
            this.savedScriptSnapshot = this.currentTemporaryDraft.CheckpointSource;
            RefreshDirtyState();
        }
    }

    private void CreateTemporaryDraft(string source, bool select)
    {
        TemporaryScriptDraft draft = new(
            "[not member " + this.nextTemporaryDraftNumber++ + "]",
            source ?? "return this");
        this.temporaryDrafts.Add(draft);
        if (select)
        {
            LoadTemporaryDraft(draft);
        }

        RefreshScriptMemberList();
    }

    private void LoadTemporaryDraft(TemporaryScriptDraft draft)
    {
        this.currentTemporaryDraft = draft;
        this.currentExtensionMemberKey = null;
        this.pendingDraftMember = draft.MemberTemplate;
        this.pendingDraftSaveHostPath = draft.SaveHostPath;
        if (draft.MemberTemplate is not null)
        {
            ConfigureEditorMemberContext(draft.MemberTemplate, draft.TestAssignments);
        }
        else
        {
            this.editorVariableTypes.Clear();
            SetTestAssignments(RemoveTestValuesHelpComment(draft.TestAssignments));
        }

        this.txtScript.Text = draft.Source;
        this.savedScriptSnapshot = draft.CheckpointSource;
        this.txtScript.CaretIndex = Math.Clamp(draft.CaretIndex, 0, this.txtScript.Text.Length);
        RefreshDirtyState();
        RefreshScriptDiagnostics();
        RefreshScriptInferredVariableTypes();
        RefreshHints();
        RefreshHostSummary();
        RefreshMemberInfo();
        SelectCurrentDocumentInCombo();
    }

    private bool IsCurrentDocument(ScriptMemberListItem item)
    {
        return item is not null
            && ((item.Draft is not null && ReferenceEquals(item.Draft, this.currentTemporaryDraft))
                || (item.Draft is null
                    && this.currentTemporaryDraft is null
                    && string.Equals(item.Key, this.currentExtensionMemberKey, StringComparison.Ordinal)));
    }

    private void SelectCurrentDocumentInCombo(string selectedKey = null)
    {
        bool previousSuppression = this.suppressMemberSelectionChange;
        this.suppressMemberSelectionChange = true;
        try
        {
            foreach (object item in this.comboScriptMembers.Items)
            {
                if (item is not ScriptMemberListItem scriptItem)
                {
                    continue;
                }

                bool selected = !string.IsNullOrWhiteSpace(selectedKey)
                    ? string.Equals(scriptItem.Key, selectedKey, StringComparison.Ordinal)
                    : IsCurrentDocument(scriptItem);
                if (selected)
                {
                    this.comboScriptMembers.SelectedItem = scriptItem;
                    return;
                }
            }

            this.comboScriptMembers.SelectedItem = null;
        }
        finally
        {
            this.suppressMemberSelectionChange = previousSuppression;
        }
    }

    private void Window_Closing(object sender, CancelEventArgs e)
    {
        if (!this.IsVisible)
        {
            this.closeConfirmed = true;
            return;
        }

        if (this.closeConfirmed)
        {
            return;
        }

        if (!ConfirmCurrentDocumentChange("close the editor"))
        {
            e.Cancel = true;
            return;
        }

        if (this.temporaryDrafts.Count > 0)
        {
            MessageBoxResult result = MessageBox.Show(
                this,
                "Close the editor and discard " + this.temporaryDrafts.Count + " temporary script"
                    + (this.temporaryDrafts.Count == 1 ? "" : "s") + "?",
                "ReflectionScript Editor",
                MessageBoxButton.OKCancel,
                MessageBoxImage.Warning);
            if (result != MessageBoxResult.OK)
            {
                e.Cancel = true;
                return;
            }
        }

        this.closeConfirmed = true;
    }

    private int CountCurrentHostScriptMembers()
    {
        return this.Host.ExtensionMembers
            .Count(item => DynHost.IsCurrentHostExtensionKey(item.Key)
                && item.Value is ReflectionScriptDynProperty or ReflectionScriptDynMethod);
    }

    private static string GetDefaultPrototypePackageRoot()
    {
        string documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        string root = Path.Combine(
            string.IsNullOrWhiteSpace(documents) ? Path.GetTempPath() : documents,
            "AutoWin.Prototypes");
        Directory.CreateDirectory(root);
        return root;
    }

    private static string GetDefaultEmLibraryRoot()
    {
        string documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        string root = Path.Combine(
            string.IsNullOrWhiteSpace(documents) ? Path.GetTempPath() : documents,
            "AutoWin.EMLibrary");
        Directory.CreateDirectory(root);
        return root;
    }

    private IReadOnlyList<ReflectionScriptPrototypeExportMemberPreview> BuildPrototypeExportMemberPreviews()
    {
        return this.Host.ExtensionMembers
            .Where(item => DynHost.IsCurrentHostExtensionKey(item.Key))
            .Where(item => item.Value is ReflectionScriptDynProperty or ReflectionScriptDynMethod)
            .OrderBy(item => item.Key, StringComparer.Ordinal)
            .Select(item =>
            {
                ReflectionScriptExtensionMemberIdentity identity = ReflectionScriptExtensionMemberIdentity.Parse(item.Key);
                return new ReflectionScriptPrototypeExportMemberPreview
                {
                    ExtensionMemberKey = item.Key,
                    Role = identity.IsMainFork ? "Generated" : "Inventory",
                    Kind = item.Value is ReflectionScriptDynMethod ? "method" : "property",
                    IdentityText = identity.IsMainFork
                        ? identity.RootName + " / main"
                        : identity.RootName + " / " + identity.Minor,
                    Signature = ReflectionScriptDynMemberFormatter.FormatSignature(item.Value, FormatTraceTypeName)
                };
            })
            .ToArray();
    }

    private string CreateDefaultPrototypeClassName()
    {
        string prototypeHash = this.prototypePackageService.ComputePrototypeHash(
            this.Host,
            new ReflectionScriptPrototypePackageOptions
            {
                GenerationMode = ReflectionScriptCSharpGenerationMode.InheritedClass
            });
        string typeName = this.Host.DataType?.Name ?? this.Host.DefType?.Name ?? "Prototype";
        return SanitizeCSharpIdentifier(typeName, "Prototype") + "__" + prototypeHash[..12];
    }

    private string CreateCurrentDataTypeClassName()
    {
        string typeName = this.Host.DataType?.Name ?? this.Host.DefType?.Name ?? "Prototype";
        return SanitizeCSharpIdentifier(typeName, "Prototype");
    }

    private static string FormatPrototypePackageExportResult(ReflectionScriptPrototypePackageResult result)
    {
        result ??= new ReflectionScriptPrototypePackageResult();
        int generatedCount = result.Members.Count(member => string.Equals(member.Role, "Generated", StringComparison.Ordinal));
        int inventoryCount = result.Members.Count(member => string.Equals(member.Role, "Inventory", StringComparison.Ordinal));
        int fallbackCount = 0;
        try
        {
            string json = File.Exists(result.GeneratedManifestPath)
                ? File.ReadAllText(result.GeneratedManifestPath)
                : "";
            if (!string.IsNullOrWhiteSpace(json))
            {
                ReflectionScriptPrototypePackageGeneratedManifest manifest =
                    System.Text.Json.JsonSerializer.Deserialize<ReflectionScriptPrototypePackageGeneratedManifest>(json);
                fallbackCount = manifest?.Members?.Count(member => member.UsesRuntimeFallback) ?? 0;
            }
        }
        catch (Exception)
        {
            fallbackCount = 0;
        }

        StringBuilder text = new();
        text.AppendLine("Prototype package exported.");
        text.AppendLine("Package: " + result.PackageDirectory);
        text.AppendLine("Prototype manifest: " + result.PrototypeManifestPath);
        text.AppendLine("Generated source: " + result.GeneratedSourcePath);
        text.AppendLine("Generated manifest: " + result.GeneratedManifestPath);
        text.AppendLine("Generation mode: " + result.GenerationMode);
        if (!string.IsNullOrWhiteSpace(result.BaseTypeName))
        {
            text.AppendLine("Base type: " + result.BaseTypeName);
            text.AppendLine("Inherits base type: " + result.InheritsBaseType);
        }

        text.AppendLine("Script inventory: " + result.Members.Length);
        text.AppendLine("Generated members: " + generatedCount);
        text.AppendLine("Inventory-only forks/members: " + inventoryCount);
        text.AppendLine("Runtime fallback members: " + fallbackCount);
        foreach (ReflectionScriptCSharpGenerationIssue issue in result.GenerationIssues)
        {
            text.AppendLine("Generation issue: " + issue.Code + " | " + issue.Message);
        }

        if (result.Members.Length > 0)
        {
            text.AppendLine();
            text.AppendLine("Members:");
            foreach (ReflectionScriptPrototypePackageMember member in result.Members)
            {
                text.AppendLine("- " + member.Role + " | " + member.ExtensionMemberKey + " | " + member.ScriptHash);
            }
        }

        return text.ToString().TrimEnd();
    }

    private static string FormatPrototypePackageSnapshotResult(ReflectionScriptPrototypePackageSnapshot snapshot)
    {
        snapshot ??= new ReflectionScriptPrototypePackageSnapshot();
        StringBuilder text = new();
        text.AppendLine(snapshot.Success ? "Prototype package loaded." : "Prototype package loaded with issues.");
        text.AppendLine("Package: " + snapshot.PackageDirectory);
        text.AppendLine("Prototype manifest: " + snapshot.PrototypeManifestPath);
        text.AppendLine("Prototype hash: " + snapshot.PrototypeHash);
        if (snapshot.PrototypeManifest is not null)
        {
            text.AppendLine("Generated type: "
                + snapshot.PrototypeManifest.GeneratedNamespace
                + "."
                + snapshot.PrototypeManifest.GeneratedClass);
            text.AppendLine("Root data type: " + snapshot.PrototypeManifest.RootDataType);
            text.AppendLine("Generation mode: " + snapshot.PrototypeManifest.GenerationMode);
            text.AppendLine("Base type: " + snapshot.PrototypeManifest.BaseType);
            text.AppendLine("Inherits base type: " + snapshot.PrototypeManifest.InheritsBaseType);
        }

        text.AppendLine("Generated source: " + snapshot.GeneratedSourcePath);
        text.AppendLine("Generated manifest: " + snapshot.GeneratedManifestPath);
        text.AppendLine("Script inventory: " + snapshot.Scripts.Length);
        text.AppendLine("Generated members: " + snapshot.Scripts.Count(script => string.Equals(script.Role, "Generated", StringComparison.Ordinal)));
        text.AppendLine("Inventory-only forks/members: " + snapshot.Scripts.Count(script => !string.Equals(script.Role, "Generated", StringComparison.Ordinal)));
        text.AppendLine("Runtime fallback members: " + snapshot.Scripts.Count(script => script.UsesRuntimeFallback));
        text.AppendLine("Snapshot file: " + (string.IsNullOrWhiteSpace(snapshot.PrototypeSnapshotPath) ? "(none)" : snapshot.PrototypeSnapshotPath));
        text.AppendLine("Snapshot exists: " + snapshot.PrototypeSnapshotExists);
        text.AppendLine("Snapshot recorded hash: " + snapshot.PrototypeSnapshotHash);
        text.AppendLine("Snapshot computed hash: " + snapshot.PrototypeSnapshotComputedHash);
        text.AppendLine("Snapshot hash matches: " + snapshot.PrototypeSnapshotHashMatches);
        if (!string.IsNullOrWhiteSpace(snapshot.PrototypeSnapshotError))
        {
            text.AppendLine("Snapshot export error: " + snapshot.PrototypeSnapshotError);
        }

        if (snapshot.Scripts.Length > 0)
        {
            text.AppendLine();
            text.AppendLine("Scripts:");
            foreach (ReflectionScriptPrototypePackageLoadedScript script in snapshot.Scripts)
            {
                text.AppendLine("- "
                    + script.Role
                    + " | "
                    + script.ExtensionMemberKey
                    + " | "
                    + script.ScriptHash
                    + " | "
                    + script.ScriptPath);
            }
        }

        foreach (ReflectionScriptPrototypePackageLoadIssue issue in snapshot.Issues ?? [])
        {
            text.AppendLine();
            text.AppendLine("Issue: " + issue.Severity + " | " + issue.Code + " | " + issue.Message);
            if (!string.IsNullOrWhiteSpace(issue.Path))
            {
                text.AppendLine("Path: " + issue.Path);
            }
        }

        return text.ToString().TrimEnd();
    }

    private static string FormatPrototypeCompileResult(ReflectionScriptPrototypeCompileResult result)
    {
        result ??= new ReflectionScriptPrototypeCompileResult
        {
            Status = "Error",
            Message = "No compile result was returned."
        };

        StringBuilder text = new();
        text.AppendLine(result.Success ? "Prototype package compiled." : "Prototype package compile failed.");
        text.AppendLine("Status: " + result.Status);
        if (!string.IsNullOrWhiteSpace(result.Message))
        {
            text.AppendLine("Message: " + result.Message.Trim());
        }

        if (!string.IsNullOrWhiteSpace(result.GeneratedTypeFullName))
        {
            text.AppendLine("Generated type: " + result.GeneratedTypeFullName);
        }

        if (result.CompileResult is not null)
        {
            text.AppendLine("Assembly: " + result.CompileResult.OutputAssemblyPath);
            text.AppendLine("Project: " + result.CompileResult.ProjectPath);
            text.AppendLine("Exit code: " + result.CompileResult.ExitCode);
        }

        if (!string.IsNullOrWhiteSpace(result.CompileManifestPath))
        {
            text.AppendLine("Compile manifest: " + result.CompileManifestPath);
        }

        AppendPrototypeCompileDiagnostics(text, result.Diagnostics);
        return text.ToString().TrimEnd();
    }

    private static string FormatPrototypeCandidateBuildResult(
        ReflectionScriptPrototypePackageResult package,
        ReflectionScriptPrototypeCompileResult compile)
    {
        StringBuilder text = new();
        text.AppendLine(compile?.Success == true
            ? "Prototype candidate built."
            : "Prototype package exported, but compile failed.");
        if (package is not null)
        {
            text.AppendLine("Package: " + package.PackageDirectory);
            text.AppendLine("Prototype hash: " + package.PrototypeHash);
            text.AppendLine("Generated source: " + package.GeneratedSourcePath);
        }

        if (compile is not null)
        {
            text.AppendLine("Compile status: " + compile.Status);
            if (!string.IsNullOrWhiteSpace(compile.GeneratedTypeFullName))
            {
                text.AppendLine("Generated type: " + compile.GeneratedTypeFullName);
            }

            if (compile.CompileResult is not null)
            {
                text.AppendLine("Assembly: " + compile.CompileResult.OutputAssemblyPath);
                text.AppendLine("Exit code: " + compile.CompileResult.ExitCode);
            }

            if (!string.IsNullOrWhiteSpace(compile.CompileManifestPath))
            {
                text.AppendLine("Compile manifest: " + compile.CompileManifestPath);
            }

            if (!compile.Success && !string.IsNullOrWhiteSpace(compile.Message))
            {
                text.AppendLine("Error: " + compile.Message.Trim());
            }

            AppendPrototypeCompileDiagnostics(text, compile.Diagnostics);
        }

        return text.ToString().TrimEnd();
    }

    private static void AppendPrototypeCompileDiagnostics(
        StringBuilder text,
        ReflectionScriptPrototypeCompileDiagnostic[] diagnostics)
    {
        if (diagnostics is null || diagnostics.Length == 0)
        {
            return;
        }

        text.AppendLine();
        text.AppendLine("Compile diagnostics:");
        foreach (ReflectionScriptPrototypeCompileDiagnostic diagnostic in diagnostics)
        {
            text.AppendLine("- "
                + diagnostic.Severity
                + " "
                + diagnostic.Code
                + " at generated line "
                + diagnostic.GeneratedLine
                + ", column "
                + diagnostic.GeneratedColumn
                + ": "
                + diagnostic.Message);
            if (!string.IsNullOrWhiteSpace(diagnostic.ExtensionMemberKey))
            {
                text.AppendLine("  EM: " + diagnostic.ExtensionMemberKey);
            }

            if (!string.IsNullOrWhiteSpace(diagnostic.ScriptHash))
            {
                text.AppendLine("  Script hash: " + diagnostic.ScriptHash);
            }

            if (!string.IsNullOrWhiteSpace(diagnostic.ScriptPath))
            {
                text.AppendLine("  Script file: " + diagnostic.ScriptPath);
            }
        }
    }

    private static string FormatPrototypeCandidateDeleteResults(ReflectionScriptPrototypeCandidateDeleteResult[] results)
    {
        results ??= [];
        int deletedCount = results.Count(result => result.Success);
        int failedCount = results.Length - deletedCount;
        StringBuilder text = new();
        text.AppendLine("Prototype candidate pruning complete.");
        text.AppendLine("Deleted: " + deletedCount);
        text.AppendLine("Failed: " + failedCount);
        foreach (ReflectionScriptPrototypeCandidateDeleteResult result in results)
        {
            text.AppendLine();
            text.AppendLine((result.Success ? "Deleted" : "Failed") + ": " + result.PackageDirectory);
            text.AppendLine("Status: " + result.Status);
            if (!string.IsNullOrWhiteSpace(result.PrototypeHash))
            {
                text.AppendLine("Prototype hash: " + result.PrototypeHash);
            }

            if (!string.IsNullOrWhiteSpace(result.Message))
            {
                text.AppendLine("Message: " + result.Message);
            }
        }

        return text.ToString().TrimEnd();
    }

    private static string FormatPrototypeSourceLookupResult(ReflectionScriptPrototypeSourceLookupResult result)
    {
        result ??= new ReflectionScriptPrototypeSourceLookupResult();
        StringBuilder text = new();
        text.AppendLine(result.Found ? "Script source located." : "Script source was not found.");
        if (!string.IsNullOrWhiteSpace(result.ScriptHash))
        {
            text.AppendLine("Script hash: " + result.ScriptHash);
        }

        text.AppendLine("Matches: " + result.Matches.Length);
        foreach (ReflectionScriptPrototypeSourceMatch match in result.Matches)
        {
            text.AppendLine();
            text.AppendLine("Extension member: " + match.ExtensionMemberKey);
            text.AppendLine("Generated member: " + match.GeneratedMember);
            text.AppendLine("Role: " + match.Role);
            text.AppendLine("Package: " + match.PackageDirectory);
            text.AppendLine("Prototype: " + match.PrototypeManifestPath);
            if (!string.IsNullOrWhiteSpace(match.PrototypeHostId))
            {
                text.AppendLine("Prototype host id: " + match.PrototypeHostId);
            }

            if (!string.IsNullOrWhiteSpace(match.PrototypeRecSite))
            {
                text.AppendLine("Prototype recsite: " + ReflectionScriptRecSiteDisplay.ShortHex(match.PrototypeRecSite));
            }

            text.AppendLine("Generated source: " + match.GeneratedSourcePath);
            text.AppendLine("Script file: " + match.ScriptPath);
            text.AppendLine("Metadata: " + match.ScriptMetadataPath);
            text.AppendLine("Script recsite: " + match.RecSiteText);
            text.AppendLine(match.RecSiteHistoryText);
            if (!string.IsNullOrWhiteSpace(match.GeneratedClass))
            {
                text.AppendLine("Generated class: " + match.GeneratedClass);
            }

            if (!string.IsNullOrWhiteSpace(match.RootDataType))
            {
                text.AppendLine("Root data type: " + match.RootDataType);
            }

            text.AppendLine("Source:");
            text.AppendLine(match.ScriptSource ?? "");
        }

        foreach (ReflectionScriptPrototypeSourceLookupIssue issue in result.Issues ?? [])
        {
            text.AppendLine();
            text.AppendLine("Issue: " + issue.Severity + " | " + issue.Code + " | " + issue.Message);
            if (!string.IsNullOrWhiteSpace(issue.Path))
            {
                text.AppendLine("Path: " + issue.Path);
            }
        }

        return text.ToString().TrimEnd();
    }

    private string FormatEmLibraryIndex(
        ReflectionScriptEmLibraryIndex index,
        string libraryRoot,
        string query)
    {
        index ??= new ReflectionScriptEmLibraryIndex();
        string normalizedQuery = (query ?? "").Trim();
        ReflectionScriptEmLibraryEntry[] entries = index.Entries ?? [];
        if (!string.IsNullOrWhiteSpace(normalizedQuery))
        {
            entries = entries
                .Where(entry => EmLibraryEntryMatches(entry, libraryRoot, normalizedQuery))
                .ToArray();
        }

        Dictionary<string, string> currentHostHashes = this.Host.ExtensionMembers
            .Where(item => DynHost.IsCurrentHostExtensionKey(item.Key))
            .Where(item => item.Value is ReflectionScriptDynProperty or ReflectionScriptDynMethod)
            .GroupBy(item => ReflectionScriptFingerprint.GetOrCreate(item.Value).CombinedFingerprintHex, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(
                group => group.Key,
                group => string.Join(", ", group.Select(item => item.Key).OrderBy(key => key, StringComparer.Ordinal)),
                StringComparer.OrdinalIgnoreCase);

        StringBuilder text = new();
        text.AppendLine("EM library: " + libraryRoot);
        text.AppendLine("Index entries: " + (index.Entries?.Length ?? 0));
        if (!string.IsNullOrWhiteSpace(normalizedQuery))
        {
            text.AppendLine("Search: " + normalizedQuery);
            text.AppendLine("Matches: " + entries.Length);
        }

        foreach (ReflectionScriptEmLibraryEntry entry in entries.Take(50))
        {
            string absoluteScriptPath = ResolveEmLibraryPath(libraryRoot, entry.ScriptPath);
            currentHostHashes.TryGetValue(entry.ScriptHash, out string currentMemberKey);
            text.AppendLine();
            text.AppendLine("Script hash: " + entry.ScriptHash);
            text.AppendLine("Script file: " + absoluteScriptPath);
            text.AppendLine("Source length: " + entry.SourceLength);
            text.AppendLine("References: " + (entry.References?.Length ?? 0));
            if (!string.IsNullOrWhiteSpace(currentMemberKey))
            {
                text.AppendLine("Current host already has matching EM: " + currentMemberKey);
            }

            foreach (ReflectionScriptEmLibraryReference reference in (entry.References ?? []).Take(5))
            {
                text.AppendLine("- "
                    + reference.ExtensionMemberKey
                    + " | "
                    + reference.Kind
                    + " | "
                    + reference.Role
                    + " | "
                    + reference.PackageDirectory);
            }

            string source = TryReadShortText(absoluteScriptPath, maxLength: 500);
            if (!string.IsNullOrWhiteSpace(source))
            {
                text.AppendLine("Source preview:");
                text.AppendLine(source);
            }
        }

        if (entries.Length > 50)
        {
            text.AppendLine();
            text.AppendLine("Only the first 50 matches are shown.");
        }

        return text.ToString().TrimEnd();
    }

    private IEnumerable<EmLibraryScriptListItem> BuildEmLibraryScriptListItems(
        ReflectionScriptEmLibraryIndex index,
        string libraryRoot,
        string query)
    {
        index ??= new ReflectionScriptEmLibraryIndex();
        string normalizedQuery = (query ?? "").Trim();
        Dictionary<string, string> currentHostHashes = this.Host.ExtensionMembers
            .Where(item => DynHost.IsCurrentHostExtensionKey(item.Key))
            .Where(item => item.Value is ReflectionScriptDynProperty or ReflectionScriptDynMethod)
            .GroupBy(item => ReflectionScriptFingerprint.GetOrCreate(item.Value).CombinedFingerprintHex, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(
                group => group.Key,
                group => string.Join(", ", group.Select(item => item.Key).OrderBy(key => key, StringComparer.Ordinal)),
                StringComparer.OrdinalIgnoreCase);

        foreach (ReflectionScriptEmLibraryEntry entry in (index.Entries ?? [])
            .Where(entry => EmLibraryEntryMatches(entry, libraryRoot, normalizedQuery)))
        {
            string scriptFile = ResolveEmLibraryPath(libraryRoot, entry.ScriptPath);
            string sourcePreview = TryReadShortText(scriptFile, maxLength: 240)
                .Replace(Environment.NewLine, " ")
                .Replace("\r", " ")
                .Replace("\n", " ");
            currentHostHashes.TryGetValue(entry.ScriptHash, out string currentMemberKey);
            ReflectionScriptEmLibraryReference[] references = entry.References ?? [];
            if (references.Length == 0)
            {
                yield return new EmLibraryScriptListItem
                {
                    ScriptHash = entry.ScriptHash,
                    ScriptFile = scriptFile,
                    SourceLength = entry.SourceLength,
                    CurrentHostMember = currentMemberKey ?? "",
                    SourcePreview = sourcePreview
                };
                continue;
            }

            foreach (ReflectionScriptEmLibraryReference reference in references)
            {
                ReflectionScriptPrototypePackageScriptMetadata metadata =
                    TryLoadEmLibraryReferenceMetadata(reference, entry.ScriptHash);
                yield return new EmLibraryScriptListItem
                {
                    ScriptHash = entry.ScriptHash,
                    ScriptFile = scriptFile,
                    SourceLength = entry.SourceLength,
                    CurrentHostMember = currentMemberKey ?? "",
                    PrototypeHash = reference.PrototypeHash ?? "",
                    PackageDirectory = reference.PackageDirectory ?? "",
                    ExtensionMemberKey = reference.ExtensionMemberKey ?? "",
                    LocalName = reference.LocalName ?? "",
                    Kind = reference.Kind ?? "",
                    Signature = string.IsNullOrWhiteSpace(reference.Signature) ? metadata?.Signature ?? "" : reference.Signature,
                    Role = reference.Role ?? "",
                    PackageScriptPath = metadata?.EmLibraryScriptPath ?? "",
                    WasTranslated = metadata?.WasTranslated,
                    UsesRuntimeFallback = metadata?.UsesRuntimeFallback,
                    SourcePreview = sourcePreview
                };
            }
        }
    }

    private ReflectionScriptPrototypePackageScriptMetadata TryLoadEmLibraryReferenceMetadata(
        ReflectionScriptEmLibraryReference reference,
        string scriptHash)
    {
        if (reference is null || string.IsNullOrWhiteSpace(reference.PackageDirectory))
        {
            return null;
        }

        try
        {
            ReflectionScriptPrototypePackageSnapshot snapshot = this.prototypePackageService.LoadPackage(reference.PackageDirectory);
            return (snapshot.Scripts ?? [])
                .Where(script => string.Equals(script.ExtensionMemberKey, reference.ExtensionMemberKey, StringComparison.Ordinal)
                    && string.Equals(script.ScriptHash, scriptHash, StringComparison.OrdinalIgnoreCase))
                .Select(script => script.ScriptMetadata)
                .FirstOrDefault(metadata => metadata is not null);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Text.Json.JsonException or InvalidOperationException or ArgumentException)
        {
            return null;
        }
    }

    private static string FormatEmLibraryScriptListItem(EmLibraryScriptListItem item)
    {
        if (item is null)
        {
            return "";
        }

        StringBuilder text = new();
        text.AppendLine("Script hash: " + item.ScriptHash);
        text.AppendLine("Script file: " + item.ScriptFile);
        text.AppendLine("EM: " + item.ExtensionMemberKey);
        text.AppendLine("Kind: " + item.Kind);
        text.AppendLine("Signature: " + item.Signature);
        text.AppendLine("Role: " + item.Role);
        text.AppendLine("Package: " + item.PackageDirectory);
        if (item.WasTranslated.HasValue)
        {
            text.AppendLine("Translated: " + item.WasTranslated.Value);
        }

        if (item.UsesRuntimeFallback.HasValue)
        {
            text.AppendLine("Runtime fallback: " + item.UsesRuntimeFallback.Value);
        }

        if (!string.IsNullOrWhiteSpace(item.CurrentHostMember))
        {
            text.AppendLine("Current host already has matching EM: " + item.CurrentHostMember);
        }

        return text.ToString().TrimEnd();
    }

    private string FormatEmLibraryScriptCompare(EmLibraryScriptListItem item, string librarySource)
    {
        StringBuilder text = new();
        text.AppendLine("EM library script compare");
        text.AppendLine(FormatEmLibraryScriptListItem(item));
        text.AppendLine();

        string currentKey = !string.IsNullOrWhiteSpace(item.CurrentHostMember)
            ? item.CurrentHostMember.Split(',').Select(part => part.Trim()).FirstOrDefault()
            : "";
        if (string.IsNullOrWhiteSpace(currentKey)
            && !string.IsNullOrWhiteSpace(item.LocalName)
            && this.extensionMemberEditorService.TryLoad(this.Host, item.LocalName, out ReflectionScriptEditableMember sameNameMember, out _))
        {
            currentKey = sameNameMember.ExtensionMemberKey;
        }

        if (!string.IsNullOrWhiteSpace(currentKey)
            && this.extensionMemberEditorService.TryLoad(this.Host, currentKey, out ReflectionScriptEditableMember currentMember, out _))
        {
            text.AppendLine("Current host comparison EM: " + currentMember.ExtensionMemberKey);
            text.AppendLine("Current signature: " + FormatEditableMemberSignature(currentMember));
            text.AppendLine("Library signature: " + item.Signature);
            text.AppendLine("Current source hash: " + ReflectionScriptFingerprint.Create(currentMember.Source ?? "").CombinedFingerprintHex);
            text.AppendLine("Library source hash: " + item.ScriptHash);
            text.AppendLine();
            text.AppendLine("Current source preview:");
            text.AppendLine(TrimForPreview(currentMember.Source, 1200));
            text.AppendLine();
        }
        else
        {
            text.AppendLine("No current-host EM with the same hash or local name was found.");
            text.AppendLine();
        }

        text.AppendLine("Library source preview:");
        text.AppendLine(TrimForPreview(librarySource, 1600));
        return text.ToString().TrimEnd();
    }

    private bool TryCreateEmLibraryDraft(
        EmLibraryScriptListItem item,
        string source,
        out ReflectionScriptEditableMember draft,
        out string message)
    {
        Type objectType = this.Host.DataType ?? this.Host.DefType ?? typeof(object);
        if (TryParseEmLibrarySignature(
            item.Signature,
            out string name,
            out ReflectionScriptEditableMemberKind kind,
            out Type returnType,
            out (string, Type)[] parameters,
            out object[] defaultValues,
            out message))
        {
            draft = new ReflectionScriptEditableMember
            {
                Kind = kind,
                Name = string.IsNullOrWhiteSpace(name) ? item.LocalName : name,
                ObjectType = objectType,
                ReturnType = returnType ?? typeof(object),
                Parameters = parameters ?? [],
                ArgDefaultValues = defaultValues,
                Source = source
            };
            message = "Draft metadata recovered from package signature.";
            return true;
        }

        draft = new ReflectionScriptEditableMember
        {
            Kind = string.Equals(item.Kind, "Method", StringComparison.OrdinalIgnoreCase)
                ? ReflectionScriptEditableMemberKind.Method
                : ReflectionScriptEditableMemberKind.Property,
            Name = string.IsNullOrWhiteSpace(item.LocalName) ? "Script" : item.LocalName,
            ObjectType = objectType,
            ReturnType = typeof(object),
            Source = source
        };
        message = "Draft opened with fallback metadata because signature recovery failed: " + message;
        return true;
    }

    private static bool TryParseEmLibrarySignature(
        string signature,
        out string name,
        out ReflectionScriptEditableMemberKind kind,
        out Type returnType,
        out (string, Type)[] parameters,
        out object[] defaultValues,
        out string errorMessage)
    {
        name = "";
        kind = ReflectionScriptEditableMemberKind.Property;
        returnType = typeof(object);
        parameters = [];
        defaultValues = null;
        errorMessage = "";

        string text = signature?.Trim() ?? "";
        int returnSeparator = text.LastIndexOf(" : ", StringComparison.Ordinal);
        if (returnSeparator < 0)
        {
            errorMessage = "Signature return type separator was not found.";
            return false;
        }

        string returnTypeName = text[(returnSeparator + 3)..].Trim();
        if (!ReflectionScriptTypeCatalog.TryResolveTypeName(returnTypeName, out returnType))
        {
            errorMessage = "Return type not found: " + returnTypeName;
            return false;
        }

        string head = text[..returnSeparator].Trim();
        int openParen = head.IndexOf('(');
        if (openParen < 0)
        {
            kind = ReflectionScriptEditableMemberKind.Property;
            name = head.Trim();
            return !string.IsNullOrWhiteSpace(name);
        }

        int closeParen = head.LastIndexOf(')');
        if (closeParen < openParen)
        {
            errorMessage = "Method parameter list is incomplete.";
            return false;
        }

        kind = ReflectionScriptEditableMemberKind.Method;
        name = head[..openParen].Trim();
        if (string.IsNullOrWhiteSpace(name))
        {
            errorMessage = "Method name is missing.";
            return false;
        }

        List<(string, Type)> parsedParameters = [];
        List<object> parsedDefaults = [];
        bool hasSeenDefault = false;
        foreach (string parameterText in SplitSignatureParameterList(head[(openParen + 1)..closeParen]))
        {
            if (string.IsNullOrWhiteSpace(parameterText))
            {
                continue;
            }

            if (!TryParseSignatureParameter(parameterText, out string parameterName, out Type parameterType, out bool hasDefault, out object defaultValue, out errorMessage))
            {
                return false;
            }

            if (!hasDefault && hasSeenDefault)
            {
                errorMessage = "Parameter default values must be trailing.";
                return false;
            }

            parsedParameters.Add((parameterName, parameterType));
            if (hasDefault)
            {
                hasSeenDefault = true;
                parsedDefaults.Add(defaultValue);
            }
        }

        parameters = parsedParameters.ToArray();
        defaultValues = parsedDefaults.Count == 0 ? null : parsedDefaults.ToArray();
        return true;
    }

    private static bool TryParseSignatureParameter(
        string text,
        out string name,
        out Type type,
        out bool hasDefault,
        out object defaultValue,
        out string errorMessage)
    {
        name = "";
        type = typeof(object);
        hasDefault = false;
        defaultValue = null;
        errorMessage = "";

        int equalsIndex = FindTopLevelSignatureChar(text, '=');
        string left = equalsIndex < 0 ? text.Trim() : text[..equalsIndex].Trim();
        string defaultText = equalsIndex < 0 ? "" : text[(equalsIndex + 1)..].Trim();
        int colonIndex = left.IndexOf(" : ", StringComparison.Ordinal);
        if (colonIndex < 0)
        {
            errorMessage = "Parameter type separator was not found: " + text;
            return false;
        }

        name = left[..colonIndex].Trim();
        if (name.StartsWith("params ", StringComparison.Ordinal))
        {
            name = name["params ".Length..].Trim();
        }

        if (name.EndsWith('?'))
        {
            name = name[..^1].Trim();
        }

        string typeName = left[(colonIndex + 3)..].Trim();
        if (string.IsNullOrWhiteSpace(name)
            || !ReflectionScriptTypeCatalog.TryResolveTypeName(typeName, out type))
        {
            errorMessage = "Parameter could not be resolved: " + text;
            return false;
        }

        hasDefault = equalsIndex >= 0;
        if (hasDefault && !TryParseSignatureDefaultValue(defaultText, type, out defaultValue, out errorMessage))
        {
            return false;
        }

        return true;
    }

    private static bool TryParseSignatureDefaultValue(
        string text,
        Type type,
        out object value,
        out string errorMessage)
    {
        value = null;
        errorMessage = "";
        Type targetType = Nullable.GetUnderlyingType(type) ?? type ?? typeof(object);
        string trimmed = text?.Trim() ?? "";
        if (string.Equals(trimmed, "null", StringComparison.OrdinalIgnoreCase))
        {
            if (type?.IsValueType == true && Nullable.GetUnderlyingType(type) is null)
            {
                errorMessage = "Default value null is not valid for " + type.Name + ".";
                return false;
            }

            return true;
        }

        try
        {
            if (targetType == typeof(string) || targetType == typeof(object))
            {
                value = UnquoteSignatureString(trimmed);
                return true;
            }

            if (targetType == typeof(char))
            {
                string unquoted = UnquoteSignatureString(trimmed);
                if (unquoted.Length != 1)
                {
                    errorMessage = "Default char value must contain exactly one character.";
                    return false;
                }

                value = unquoted[0];
                return true;
            }

            if (targetType == typeof(bool))
            {
                value = bool.Parse(trimmed);
                return true;
            }

            if (targetType == typeof(Type))
            {
                if (!ReflectionScriptTypeCatalog.TryResolveTypeName(trimmed, out Type resolvedType))
                {
                    errorMessage = "Default type name not found: " + trimmed;
                    return false;
                }

                value = resolvedType;
                return true;
            }

            if (targetType.IsEnum)
            {
                value = Enum.Parse(targetType, trimmed, ignoreCase: true);
                return true;
            }

            value = Convert.ChangeType(trimmed, targetType, System.Globalization.CultureInfo.InvariantCulture);
            return true;
        }
        catch (Exception ex) when (ex is FormatException or InvalidCastException or ArgumentException)
        {
            errorMessage = "Cannot convert default value to " + targetType.Name + ": " + ex.Message;
            return false;
        }
    }

    private static string UnquoteSignatureString(string text)
    {
        text = text?.Trim() ?? "";
        if (text.Length >= 2 && text[0] == '"' && text[^1] == '"')
        {
            return text[1..^1].Replace("\"\"", "\"");
        }

        return text;
    }

    private static string[] SplitSignatureParameterList(string text)
    {
        List<string> parts = [];
        StringBuilder current = new();
        bool inString = false;
        int angleLevel = 0;
        int bracketLevel = 0;
        int parenthesisLevel = 0;
        foreach (char c in text ?? "")
        {
            if (c == '"')
            {
                inString = !inString;
                current.Append(c);
                continue;
            }

            if (!inString)
            {
                if (c == '<') angleLevel++;
                else if (c == '>') angleLevel--;
                else if (c == '[') bracketLevel++;
                else if (c == ']') bracketLevel--;
                else if (c == '(') parenthesisLevel++;
                else if (c == ')') parenthesisLevel--;
                else if (c == ',' && angleLevel == 0 && bracketLevel == 0 && parenthesisLevel == 0)
                {
                    parts.Add(current.ToString().Trim());
                    current.Clear();
                    continue;
                }
            }

            current.Append(c);
        }

        string tail = current.ToString().Trim();
        if (tail.Length > 0)
        {
            parts.Add(tail);
        }

        return parts.ToArray();
    }

    private static int FindTopLevelSignatureChar(string text, char value)
    {
        bool inString = false;
        int angleLevel = 0;
        int bracketLevel = 0;
        int parenthesisLevel = 0;
        for (int i = 0; i < (text?.Length ?? 0); i++)
        {
            char c = text[i];
            if (c == '"')
            {
                if (inString && i + 1 < text.Length && text[i + 1] == '"')
                {
                    i++;
                    continue;
                }

                inString = !inString;
                continue;
            }

            if (inString)
            {
                continue;
            }

            if (c == '<') angleLevel++;
            else if (c == '>') angleLevel--;
            else if (c == '[') bracketLevel++;
            else if (c == ']') bracketLevel--;
            else if (c == '(') parenthesisLevel++;
            else if (c == ')') parenthesisLevel--;
            else if (c == value && angleLevel == 0 && bracketLevel == 0 && parenthesisLevel == 0)
            {
                return i;
            }
        }

        return -1;
    }

    private static string FormatEditableMemberSignature(ReflectionScriptEditableMember member)
    {
        if (member is null)
        {
            return "";
        }

        string returnType = FormatTraceTypeName(member.ReturnType ?? typeof(object));
        if (member.Kind == ReflectionScriptEditableMemberKind.Method)
        {
            string parameters = string.Join(", ", (member.Parameters ?? []).Select((parameter, index) =>
            {
                string text = parameter.Item1 + " : " + FormatTraceTypeName(parameter.Item2);
                if (ReflectionScriptDynMemberFormatter.TryGetDefaultValue(
                    member.Parameters?.Length ?? 0,
                    member.ArgDefaultValues,
                    index,
                    out object defaultValue))
                {
                    text = parameter.Item1 + "? : " + FormatTraceTypeName(parameter.Item2) + " = "
                        + ReflectionScriptDynMemberFormatter.FormatDefaultValue(defaultValue);
                }

                return text;
            }));
            return member.Name + "(" + parameters + ") : " + returnType;
        }

        return member.Name + " : " + returnType;
    }

    private static string TrimForPreview(string text, int maxLength)
    {
        text ??= "";
        return text.Length <= maxLength
            ? text
            : text[..maxLength] + Environment.NewLine + "...";
    }

    private string GetCurrentMemberLocalName()
    {
        if (!string.IsNullOrWhiteSpace(this.currentExtensionMemberKey))
        {
            return DynHost.GetExtensionMemberLocalName(this.currentExtensionMemberKey);
        }

        if (this.comboScriptMembers?.SelectedItem is ScriptMemberListItem item)
        {
            return DynHost.GetExtensionMemberLocalName(item.Key);
        }

        return "";
    }

    private static bool EmLibraryEntryMatches(
        ReflectionScriptEmLibraryEntry entry,
        string libraryRoot,
        string query)
    {
        if (entry is null)
        {
            return false;
        }

        if ((entry.ScriptHash ?? "").Contains(query, StringComparison.OrdinalIgnoreCase)
            || (entry.ScriptPath ?? "").Contains(query, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if ((entry.References ?? []).Any(reference =>
            (reference.ExtensionMemberKey ?? "").Contains(query, StringComparison.OrdinalIgnoreCase)
            || (reference.LocalName ?? "").Contains(query, StringComparison.OrdinalIgnoreCase)
            || (reference.PackageDirectory ?? "").Contains(query, StringComparison.OrdinalIgnoreCase)
            || (reference.PrototypeHash ?? "").Contains(query, StringComparison.OrdinalIgnoreCase)))
        {
            return true;
        }

        string source = TryReadShortText(ResolveEmLibraryPath(libraryRoot, entry.ScriptPath), maxLength: 200000);
        return source.Contains(query, StringComparison.OrdinalIgnoreCase);
    }

    private static string ResolveEmLibraryPath(string libraryRoot, string relativePath)
    {
        if (string.IsNullOrWhiteSpace(relativePath))
        {
            return "";
        }

        return Path.IsPathRooted(relativePath)
            ? relativePath
            : Path.Combine(libraryRoot, relativePath.Replace('/', Path.DirectorySeparatorChar));
    }

    private static string TryReadShortText(string path, int maxLength)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            {
                return "";
            }

            string text = File.ReadAllText(path);
            return text.Length <= maxLength ? text : text[..maxLength] + Environment.NewLine + "...";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return "";
        }
    }

    private static string FormatPrototypeHotSwapPreflightResult(ReflectionScriptPrototypeHotSwapResult result)
    {
        result ??= new ReflectionScriptPrototypeHotSwapResult
        {
            Status = "Error",
            Message = "No promotion preflight result was returned."
        };

        StringBuilder text = new();
        text.AppendLine(result.Success ? "Promotion preflight passed." : "Promotion preflight failed.");
        text.AppendLine("Status: " + result.Status);
        if (!string.IsNullOrWhiteSpace(result.Message))
        {
            text.AppendLine("Message: " + result.Message);
        }

        text.AppendLine("Source type: " + result.SourceTypeName);
        text.AppendLine("Replacement type: " + result.ReplacementTypeName);
        text.AppendLine("Uses parent container: " + result.UsedParentContainer);
        if (!string.IsNullOrWhiteSpace(result.ConstructorSignature))
        {
            text.AppendLine("Constructor: " + result.ConstructorSignature);
            foreach (ReflectionScriptPrototypeConstructorArgument argument in result.ConstructorArguments ?? [])
            {
                text.AppendLine("- ctor "
                    + argument.ParameterName
                    + " : "
                    + argument.ParameterTypeName
                    + " <= "
                    + (argument.UsedDefaultValue ? "default value" : argument.SourceMemberName));
            }
        }

        if (result.StateCloneReport is not null)
        {
            text.AppendLine("State copied: " + result.StateCloneReport.CopiedCount);
            text.AppendLine("State skipped: " + result.StateCloneReport.SkippedCount);
            text.AppendLine("State errors: " + result.StateCloneReport.ErrorCount);
            foreach (ReflectionScriptPrototypeStateCloneEntry entry in result.StateCloneReport.Entries)
            {
                text.AppendLine("- "
                    + entry.Status
                    + " | "
                    + entry.MemberKind
                    + " | "
                    + entry.DeclaringTypeName
                    + "."
                    + entry.MemberName
                    + (string.IsNullOrWhiteSpace(entry.SourceMemberName) ? "" : " <= " + entry.SourceMemberName)
                    + " | "
                    + entry.Message);
            }
        }

        foreach (ReflectionScriptPrototypeHotSwapIssue issue in result.Issues ?? [])
        {
            text.AppendLine("Issue: " + issue.Code + " | " + issue.Message);
        }

        return text.ToString().TrimEnd();
    }

    private static string FormatPrototypeHotSwapResult(ReflectionScriptPrototypeHotSwapResult result)
    {
        result ??= new ReflectionScriptPrototypeHotSwapResult
        {
            Status = "Error",
            Message = "No hot-swap result was returned."
        };

        StringBuilder text = new();
        text.AppendLine(result.Success ? "Current host promoted." : "Current host promotion failed.");
        text.AppendLine("Status: " + result.Status);
        if (!string.IsNullOrWhiteSpace(result.Message))
        {
            text.AppendLine("Message: " + result.Message);
        }

        text.AppendLine("Source type: " + result.SourceTypeName);
        text.AppendLine("Replacement type: " + result.ReplacementTypeName);
        text.AppendLine("Used parent container: " + result.UsedParentContainer);
        if (result.StateCloneReport is not null)
        {
            text.AppendLine("State copied: " + result.StateCloneReport.CopiedCount);
            text.AppendLine("State skipped: " + result.StateCloneReport.SkippedCount);
            text.AppendLine("State errors: " + result.StateCloneReport.ErrorCount);
        }

        foreach (ReflectionScriptPrototypeHotSwapIssue issue in result.Issues ?? [])
        {
            text.AppendLine("Issue: " + issue.Code + " | " + issue.Message);
        }

        return text.ToString().TrimEnd();
    }

    private static string FormatPrototypePromotionAuditResult(
        ReflectionScriptPrototypeHotSwapResult preflight,
        ReflectionScriptPrototypePromotionReconcileResult reconcilePreview)
    {
        StringBuilder text = new();
        text.AppendLine("Promotion audit preview:");
        text.AppendLine(FormatPrototypeHotSwapPreflightResult(preflight));
        text.AppendLine();
        text.AppendLine("Dynamic EM reconciliation preview:");
        text.AppendLine(FormatPrototypePromotionReconcileResult(reconcilePreview));
        return text.ToString().TrimEnd();
    }

    private static string FormatPrototypePromotionReconcileResult(ReflectionScriptPrototypePromotionReconcileResult result)
    {
        result ??= new ReflectionScriptPrototypePromotionReconcileResult();
        StringBuilder text = new();
        text.AppendLine("Promotion EM reconciliation:");
        text.AppendLine("Replacement type: " + result.ReplacementTypeName);
        if (!string.IsNullOrWhiteSpace(result.PackageDirectoryOrRoot))
        {
            text.AppendLine("Package/source root: " + result.PackageDirectoryOrRoot);
        }

        text.AppendLine("Removed dynamic EMs: " + result.RemovedCount);
        text.AppendLine("Kept dynamic EMs: " + result.KeptCount);
        foreach (ReflectionScriptPrototypePromotionReconcileEntry entry in result.Entries)
        {
            text.AppendLine("- "
                + entry.Action
                + " | "
                + entry.ExtensionMemberKey
                + " | "
                + (entry.IsMainFork ? "main" : "fork " + entry.IdentityFork)
                + " | "
                + entry.ScriptHash[..Math.Min(12, entry.ScriptHash.Length)]
                + " | "
                + entry.Reason);
        }

        return text.ToString().TrimEnd();
    }

    private static string FormatPrototypeSnapshotRestoreResult(
        ReflectionScriptPrototypeSnapshotRestoreResult result,
        string title)
    {
        result ??= new ReflectionScriptPrototypeSnapshotRestoreResult
        {
            Status = "Error",
            Message = "No snapshot restore result was returned."
        };

        StringBuilder text = new();
        text.AppendLine(title + ": " + (result.Success ? "OK" : "failed"));
        text.AppendLine("Status: " + result.Status);
        if (!string.IsNullOrWhiteSpace(result.Message))
        {
            text.AppendLine("Message: " + result.Message);
        }

        text.AppendLine("Snapshot type: " + result.SnapshotTypeName);
        text.AppendLine("Target type: " + result.TargetTypeName);
        if (result.StateCloneReport is not null)
        {
            text.AppendLine("State copied: " + result.StateCloneReport.CopiedCount);
            text.AppendLine("State skipped: " + result.StateCloneReport.SkippedCount);
            text.AppendLine("State errors: " + result.StateCloneReport.ErrorCount);
            foreach (ReflectionScriptPrototypeStateCloneEntry entry in result.StateCloneReport.Entries)
            {
                text.AppendLine("- "
                    + entry.Status
                    + " | "
                    + entry.MemberKind
                    + " | "
                    + entry.DeclaringTypeName
                    + "."
                    + entry.MemberName
                    + (string.IsNullOrWhiteSpace(entry.SourceMemberName) ? "" : " <= " + entry.SourceMemberName)
                    + " | "
                    + entry.Message);
            }
        }

        return text.ToString().TrimEnd();
    }

    private static string FormatPrototypeCandidateDetail(
        ReflectionScriptPrototypeCandidate candidate,
        ReflectionScriptPrototypePackageService packageService,
        ReflectionScriptPrototypePromotionLifecycleService lifecycleService)
    {
        if (candidate is null)
        {
            return "Prototype candidate: none";
        }

        StringBuilder text = new();
        text.AppendLine("Prototype candidate details");
        text.AppendLine("Display: " + candidate.DisplayName);
        text.AppendLine("Relation: " + candidate.PrototypeRelation);
        text.AppendLine("Compatibility: " + candidate.CompatibilityText);
        text.AppendLine("Can promote: " + candidate.CanPromote);
        text.AppendLine("Package: " + candidate.PackageDirectory);
        text.AppendLine("Generated type: " + candidate.GeneratedTypeFullName);
        text.AppendLine("Assembly: " + candidate.OutputAssemblyPath);
        text.AppendLine("Assembly exists: " + candidate.AssemblyFileExists);
        text.AppendLine("Prototype hash: " + candidate.PrototypeHash);
        text.AppendLine("Prototype recsite: " + candidate.PrototypeRecSite);
        text.AppendLine("Lineage: " + candidate.PrototypeLineageText);
        text.AppendLine("Root data type: " + candidate.RootDataType);
        text.AppendLine("Base type: " + candidate.BaseType);
        text.AppendLine("Generation mode: " + candidate.GenerationMode);
        text.AppendLine("Compiled UTC: " + candidate.CompiledAtUtc.ToString("u"));
        text.AppendLine("Members: " + candidate.MemberCount);
        text.AppendLine("Runtime fallback members: " + candidate.RuntimeFallbackCount);
        text.AppendLine("Snapshot: " + candidate.PrototypeSnapshotPath);
        text.AppendLine("Snapshot hash: " + candidate.PrototypeSnapshotHash);

        try
        {
            ReflectionScriptPrototypePackageSnapshot snapshot = packageService.LoadPackage(candidate.PackageDirectory);
            int translated = snapshot.Scripts.Count(script => script.WasTranslated && !script.UsesRuntimeFallback);
            int inventory = snapshot.Scripts.Count(script => !string.Equals(script.Role, "Generated", StringComparison.Ordinal));
            text.AppendLine("Translated generated scripts: " + translated);
            text.AppendLine("Inventory-only scripts: " + inventory);
            text.AppendLine("Snapshot exists: " + snapshot.PrototypeSnapshotExists);
            text.AppendLine("Snapshot hash matches: " + snapshot.PrototypeSnapshotHashMatches);
            foreach (ReflectionScriptPrototypePackageLoadIssue issue in snapshot.Issues ?? [])
            {
                text.AppendLine("Package issue: " + issue.Severity + " | " + issue.Code + " | " + issue.Message);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or InvalidOperationException)
        {
            text.AppendLine("Package detail error: " + ex.Message);
        }

        ReflectionScriptPrototypePromotionReport[] reports =
            lifecycleService.LoadPackagePromotionReports(candidate.PackageDirectory);
        text.AppendLine("Promotion reports: " + reports.Length);
        foreach (ReflectionScriptPrototypePromotionReport report in reports.TakeLast(5))
        {
            text.AppendLine("- " + report.PromotedUtc.ToString("u")
                + " | " + report.SourceTypeName
                + " -> " + report.ReplacementTypeName
                + " | copied " + report.CopiedCount
                + " | removed EMs " + report.RemovedExtensionMemberCount);
        }

        if ((candidate.PrototypeRecSiteHistory ?? []).Length > 0)
        {
            text.AppendLine();
            text.AppendLine(candidate.PrototypeRecSiteHistoryText);
        }

        return text.ToString().TrimEnd();
    }

    private static string FormatExternalPrototypeTypeDetail(ExternalPrototypeTypeListItem item, string assemblyPath)
    {
        if (item is null)
        {
            return "External prototype type: none";
        }

        StringBuilder text = new();
        text.AppendLine("External prototype type");
        text.AppendLine("Assembly: " + assemblyPath);
        text.AppendLine("Type: " + item.FullName);
        text.AppendLine("Base type: " + item.BaseTypeName);
        text.AppendLine("Has ProtoTypeDyn: " + item.HasPrototypeAttribute);
        text.AppendLine("Prototype host id: " + item.PrototypeHostId);
        text.AppendLine("Prototype data type: " + item.PrototypeDataTypeName);
        text.AppendLine("Can promote: " + item.CanPromote);
        text.AppendLine("Compatibility: " + item.CompatibilityText);
        return text.ToString().TrimEnd();
    }

    private static string FormatPrototypePromotionReport(ReflectionScriptPrototypePromotionReport report)
    {
        if (report is null)
        {
            return "Promotion report was not recorded.";
        }

        StringBuilder text = new();
        text.AppendLine("Promotion report recorded.");
        text.AppendLine("Promotion id: " + report.PromotionId);
        text.AppendLine("Promoted UTC: " + report.PromotedUtc.ToString("u"));
        text.AppendLine("Package: " + report.PackageDirectory);
        text.AppendLine("Report file: " + report.ReportPath);
        text.AppendLine("Prototype hash: " + report.PrototypeHash);
        text.AppendLine("Prototype recsite: " + report.PrototypeRecSite);
        text.AppendLine("Generated type: " + report.GeneratedTypeFullName);
        text.AppendLine("Types: " + report.SourceTypeName + " -> " + report.ReplacementTypeName);
        text.AppendLine("State copied/skipped/errors: " + report.CopiedCount + "/" + report.SkippedCount + "/" + report.ErrorCount);
        text.AppendLine("Dynamic EMs removed/kept: " + report.RemovedExtensionMemberCount + "/" + report.KeptExtensionMemberCount);
        return text.ToString().TrimEnd();
    }

    private static string FormatPrototypePromotionRollbackResult(ReflectionScriptPrototypePromotionRollbackResult result)
    {
        result ??= new ReflectionScriptPrototypePromotionRollbackResult
        {
            Status = "Error",
            Message = "No rollback result was returned."
        };

        StringBuilder text = new();
        text.AppendLine(result.Success ? "Prototype promotion rolled back." : "Prototype promotion rollback failed.");
        text.AppendLine("Status: " + result.Status);
        if (!string.IsNullOrWhiteSpace(result.Message))
        {
            text.AppendLine("Message: " + result.Message);
        }

        text.AppendLine("Types: " + result.SourceTypeName + " -> " + result.RestoredTypeName);
        text.AppendLine("Restored EM count: " + result.RestoredExtensionMemberCount);
        if (result.PromotionReport is not null)
        {
            text.AppendLine("Package: " + result.PromotionReport.PackageDirectory);
            text.AppendLine("Promotion id: " + result.PromotionReport.PromotionId);
        }

        if (result.SnapshotLoadResult is not null && !result.SnapshotLoadResult.Success)
        {
            text.AppendLine("Snapshot load status: " + result.SnapshotLoadResult.Status);
            text.AppendLine("Snapshot load message: " + result.SnapshotLoadResult.Message);
        }

        return text.ToString().TrimEnd();
    }

    private static string FormatHostEvolutionHistory(
        DynHost host,
        ReflectionScriptPrototypePromotionLifecycleService lifecycleService)
    {
        StringBuilder text = new();
        text.AppendLine("Host evolution history");
        text.AppendLine("Host id: " + host?.HostId);
        text.AppendLine(ReflectionScriptRecSiteDisplay.FormatHostSummary(host));
        text.AppendLine();
        text.AppendLine(ReflectionScriptRecSiteDisplay.FormatHistorySummary(host?.RecSiteHistory?.ToArray() ?? [], maxEntries: 16));

        ReflectionScriptPrototypePromotionReport[] reports = lifecycleService.GetHostPromotionReports(host);
        text.AppendLine();
        text.AppendLine("Promotion reports: " + reports.Length);
        foreach (ReflectionScriptPrototypePromotionReport report in reports.OrderByDescending(item => item.PromotedUtc).Take(16))
        {
            text.AppendLine("- " + report.PromotedUtc.ToString("u")
                + " | " + report.SourceTypeName
                + " -> " + report.ReplacementTypeName
                + " | hash " + ReflectionScriptRecSiteDisplay.ShortHex(report.PrototypeHash, 12)
                + " | rec " + ReflectionScriptRecSiteDisplay.ShortHex(report.PrototypeRecSite)
                + " | package " + report.PackageDirectory);
        }

        return text.ToString().TrimEnd();
    }

    private static string SanitizeCSharpIdentifier(string value, string fallback)
    {
        string text = string.IsNullOrWhiteSpace(value) ? fallback : value.Trim();
        StringBuilder builder = new();
        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            builder.Append(char.IsLetterOrDigit(c) || c == '_' ? c : '_');
        }

        if (builder.Length == 0 || (!char.IsLetter(builder[0]) && builder[0] != '_'))
        {
            builder.Insert(0, '_');
        }

        return builder.ToString();
    }

    private static string FormatTraceTypeName(Type type)
    {
        return type?.FullName ?? type?.Name ?? "object";
    }

    private void ShowEditorMessage(string message)
    {
        SetOutputText(message);
    }

    private void SetOutputText(string message, bool isError = false)
    {
        this.txtOutput.Text = message ?? "";
        this.txtOutput.Foreground = isError ? ErrorTextBrush : SystemColors.ControlTextBrush;
    }

    private void SetTestAssignments(string assignments = null)
    {
        this.txtTestAssignments.Text = string.IsNullOrWhiteSpace(assignments)
            ? TestValuesHelpComment
            : TestValuesHelpComment + Environment.NewLine + assignments;
    }

    private static string RemoveTestValuesHelpComment(string assignments)
    {
        string text = assignments ?? "";
        if (!text.StartsWith(TestValuesHelpComment, StringComparison.Ordinal))
        {
            return text;
        }

        int index = TestValuesHelpComment.Length;
        if (index < text.Length && text[index] == '\r')
        {
            index++;
        }
        if (index < text.Length && text[index] == '\n')
        {
            index++;
        }
        return text[index..];
    }

    private void CaptureCurrentTestAssignments()
    {
        string assignments = this.txtTestAssignments?.Text ?? "";
        if (this.currentTemporaryDraft is not null)
        {
            this.currentTemporaryDraft.TestAssignments = assignments;
        }
        else if (!string.IsNullOrWhiteSpace(this.currentExtensionMemberKey))
        {
            this.memberTestAssignments[this.currentExtensionMemberKey] = assignments;
        }
    }

    private static Brush CreateFrozenBrush(Color color)
    {
        SolidColorBrush brush = new(color);
        brush.Freeze();
        return brush;
    }

    private void RefreshPolicyView()
    {
        this.txtPolicy.Text = "Legend: R=read, W=write, X=execute, S=peer share. Denied members stay visible and sort last in hints."
            + Environment.NewLine
            + Environment.NewLine
            + this.accessPolicySummary.Build(this.Host, this.Context);
    }

    private ReflectionScriptExtensionMemberReceptor CreateEmReceptor()
    {
        return new ReflectionScriptExtensionMemberReceptor(this.Host, this.Context.AccessPolicy);
    }

    private void RefreshReceptorView(Guid? selectedOfferId = null)
    {
        if (this.lboxReceptorOffers is null || this.txtReceptorReport is null)
        {
            return;
        }

        Guid? previousSelection = selectedOfferId
            ?? (this.lboxReceptorOffers.SelectedItem as ReceptorOfferListItem)?.OfferId;
        ReflectionScriptExtensionMemberOffer[] offers = CreateEmReceptor().Offers
            .OrderByDescending(offer => offer.ReceivedAt)
            .ToArray();

        this.lboxReceptorOffers.Items.Clear();
        foreach (ReflectionScriptExtensionMemberOffer offer in offers)
        {
            ReceptorOfferListItem item = new(offer);
            this.lboxReceptorOffers.Items.Add(item);
            if (previousSelection.HasValue && item.OfferId == previousSelection.Value)
            {
                this.lboxReceptorOffers.SelectedItem = item;
            }
        }

        if (offers.Length == 0)
        {
            this.txtReceptorReport.Text = "No EM receptor offers.";
            return;
        }

        if (this.lboxReceptorOffers.SelectedItem is null)
        {
            this.lboxReceptorOffers.SelectedIndex = 0;
        }

        RefreshSelectedReceptorOfferReport();
    }

    private void RefreshSelectedReceptorOfferReport()
    {
        if (this.txtReceptorReport is null)
        {
            return;
        }

        if (this.lboxReceptorOffers?.SelectedItem is not ReceptorOfferListItem item)
        {
            this.txtReceptorReport.Text = "Select an EM receptor offer.";
            return;
        }

        try
        {
            ReflectionScriptExtensionMemberReceptor receptor = CreateEmReceptor();
            ReflectionScriptExtensionMemberOffer offer = receptor.Get(item.OfferId);
            string header = ReflectionScriptReceptorPresenter.FormatOfferHeader(offer);
            string report = receptor.GetReport(item.OfferId);
            this.txtReceptorReport.Text = header
                + Environment.NewLine
                + Environment.NewLine
                + (string.IsNullOrWhiteSpace(report) ? "(no preview report)" : report);
        }
        catch (Exception ex)
        {
            this.txtReceptorReport.Text = "Error refreshing receptor offer: " + ex.Message;
        }
    }

    private bool TryGetSelectedReceptorOffer(out ReceptorOfferListItem item)
    {
        item = this.lboxReceptorOffers?.SelectedItem as ReceptorOfferListItem;
        if (item is not null)
        {
            return true;
        }

        ShowEditorMessage("Select an EM receptor offer first.");
        return false;
    }

    private void ClearPolicyDerivedCaches()
    {
        this.clrTypeAccessCache.Clear();
    }

    private void ApplySelectedPolicyRule(ReflectionScriptAccessCapability capabilities)
    {
        try
        {
            ReflectionScriptPolicyLineTarget target = GetSelectedPolicyLineTarget();
            string message = this.accessPolicyEditorService.AllowDynRule(
                this.Host,
                this.Context,
                target.Scope,
                target.MemberName,
                capabilities);
            RefreshAfterPolicyEdit(message);
        }
        catch (Exception ex)
        {
            ShowEditorMessage("Error: " + ex.Message);
        }
    }

    private void RefreshAfterPolicyEdit(string message)
    {
        ClearPolicyDerivedCaches();
        RefreshHints();
        RefreshHostSummary();
        RefreshPolicyView();
        ShowEditorMessage(message);
    }

    private void LoadPolicyJson(string json)
    {
        ReflectionScriptAccessPolicy policy = ReflectionScriptAccessPolicyJson.ImportAndAttach(this.Host, json);
        this.Context.AccessPolicy = policy;
        ClearPolicyDerivedCaches();
        RefreshHints();
        RefreshHostSummary();
        RefreshPolicyView();
    }

    private static SaveFileDialog CreatePolicySaveDialog()
    {
        return new SaveFileDialog
        {
            Title = "Save ReflectionScript Policy",
            Filter = "ReflectionScript policy JSON (*.json)|*.json|All files (*.*)|*.*",
            DefaultExt = ".json",
            AddExtension = true,
            FileName = "ReflectionScriptPolicy.json"
        };
    }

    private static OpenFileDialog CreatePolicyOpenDialog()
    {
        return new OpenFileDialog
        {
            Title = "Load ReflectionScript Policy",
            Filter = "ReflectionScript policy JSON (*.json)|*.json|All files (*.*)|*.*",
            DefaultExt = ".json",
            CheckFileExists = true
        };
    }

    private ReflectionScriptAccessPolicyPreset GetSelectedPolicyPreset()
    {
        if (this.comboPolicyPreset.SelectedItem is ComboBoxItem item
            && item.Tag is string value
            && Enum.TryParse(value, out ReflectionScriptAccessPolicyPreset preset))
        {
            return preset;
        }

        throw new InvalidOperationException("Select a policy preset.");
    }

    private ReflectionScriptPolicyLineTarget GetSelectedPolicyLineTarget()
    {
        int lineIndex = this.txtPolicy.GetLineIndexFromCharacterIndex(this.txtPolicy.CaretIndex);
        return ReflectionScriptPolicyEditorSelectionService.GetSelectedPolicyLineTarget(GetPolicyLines(), lineIndex);
    }

    private string GetTypedAppLaunchRule()
    {
        string rule = this.txtAppLaunchRule.Text?.Trim() ?? "";
        if (string.IsNullOrWhiteSpace(rule))
        {
            throw new InvalidOperationException("Enter an executable name or full path for the app launch rule.");
        }

        return rule;
    }

    private string GetTypedOrSelectedAppLaunchRule()
    {
        string typed = this.txtAppLaunchRule.Text?.Trim() ?? "";
        return string.IsNullOrWhiteSpace(typed) ? GetSelectedAppLaunchRule() : typed;
    }

    private string GetSelectedAppLaunchRule()
    {
        int lineIndex = this.txtPolicy.GetLineIndexFromCharacterIndex(this.txtPolicy.CaretIndex);
        return ReflectionScriptPolicyEditorSelectionService.GetSelectedAppLaunchRule(GetPolicyLines(), lineIndex);
    }

    private string[] GetPolicyLines()
    {
        return (this.txtPolicy.Text ?? "")
            .Replace("\r\n", "\n", StringComparison.Ordinal)
            .Replace('\r', '\n')
            .Split('\n');
    }

    private ReflectionScriptAppLaunchArgumentMode GetSelectedAppLaunchArgumentMode()
    {
        if (this.comboAppLaunchArgumentMode.SelectedItem is ComboBoxItem item
            && item.Tag is string value
            && Enum.TryParse(value, out ReflectionScriptAppLaunchArgumentMode mode))
        {
            return mode;
        }

        return ReflectionScriptAppLaunchArgumentMode.AnyArguments;
    }

    private void SetAppLaunchArgumentMode(ReflectionScriptAppLaunchArgumentMode mode)
    {
        foreach (object item in this.comboAppLaunchArgumentMode.Items)
        {
            if (item is ComboBoxItem comboItem
                && comboItem.Tag is string value
                && Enum.TryParse(value, out ReflectionScriptAppLaunchArgumentMode candidate)
                && candidate == mode)
            {
                this.comboAppLaunchArgumentMode.SelectedItem = comboItem;
                return;
            }
        }
    }

    private bool HasSelectedScript()
    {
        return !string.IsNullOrWhiteSpace(this.txtScript.SelectedText);
    }

    private string GetCurrentLineText(out int lineStartIndex)
    {
        int caret = this.txtScript.CaretIndex;
        int lineIndex = this.txtScript.GetLineIndexFromCharacterIndex(caret);
        if (lineIndex < 0 || lineIndex >= this.txtScript.LineCount)
        {
            lineStartIndex = caret;
            return "";
        }

        lineStartIndex = this.txtScript.GetCharacterIndexFromLineIndex(lineIndex);
        return this.txtScript.GetLineText(lineIndex);
    }

    private IEnumerable<ReflectionScriptHint> GetHints(string target)
    {
        if (target.StartsWith(ReflectionScriptCompletionService.ConstructorCompletionTargetPrefix, StringComparison.Ordinal))
        {
            string typeLiteral = target[ReflectionScriptCompletionService.ConstructorCompletionTargetPrefix.Length..];
            if (TryResolveTypeLiteral(typeLiteral, out Type constructorType))
            {
                foreach (ReflectionScriptHint hint in GetConstructorHints(constructorType))
                {
                    yield return hint;
                }
            }

            yield break;
        }

        if (target == "{")
        {
            foreach (ReflectionScriptHint hint in GetTypeHints())
            {
                yield return hint;
            }

            yield break;
        }

        if (TryResolveTypeLiteral(target, out Type staticType))
        {
            foreach (ReflectionScriptHint hint in GetStaticClrHints(staticType))
            {
                yield return hint;
            }

            yield break;
        }

        if (string.IsNullOrWhiteSpace(target))
        {
            foreach (ReflectionScriptHint hint in GetActiveEnumArgumentHints())
            {
                yield return hint;
            }

            foreach (ReflectionScriptHint hint in ReflectionScriptLanguageHintProvider.GetLanguageHints())
            {
                yield return hint;
            }

            foreach (ReflectionScriptHint hint in GetGlobalFunctionHints())
            {
                yield return hint;
            }

            foreach (ReflectionScriptHint hint in GetLocalFunctionHints())
            {
                yield return hint;
            }

            IEnumerable<string> variableNames = this.Context.Variables.Keys
                .Concat(this.scriptInferredVariableTypes.Keys)
                .Concat(this.editorVariableTypes.Keys)
                .Concat(GetCurrentLocalFunctionParameterNames())
                .Distinct(StringComparer.Ordinal)
                .OrderBy(name => name, StringComparer.OrdinalIgnoreCase);
            foreach (string variableName in variableNames)
            {
                string description = this.scriptInferredVariableTypes.TryGetValue(variableName, out Type inferredType)
                    ? FormatHintTypeName(inferredType)
                    : this.editorVariableTypes.TryGetValue(variableName, out Type variableType)
                        ? FormatHintTypeName(variableType)
                    : TryGetCurrentLocalFunctionParameterType(variableName, out Type variableParameterType)
                        ? "local parameter : " + FormatHintTypeName(variableParameterType)
                    : "variable";
                yield return new ReflectionScriptHint(variableName, description);
            }

            yield return new ReflectionScriptHint("this", "current data");
            yield return new ReflectionScriptHint("host", "current DynHost");
            yield return new ReflectionScriptHint("root", "root DynHost");
            yield return new ReflectionScriptHint("results", "shared RunResult clipboard");
            yield return new ReflectionScriptHint("policy", "access policy helper through host.policy");
            yield break;
        }

        if (target == "this")
        {
            foreach (ReflectionScriptHint hint in GetDynHostDataHints(this.Host))
            {
                yield return hint;
            }

            yield break;
        }

        if (target == "host")
        {
            foreach (ReflectionScriptHint hint in GetDynHostHelperHints(this.Host))
            {
                yield return hint;
            }

            foreach (ReflectionScriptHint hint in GetDynHostAwareHints(this.Host))
            {
                yield return hint;
            }

            yield break;
        }

        if (target == "root")
        {
            foreach (ReflectionScriptHint hint in GetDynHostHelperHints(this.Host.RootHost))
            {
                yield return hint;
            }

            foreach (ReflectionScriptHint hint in GetDynHostAwareHints(this.Host.RootHost))
            {
                yield return hint;
            }

            yield break;
        }

        if (this.Context.Variables.TryGetValue(target, out object value) && value is not null)
        {
            if (value is DynHost variableHost)
            {
                foreach (ReflectionScriptHint hint in GetDynHostHelperHints(variableHost))
                {
                    yield return hint;
                }

                foreach (ReflectionScriptHint hint in GetDynHostAwareHints(variableHost))
                {
                    yield return hint;
                }

                yield break;
            }

            foreach (ReflectionScriptHint hint in GetTypeAwareHints(value.GetType()))
            {
                yield return hint;
            }

            yield break;
        }

        if (this.scriptInferredVariableTypes.TryGetValue(target, out Type inferredDeclaredType))
        {
            foreach (ReflectionScriptHint hint in GetTypeAwareHints(inferredDeclaredType))
            {
                yield return hint;
            }
        }

        if (this.editorVariableTypes.TryGetValue(target, out Type declaredType))
        {
            foreach (ReflectionScriptHint hint in GetTypeAwareHints(declaredType))
            {
                yield return hint;
            }
        }

        if (TryGetCurrentLocalFunctionParameterType(target, out Type localParameterType))
        {
            foreach (ReflectionScriptHint hint in GetTypeAwareHints(localParameterType))
            {
                yield return hint;
            }
        }

        if (TryInferExpressionType(target, out Type expressionType))
        {
            foreach (ReflectionScriptHint hint in GetTypeAwareHints(expressionType))
            {
                yield return hint;
            }
        }
    }

    private IEnumerable<ReflectionScriptHint> GetGlobalFunctionHints()
    {
        foreach (ReflectionScriptGlobalFunction function in this.Context.GlobalFunctions.Values
            .OrderBy(function => function.Name, StringComparer.OrdinalIgnoreCase))
        {
            string parameterText = string.Join(", ", function.Parameters.Select(parameter =>
                parameter.Name + " : " + FormatHintTypeName(parameter.Type)));
            string signature = function.Name + "(" + parameterText + ") : " + FormatHintTypeName(function.ReturnType);
            string description = string.IsNullOrWhiteSpace(function.Description)
                ? "global function"
                : "global function — " + function.Description;
            yield return new ReflectionScriptHint(
                function.Name + CreateArgumentSlots(function.Parameters.Count),
                description,
                signature,
                GetMethodCaretOffset(function.Name, function.Parameters.Count),
                matchText: function.Name + "()");
        }
    }

    private IEnumerable<ReflectionScriptHint> GetDynHostHelperHints(DynHost host)
    {
        host ??= this.Host;
        yield return CreateForeignHelperHint(host, "em", "extension member inspector", ReflectionScriptForeignHelperAccess.EmInspect);
        yield return CreateForeignHelperHint(host, "emReceptor", "pending extension member offers", ReflectionScriptForeignHelperAccess.ReceptorInspect);
        yield return CreateForeignHelperHint(host, "app", "app launch helper", ReflectionScriptForeignHelperAccess.AppExplain);
        yield return CreateForeignHelperHint(host, "results", "shared RunResult clipboard", ReflectionScriptForeignHelperAccess.ResultsRead);
        bool policyDenied = !ReflectionScriptInterpreter.CanResolvePolicyHelper(host, this.Context.AccessPolicy);
        yield return new ReflectionScriptHint(
            "policy",
            "access policy helper (PolicyInspect/PolicyApply)",
            isDisabled: policyDenied,
            disabledMarker: "PolicyInspect/PolicyApply");
    }

    private ReflectionScriptHint CreateForeignHelperHint(
        DynHost host,
        string name,
        string description,
        ReflectionScriptForeignHelperAccess requiredAccess)
    {
        bool denied = !this.Context.AccessPolicy.CanUseForeignHelper(host, requiredAccess);
        return new ReflectionScriptHint(
            name,
            description + " (" + requiredAccess + ")",
            isDisabled: denied,
            disabledMarker: requiredAccess.ToString());
    }

    private IEnumerable<ReflectionScriptHint> GetLocalFunctionHints()
    {
        ReflectionScriptAnalysisResult analysis = ReflectionScriptScriptAnalyzer.Default.Analyze(this.txtScript.Text);
        foreach (ReflectionScriptLocalFunction signature in analysis.LocalFunctions)
        {
            string displayText = signature.Name + "(" + string.Join(", ", signature.TypedParameters.Select(FormatLocalFunctionParameterHint)) + ")";
            string insertText = signature.Name + CreateArgumentSlots(signature.Parameters.Length);
            yield return new ReflectionScriptHint(
                insertText,
                "local function",
                displayText,
                GetMethodCaretOffset(signature.Name, signature.Parameters.Length),
                matchText: signature.Name + "()");
        }
    }

    private static string FormatLocalFunctionParameterHint(ReflectionScriptLocalFunctionParameter parameter)
    {
        return parameter.Name + " : " + FormatParameterTypeHint(parameter.Type);
    }

    private IEnumerable<string> GetCurrentLocalFunctionParameterNames()
    {
        ReflectionScriptLocalFunction function = GetCurrentLocalFunction();
        return function?.Parameters ?? [];
    }

    private bool TryGetCurrentLocalFunctionParameterType(string name, out Type type)
    {
        ReflectionScriptLocalFunction function = GetCurrentLocalFunction();
        ReflectionScriptLocalFunctionParameter parameter = function?.TypedParameters
            .FirstOrDefault(parameter => string.Equals(parameter.Name, name, StringComparison.Ordinal));
        type = parameter?.Type;
        return type is not null;
    }

    private ReflectionScriptLocalFunction GetCurrentLocalFunction()
    {
        int caret = this.txtScript.CaretIndex;
        ReflectionScriptAnalysisResult analysis = ReflectionScriptScriptAnalyzer.Default.Analyze(
            this.txtScript.Text,
            new ReflectionScriptAnalysisOptions { StripLineComments = false });
        return analysis.LocalFunctions.FirstOrDefault(function =>
            function.BodyStart >= 0
            && function.BodyEnd >= function.BodyStart
            && caret >= function.BodyStart
            && caret <= function.BodyEnd);
    }

    private IEnumerable<ReflectionScriptHint> GetTypeHints()
    {
        foreach ((string alias, Type type) in ReflectionScriptTypeCatalog.Aliases)
        {
            ReflectionScriptTypeAccessResult access = GetCachedClrTypeAccess(type);
            yield return new ReflectionScriptHint(
                "{" + alias + "}",
                "alias for " + (type.FullName ?? type.Name),
                isDisabled: !access.IsAllowed,
                disabledMarker: "class");
        }

        foreach ((string alias, Type type) in ReflectionScriptTypeCatalog.Aliases)
        {
            Type arrayType = type.MakeArrayType();
            ReflectionScriptTypeAccessResult access = GetCachedClrTypeAccess(arrayType);
            yield return new ReflectionScriptHint(
                "{" + alias + "[]}",
                "array alias for " + (type.FullName ?? type.Name),
                isDisabled: !access.IsAllowed,
                disabledMarker: "class");
        }

        ReflectionScriptTypeAccessResult listAccess = GetCachedClrTypeAccess(typeof(List<>));
        yield return new ReflectionScriptHint(
            "{List<>}",
            "alias for System.Collections.Generic.List<T>",
            "{List<T>}",
            "{List<".Length,
            isDisabled: !listAccess.IsAllowed,
            disabledMarker: "class");
        ReflectionScriptTypeAccessResult dictionaryAccess = GetCachedClrTypeAccess(typeof(Dictionary<,>));
        yield return new ReflectionScriptHint(
            "{Dictionary<, >}",
            "alias for System.Collections.Generic.Dictionary<TKey, TValue>",
            "{Dictionary<TKey, TValue>}",
            "{Dictionary<".Length,
            isDisabled: !dictionaryAccess.IsAllowed,
            disabledMarker: "class");

        foreach ((string name, Type type) in ReflectionScriptTypeCatalog.GetLoadableTypeNames())
        {
            ReflectionScriptTypeAccessResult access = GetCachedClrTypeAccess(type);
            yield return new ReflectionScriptHint(
                "{" + name + "}",
                string.Equals(name, type.Name, StringComparison.Ordinal)
                    ? "type " + (type.FullName ?? type.Name)
                    : "type " + type.Name,
                isDisabled: !access.IsAllowed,
                disabledMarker: "class");
        }
    }

    private ReflectionScriptTypeAccessResult GetCachedClrTypeAccess(Type type)
    {
        if (!this.clrTypeAccessCache.TryGetValue(type, out ReflectionScriptTypeAccessResult access))
        {
            access = this.Context.AccessPolicy.GetClrTypeAccess(this.Host, type);
            this.clrTypeAccessCache[type] = access;
        }

        return access;
    }

    private IEnumerable<ReflectionScriptHint> GetDynHostAwareHints(DynHost host)
    {
        HashSet<string> emittedExtensionProperties = new(StringComparer.Ordinal);
        foreach (DynProperty property in host.AttachedProperties.OrderBy(property => property.Name, StringComparer.OrdinalIgnoreCase))
        {
            if (!TryGetDefaultExtensionMemberHintName(host, property, out string hintName))
            {
                continue;
            }

            if (IsProjectedExtensionMember(property) && !emittedExtensionProperties.Add(hintName))
            {
                continue;
            }

            yield return CreatePolicyAwareDynHint(
                host,
                property,
                hintName,
                "attached property",
                ReflectionScriptAccessCapability.Read);
        }

        HashSet<string> emittedExtensionMethods = new(StringComparer.Ordinal);
        foreach (DynMethod method in host.AttachedMethods.OrderBy(method => method.Name, StringComparer.OrdinalIgnoreCase))
        {
            if (!TryGetDefaultExtensionMemberHintName(host, method, out string hintName))
            {
                continue;
            }

            if (IsProjectedExtensionMember(method) && !emittedExtensionMethods.Add(hintName))
            {
                continue;
            }

            yield return CreateDynMethodHint(
                method,
                "attached method",
                IsDynMemberDenied(host, method, ReflectionScriptAccessCapability.Execute),
                hintName);
        }

        foreach (ReflectionScriptHint hint in GetDynHostDataHints(host))
        {
            yield return hint;
        }
    }

    private IEnumerable<ReflectionScriptHint> GetDynHostDataHints(DynHost host)
    {
        foreach (DynProperty property in host.MyDataClass.Properties.OrderBy(property => property.Name, StringComparer.OrdinalIgnoreCase))
        {
            yield return CreatePolicyAwareDynHint(
                host,
                property,
                property.Name,
                property.ReturnType?.Name ?? "property",
                ReflectionScriptAccessCapability.Read);
        }

        foreach (DynMethod method in host.MyDataClass.Methods.OrderBy(method => method.Name, StringComparer.OrdinalIgnoreCase))
        {
            yield return CreateDynMethodHint(
                method,
                method.ReturnType?.Name ?? "method",
                IsDynMemberDenied(host, method, ReflectionScriptAccessCapability.Execute));
        }
    }

    private IEnumerable<ReflectionScriptHint> GetClrHints(Type type)
    {
        foreach (System.Reflection.PropertyInfo property in type.GetProperties().OrderBy(property => property.Name, StringComparer.OrdinalIgnoreCase))
        {
            yield return new ReflectionScriptHint(
                property.Name,
                property.PropertyType.Name,
                isDisabled: IsClrMemberDenied(property, ReflectionScriptAccessCapability.Read),
                disabledMarker: GetClrPropertyAccessMarker(property));
        }

        foreach (System.Reflection.MethodInfo method in type.GetMethods().Where(method => !method.IsSpecialName).OrderBy(method => method.Name, StringComparer.OrdinalIgnoreCase))
        {
            yield return CreateClrMethodHint(
                method,
                IsClrMemberDenied(method, ReflectionScriptAccessCapability.Execute));
        }
    }

    private IEnumerable<ReflectionScriptHint> GetTypeAwareHints(Type type)
    {
        if (type == typeof(ReflectionScriptExtensionMemberInspector))
        {
            foreach (ReflectionScriptHint hint in GetExtensionMemberInspectorHints())
            {
                yield return hint;
            }

            yield break;
        }

        if (type == typeof(ReflectionScriptExtensionMemberReceptor))
        {
            foreach (ReflectionScriptHint hint in GetExtensionMemberReceptorHints())
            {
                yield return hint;
            }

            yield break;
        }

        if (type == typeof(ReflectionScriptExtensionMemberOffer))
        {
            foreach (ReflectionScriptHint hint in GetExtensionMemberOfferHints())
            {
                yield return hint;
            }

            yield break;
        }

        if (type == typeof(ReflectionScriptExtensionMemberTrialResult))
        {
            foreach (ReflectionScriptHint hint in GetExtensionMemberTrialResultHints())
            {
                yield return hint;
            }

            yield break;
        }

        if (type == typeof(ReflectionScriptExtensionMemberTrialAcceptResult))
        {
            foreach (ReflectionScriptHint hint in GetExtensionMemberTrialAcceptResultHints())
            {
                yield return hint;
            }

            yield break;
        }

        if (type == typeof(ReflectionScriptExtensionMemberOfferCompatibilitySummary))
        {
            foreach (ReflectionScriptHint hint in GetExtensionMemberCompatibilitySummaryHints())
            {
                yield return hint;
            }

            yield break;
        }

        if (type == typeof(ReflectionScriptExtensionMemberPeerShareResult))
        {
            foreach (ReflectionScriptHint hint in GetExtensionMemberPeerShareResultHints())
            {
                yield return hint;
            }

            yield break;
        }

        if (type == typeof(ReflectionScriptExtensionMemberPeerShareResultItem))
        {
            foreach (ReflectionScriptHint hint in GetExtensionMemberPeerShareResultItemHints())
            {
                yield return hint;
            }

            yield break;
        }

        if (type == typeof(ReflectionScriptExtensionMemberPeerSharePreviewItem))
        {
            foreach (ReflectionScriptHint hint in GetExtensionMemberPeerSharePreviewItemHints())
            {
                yield return hint;
            }

            yield break;
        }

        if (type == typeof(ReflectionScriptExtensionMemberMeta))
        {
            foreach (ReflectionScriptHint hint in GetExtensionMemberMetaHints())
            {
                yield return hint;
            }

            yield break;
        }

        if (type == typeof(ReflectionScriptSafetyResult))
        {
            foreach (ReflectionScriptHint hint in GetReflectionScriptSafetyResultHints())
            {
                yield return hint;
            }

            yield break;
        }

        if (type == typeof(ReflectionScriptSafetyItem))
        {
            foreach (ReflectionScriptHint hint in GetReflectionScriptSafetyItemHints())
            {
                yield return hint;
            }

            yield break;
        }

        if (type == typeof(ReflectionScriptAppLauncher))
        {
            foreach (ReflectionScriptHint hint in GetAppLauncherHints())
            {
                yield return hint;
            }

            yield break;
        }

        if (type == typeof(ReflectionScriptPolicyHelper))
        {
            foreach (ReflectionScriptHint hint in GetPolicyHelperHints())
            {
                yield return hint;
            }

            yield break;
        }

        if (type == typeof(ReflectionScriptAppLaunchDecision))
        {
            foreach (ReflectionScriptHint hint in GetAppLaunchDecisionHints())
            {
                yield return hint;
            }

            yield break;
        }

        if (type == typeof(ReflectionScriptAppLaunchResult))
        {
            foreach (ReflectionScriptHint hint in GetAppLaunchResultHints())
            {
                yield return hint;
            }

            yield break;
        }

        if (type == typeof(ReflectionScriptAppLaunchAuditEntry))
        {
            foreach (ReflectionScriptHint hint in GetAppLaunchAuditEntryHints())
            {
                yield return hint;
            }

            yield break;
        }

        foreach (ReflectionScriptHint hint in GetClrHints(type))
        {
            yield return hint;
        }
    }

    private static IEnumerable<ReflectionScriptHint> GetExtensionMemberInspectorHints()
    {
        yield return new ReflectionScriptHint("Names", "string[]");
        yield return new ReflectionScriptHint("Count", "Int32");
        yield return new ReflectionScriptHint("Has()", "Boolean", "Has(name : string)", "Has(".Length, matchText: "Has()");
        yield return new ReflectionScriptHint("GetMeta()", "EM metadata", "GetMeta(name : string)", "GetMeta(".Length, matchText: "GetMeta()");
        yield return new ReflectionScriptHint("GetValue()", "Object", "GetValue(name : string)", "GetValue(".Length, matchText: "GetValue()");
        yield return new ReflectionScriptHint("SetValue()", "Object", "SetValue(name : string, value : object)", "SetValue(".Length, matchText: "SetValue()");
        yield return new ReflectionScriptHint("AddProperty()", "ReflectionScript property", "AddProperty(name : string, definition : property, returnType : Type, options : EM options)", "AddProperty(".Length, matchText: "AddProperty()");
        yield return new ReflectionScriptHint("AddMethod()", "ReflectionScript method", "AddMethod(name : string, definition : method, returnType : Type, options : EM options)", "AddMethod(".Length, matchText: "AddMethod()");
        yield return new ReflectionScriptHint("IsReflectionScript()", "Boolean", "IsReflectionScript(name : string)", "IsReflectionScript(".Length, matchText: "IsReflectionScript()");
        yield return new ReflectionScriptHint("IsStoredProperty()", "Boolean", "IsStoredProperty(name : string)", "IsStoredProperty(".Length, matchText: "IsStoredProperty()");
        yield return new ReflectionScriptHint("IsStoredValueSerializable()", "Boolean", "IsStoredValueSerializable(name : string)", "IsStoredValueSerializable(".Length, matchText: "IsStoredValueSerializable()");
        yield return new ReflectionScriptHint("WasStoredValueSkippedOnSerialization()", "Boolean", "WasStoredValueSkippedOnSerialization(name : string)", "WasStoredValueSkippedOnSerialization(".Length, matchText: "WasStoredValueSkippedOnSerialization()");
        yield return new ReflectionScriptHint("GetClone()", "DynMember", "GetClone(name : string)", "GetClone(".Length, matchText: "GetClone()");
        yield return new ReflectionScriptHint("PreviewClone()", "EM import preview", "PreviewClone(member : DynMember)", "PreviewClone(".Length, matchText: "PreviewClone()");
        yield return new ReflectionScriptHint("PreviewClones()", "EM import preview[]", "PreviewClones(members : DynMember[])", "PreviewClones(".Length, matchText: "PreviewClones()");
        yield return new ReflectionScriptHint("PreviewWithDependencies()", "EM import preview[]", "PreviewWithDependencies(sourceHost : DynHost, name : string)", "PreviewWithDependencies(".Length, matchText: "PreviewWithDependencies()");
        yield return new ReflectionScriptHint("CheckSafety()", "ReflectionScript safety result", "CheckSafety(name : string)", "CheckSafety(".Length, matchText: "CheckSafety()");
        yield return new ReflectionScriptHint("CheckCloneSafety()", "ReflectionScript safety result", "CheckCloneSafety(member : DynMember)", "CheckCloneSafety(".Length, matchText: "CheckCloneSafety()");
        yield return new ReflectionScriptHint("CheckClonesSafety()", "ReflectionScript safety result", "CheckClonesSafety(members : DynMember[])", "CheckClonesSafety(".Length, matchText: "CheckClonesSafety()");
        yield return new ReflectionScriptHint("CheckWithDependencies()", "ReflectionScript safety result", "CheckWithDependencies(sourceHost : DynHost, name : string)", "CheckWithDependencies(".Length, matchText: "CheckWithDependencies()");
        yield return new ReflectionScriptHint("ListImportableFrom()", "EM metadata[]", "ListImportableFrom(sourceHost : DynHost)", "ListImportableFrom(".Length, matchText: "ListImportableFrom()");
        yield return new ReflectionScriptHint("GetPreviewReport()", "String", "GetPreviewReport(previews)", "GetPreviewReport(".Length, matchText: "GetPreviewReport()");
        yield return new ReflectionScriptHint("GetSafetyReport()", "String", "GetSafetyReport(previews)", "GetSafetyReport(".Length, matchText: "GetSafetyReport()");
        yield return new ReflectionScriptHint("ImportClone()", "EM import result", "ImportClone(member : DynMember)", "ImportClone(".Length, matchText: "ImportClone()");
        yield return new ReflectionScriptHint("ImportClones()", "EM import result", "ImportClones(members : DynMember[])", "ImportClones(".Length, matchText: "ImportClones()");
        yield return new ReflectionScriptHint("ImportWithDependencies()", "EM import result", "ImportWithDependencies(sourceHost : DynHost, name : string)", "ImportWithDependencies(".Length, matchText: "ImportWithDependencies()");
        yield return new ReflectionScriptHint("ListMeta()", "EM metadata[]", "ListMeta()", "ListMeta(".Length, matchText: "ListMeta()");
    }

    private static IEnumerable<ReflectionScriptHint> GetExtensionMemberMetaHints()
    {
        yield return new ReflectionScriptHint("Name", "String", "Name : EM key");
        yield return new ReflectionScriptHint("LocalName", "String", "LocalName : local EM name");
        yield return new ReflectionScriptHint("IdentityText", "String", "IdentityText : root/fork summary");
        yield return new ReflectionScriptHint("IdentityRootName", "String", "IdentityRootName : identity root name");
        yield return new ReflectionScriptHint("IdentityForkName", "String", "IdentityForkName : identity fork name, empty for main fork");
        yield return new ReflectionScriptHint("IdentityIsMainFork", "Boolean", "IdentityIsMainFork : true when the EM is on the default main fork");
        yield return new ReflectionScriptHint("ScriptFingerprintShort", "String", "ScriptFingerprintShort : first 16 hex characters of the script fingerprint");
        yield return new ReflectionScriptHint("ScriptFingerprintHex", "String", "ScriptFingerprintHex : full 32-byte script fingerprint as hex");
        yield return new ReflectionScriptHint("SourceFingerprintHex", "String", "SourceFingerprintHex : full 32-byte normalized-source fingerprint as hex");
        yield return new ReflectionScriptHint("RecSite", "String", "RecSite : full 16-byte evolution marker as hex");
        yield return new ReflectionScriptHint("RecSiteShort", "String", "RecSiteShort : first 16 hex characters of the evolution marker");
        yield return new ReflectionScriptHint("ParentRecSite", "String", "ParentRecSite : previous evolution marker for this EM");
        yield return new ReflectionScriptHint("ParentRecSiteShort", "String", "ParentRecSiteShort : first 16 hex characters of the previous evolution marker");
        yield return new ReflectionScriptHint("ChangeRatio", "Double", "ChangeRatio : estimated code change ratio from parent recsite");
        yield return new ReflectionScriptHint("ChangeRatioText", "String", "ChangeRatioText : formatted code change percentage");
        yield return new ReflectionScriptHint("ChangeKind", "String", "ChangeKind : recsite evolution event kind");
        yield return new ReflectionScriptHint("RecSiteText", "String", "RecSiteText : compact recsite lineage summary");
        yield return new ReflectionScriptHint("RecSiteHistory", "RecSite history[]", "RecSiteHistory : recent recsite lineage entries");
        yield return new ReflectionScriptHint("RecSiteHistoryCount", "Int32", "RecSiteHistoryCount : number of retained recsite history entries");
        yield return new ReflectionScriptHint("RecSiteHistoryText", "String", "RecSiteHistoryText : compact recsite history summary");
        yield return new ReflectionScriptHint("Kind", "String", "Kind : property/method kind");
        yield return new ReflectionScriptHint("ReturnTypeName", "String", "ReturnTypeName : return type");
        yield return new ReflectionScriptHint("Signature", "String", "Signature : EM signature");
        yield return new ReflectionScriptHint("ParameterText", "String", "ParameterText : parameters");
        yield return new ReflectionScriptHint("Parameters", "EM parameter metadata[]", "Parameters : parameter metadata[]");
        yield return new ReflectionScriptHint("Summary", "String", "Summary : documentation summary");
        yield return new ReflectionScriptHint("Usage", "String", "Usage : documentation usage");
        yield return new ReflectionScriptHint("Notes", "String", "Notes : documentation notes");
        yield return new ReflectionScriptHint("Dependencies", "String[]", "Dependencies : declared dependency names");
        yield return new ReflectionScriptHint("SourceVersion", "String", "SourceVersion : source metadata version");
        yield return new ReflectionScriptHint("IsReflectionScript", "Boolean", "IsReflectionScript : script-backed EM");
        yield return new ReflectionScriptHint("IsStoredProperty", "Boolean", "IsStoredProperty : stored script property");
        yield return new ReflectionScriptHint("StoredValueTypeName", "String", "StoredValueTypeName : runtime stored value type");
        yield return new ReflectionScriptHint("IsStoredValueSerializable", "Boolean", "IsStoredValueSerializable : stored value can serialize");
        yield return new ReflectionScriptHint("WasStoredValueSkippedOnSerialization", "Boolean", "WasStoredValueSkippedOnSerialization : stored value skipped during serialization");
        yield return new ReflectionScriptHint("AccessText", "String", "AccessText : RWXS access flags");
        yield return new ReflectionScriptHint("CanRead", "Boolean", "CanRead : policy allows read");
        yield return new ReflectionScriptHint("CanWrite", "Boolean", "CanWrite : policy allows write");
        yield return new ReflectionScriptHint("CanExecute", "Boolean", "CanExecute : policy allows execute");
        yield return new ReflectionScriptHint("CanPeerShare", "Boolean", "CanPeerShare : policy allows peer sharing");
        yield return new ReflectionScriptHint("CanExposeSource", "Boolean", "CanExposeSource : source can be exposed");
        yield return new ReflectionScriptHint("HasSource", "Boolean", "HasSource : source exists");
        yield return new ReflectionScriptHint("SourceLength", "Int32", "SourceLength : script source length");
        yield return new ReflectionScriptHint("DependencyStatus", "String", "DependencyStatus : dependency status");
        yield return new ReflectionScriptHint("DependencyError", "String", "DependencyError : dependency error text");
        yield return new ReflectionScriptHint("Attributes", "DynAttribute metadata[]", "Attributes : visible attribute metadata");
    }

    private static IEnumerable<ReflectionScriptHint> GetExtensionMemberReceptorHints()
    {
        yield return new ReflectionScriptHint("Count", "Int32", "Count : offer count");
        yield return new ReflectionScriptHint("PendingCount", "Int32", "PendingCount : pending offer count");
        yield return new ReflectionScriptHint("Offers", "EM offer[]", "Offers : all receptor offers");
        yield return new ReflectionScriptHint("Pending", "EM offer[]", "Pending : pending receptor offers");
        yield return new ReflectionScriptHint("GetLatest()", "EM offer", "GetLatest()", "GetLatest(".Length, matchText: "GetLatest()");
        yield return new ReflectionScriptHint("GetLatestPending()", "EM offer", "GetLatestPending()", "GetLatestPending(".Length, matchText: "GetLatestPending()");
        yield return new ReflectionScriptHint("FindByMember()", "EM offer", "FindByMember(name : string)", "FindByMember(".Length, matchText: "FindByMember()");
        yield return new ReflectionScriptHint("FindPendingByMember()", "EM offer", "FindPendingByMember(name : string)", "FindPendingByMember(".Length, matchText: "FindPendingByMember()");
        yield return new ReflectionScriptHint("FindImportableByMember()", "EM offer", "FindImportableByMember(name : string)", "FindImportableByMember(".Length, matchText: "FindImportableByMember()");
        yield return new ReflectionScriptHint("FindTrialableByMember()", "EM offer", "FindTrialableByMember(name : string, allowCompatibilityOverride? : bool)", "FindTrialableByMember(".Length, matchText: "FindTrialableByMember()");
        yield return new ReflectionScriptHint("GetImportableOffers()", "EM offer[]", "GetImportableOffers()", "GetImportableOffers(".Length, matchText: "GetImportableOffers()");
        yield return new ReflectionScriptHint("GetTrialableOffers()", "EM offer[]", "GetTrialableOffers(allowCompatibilityOverride? : bool)", "GetTrialableOffers(".Length, matchText: "GetTrialableOffers()");
        yield return new ReflectionScriptHint("ReceiveFrom()", "EM offer", "ReceiveFrom(sourceHost : DynHost, name : string, note? : string)", "ReceiveFrom(".Length, matchText: "ReceiveFrom()");
        yield return new ReflectionScriptHint("ReceiveClone()", "EM offer", "ReceiveClone(member : DynMember, note? : string)", "ReceiveClone(".Length, matchText: "ReceiveClone()");
        yield return new ReflectionScriptHint("ReceiveClones()", "EM offer", "ReceiveClones(members, note? : string)", "ReceiveClones(".Length, matchText: "ReceiveClones()");
        yield return new ReflectionScriptHint("Preview()", "EM import preview[]", "Preview(offerId : Guid|string)", "Preview(".Length, matchText: "Preview()");
        yield return new ReflectionScriptHint("GetReport()", "String", "GetReport(offerId : Guid|string)", "GetReport(".Length, matchText: "GetReport()");
        yield return new ReflectionScriptHint("GetSafetyReport()", "String", "GetSafetyReport(offerId : Guid|string)", "GetSafetyReport(".Length, matchText: "GetSafetyReport()");
        yield return new ReflectionScriptHint("GetCompatibilitySummary()", "EM compatibility summary", "GetCompatibilitySummary(offerId : Guid|string)", "GetCompatibilitySummary(".Length, matchText: "GetCompatibilitySummary()");
        yield return new ReflectionScriptHint("CheckSafety()", "ReflectionScript safety result", "CheckSafety(offerId : Guid|string)", "CheckSafety(".Length, matchText: "CheckSafety()");
        yield return new ReflectionScriptHint("RefreshAllPreviews()", "Int32", "RefreshAllPreviews()", "RefreshAllPreviews(".Length, matchText: "RefreshAllPreviews()");
        yield return new ReflectionScriptHint("Accept()", "EM import result", "Accept(offerId : Guid|string)", "Accept(".Length, matchText: "Accept()");
        yield return new ReflectionScriptHint("AcceptWithCompatibilityOverride()", "EM import result", "AcceptWithCompatibilityOverride(offerId : Guid|string)", "AcceptWithCompatibilityOverride(".Length, matchText: "AcceptWithCompatibilityOverride()");
        yield return new ReflectionScriptHint("TryRun()", "EM trial result", "TryRun(offerId : Guid|string, memberName : string, arg1?, arg2?)", "TryRun(".Length, matchText: "TryRun()");
        yield return new ReflectionScriptHint("TryRunArgs()", "EM trial result", "TryRunArgs(offerId : Guid|string, memberName : string, args : object[])", "TryRunArgs(".Length, matchText: "TryRunArgs()");
        yield return new ReflectionScriptHint("TryRunWithCompatibilityOverride()", "EM trial result", "TryRunWithCompatibilityOverride(offerId : Guid|string, memberName : string, arg1?, arg2?)", "TryRunWithCompatibilityOverride(".Length, matchText: "TryRunWithCompatibilityOverride()");
        yield return new ReflectionScriptHint("TryRunArgsWithCompatibilityOverride()", "EM trial result", "TryRunArgsWithCompatibilityOverride(offerId : Guid|string, memberName : string, args : object[])", "TryRunArgsWithCompatibilityOverride(".Length, matchText: "TryRunArgsWithCompatibilityOverride()");
        yield return new ReflectionScriptHint("TryAcceptAfterTrial()", "EM trial accept result", "TryAcceptAfterTrial(offerId : Guid|string, memberName : string, args : object[], rejectOnFailure? : bool)", "TryAcceptAfterTrial(".Length, matchText: "TryAcceptAfterTrial()");
        yield return new ReflectionScriptHint("TryAcceptAfterTrialWithCompatibilityOverride()", "EM trial accept result", "TryAcceptAfterTrialWithCompatibilityOverride(offerId : Guid|string, memberName : string, args : object[], rejectOnFailure? : bool)", "TryAcceptAfterTrialWithCompatibilityOverride(".Length, matchText: "TryAcceptAfterTrialWithCompatibilityOverride()");
        yield return new ReflectionScriptHint("Reject()", "Boolean", "Reject(offerId : Guid|string, reason? : string)", "Reject(".Length, matchText: "Reject()");
        yield return new ReflectionScriptHint("PassTo()", "EM offer", "PassTo(targetHost : DynHost, offerId : Guid|string, note? : string)", "PassTo(".Length, matchText: "PassTo()");
        yield return new ReflectionScriptHint("Remove()", "Boolean", "Remove(offerId : Guid|string)", "Remove(".Length, matchText: "Remove()");
        yield return new ReflectionScriptHint("Clear()", "void", "Clear()", "Clear(".Length, matchText: "Clear()");
    }

    private static IEnumerable<ReflectionScriptHint> GetAppLauncherHints()
    {
        yield return new ReflectionScriptHint("CanStart()", "Boolean", "CanStart(appPath : string, arguments? : string)", "CanStart(".Length, matchText: "CanStart()");
        yield return new ReflectionScriptHint("Explain()", "app launch decision", "Explain(appPath : string, arguments? : string)", "Explain(".Length, matchText: "Explain()");
        yield return new ReflectionScriptHint("Start()", "app launch result", "Start(appPath : string, arguments? : string)", "Start(".Length, matchText: "Start()");
        yield return new ReflectionScriptHint("AuditCount", "Int32", "AuditCount : app launch audit entry count");
        yield return new ReflectionScriptHint("MaxAuditEntries", "Int32", "MaxAuditEntries : bounded audit size");
        yield return new ReflectionScriptHint("GetAudit()", "app launch audit[]", "GetAudit()", "GetAudit(".Length, matchText: "GetAudit()");
        yield return new ReflectionScriptHint("GetLatestAudit()", "app launch audit", "GetLatestAudit()", "GetLatestAudit(".Length, matchText: "GetLatestAudit()");
        yield return new ReflectionScriptHint("ClearAudit()", "Int32", "ClearAudit()", "ClearAudit(".Length, matchText: "ClearAudit()");
    }

    private static IEnumerable<ReflectionScriptHint> GetPolicyHelperHints()
    {
        yield return new ReflectionScriptHint("IsForeignHost", "Boolean", "IsForeignHost : current host foreign flag");
        yield return new ReflectionScriptHint("RequireSafeReflectionScriptForForeignExtensionMembers", "Boolean", "RequireSafeReflectionScriptForForeignExtensionMembers : safe EM exchange enforcement");
        yield return new ReflectionScriptHint("ForeignHelperAccess", "String", "ForeignHelperAccess : enabled foreign helper flags");
        yield return new ReflectionScriptHint("ApplyForeignEmExchangeStrict()", "String", "ApplyForeignEmExchangeStrict()", "ApplyForeignEmExchangeStrict(".Length, matchText: "ApplyForeignEmExchangeStrict()");
    }

    private static IEnumerable<ReflectionScriptHint> GetAppLaunchDecisionHints()
    {
        yield return new ReflectionScriptHint("Allowed", "Boolean", "Allowed : bool");
        yield return new ReflectionScriptHint("ArgumentsAllowed", "Boolean", "ArgumentsAllowed : bool");
        yield return new ReflectionScriptHint("Status", "String", "Status : allowed/denied");
        yield return new ReflectionScriptHint("IsForeignHost", "Boolean", "IsForeignHost : bool");
        yield return new ReflectionScriptHint("AppPath", "String", "AppPath : normalized app path/name");
        yield return new ReflectionScriptHint("AppName", "String", "AppName : executable file name");
        yield return new ReflectionScriptHint("Arguments", "String", "Arguments : checked app arguments");
        yield return new ReflectionScriptHint("MatchedRule", "String", "MatchedRule : matching allow rule");
        yield return new ReflectionScriptHint("MatchedArgumentRule", "String", "MatchedArgumentRule : matching argument rule");
        yield return new ReflectionScriptHint("ArgumentMode", "String", "ArgumentMode : AnyArguments/NoArguments/StartsWith");
        yield return new ReflectionScriptHint("ArgumentPrefix", "String", "ArgumentPrefix : required prefix when applicable");
        yield return new ReflectionScriptHint("Reason", "String", "Reason : policy explanation");
    }

    private static IEnumerable<ReflectionScriptHint> GetAppLaunchResultHints()
    {
        foreach (ReflectionScriptHint hint in GetAppLaunchDecisionHints())
        {
            yield return hint;
        }

        yield return new ReflectionScriptHint("Started", "Boolean", "Started : bool");
        yield return new ReflectionScriptHint("ProcessId", "Int32", "ProcessId : started process id when available");
        yield return new ReflectionScriptHint("ErrorMessage", "String", "ErrorMessage : start failure or denial message");
    }

    private static IEnumerable<ReflectionScriptHint> GetAppLaunchAuditEntryHints()
    {
        yield return new ReflectionScriptHint("TimeUtc", "DateTime", "TimeUtc : UTC audit time");
        yield return new ReflectionScriptHint("Action", "String", "Action : Explain/Start");
        yield return new ReflectionScriptHint("HostId", "Guid", "HostId : DynHost id");
        yield return new ReflectionScriptHint("HostTypeName", "String", "HostTypeName : host data type");
        yield return new ReflectionScriptHint("IsForeignHost", "Boolean", "IsForeignHost : bool");
        yield return new ReflectionScriptHint("AppPath", "String", "AppPath : checked app path/name");
        yield return new ReflectionScriptHint("AppName", "String", "AppName : executable file name");
        yield return new ReflectionScriptHint("Arguments", "String", "Arguments : checked app arguments");
        yield return new ReflectionScriptHint("Allowed", "Boolean", "Allowed : bool");
        yield return new ReflectionScriptHint("ArgumentsAllowed", "Boolean", "ArgumentsAllowed : bool");
        yield return new ReflectionScriptHint("Started", "Boolean", "Started : bool");
        yield return new ReflectionScriptHint("Status", "String", "Status : allowed/denied/started/failed");
        yield return new ReflectionScriptHint("MatchedRule", "String", "MatchedRule : matching app rule");
        yield return new ReflectionScriptHint("MatchedArgumentRule", "String", "MatchedArgumentRule : matching argument rule");
        yield return new ReflectionScriptHint("Reason", "String", "Reason : policy explanation");
        yield return new ReflectionScriptHint("ErrorMessage", "String", "ErrorMessage : start error");
        yield return new ReflectionScriptHint("ProcessId", "Int32", "ProcessId : process id when available");
    }

    private static IEnumerable<ReflectionScriptHint> GetExtensionMemberOfferHints()
    {
        yield return new ReflectionScriptHint("OfferId", "Guid", "OfferId : Guid");
        yield return new ReflectionScriptHint("ReceivedAt", "DateTime", "ReceivedAt : DateTime");
        yield return new ReflectionScriptHint("SourceHostId", "String", "SourceHostId : string");
        yield return new ReflectionScriptHint("SourceHostTypeName", "String", "SourceHostTypeName : string");
        yield return new ReflectionScriptHint("Status", "EM offer status", "Status : pending/accepted/rejected/failed");
        yield return new ReflectionScriptHint("Note", "String", "Note : string");
        yield return new ReflectionScriptHint("MemberCount", "Int32", "MemberCount : int");
        yield return new ReflectionScriptHint("PreviewItems", "EM import preview[]", "PreviewItems : preview rows");
        yield return new ReflectionScriptHint("Report", "String", "Report : preview/import report");
        yield return new ReflectionScriptHint("Result", "EM import result", "Result : last accept result");
        yield return new ReflectionScriptHint("TrialCount", "Int32", "TrialCount : trial run count");
        yield return new ReflectionScriptHint("LastTrial", "EM trial result", "LastTrial : last trial result");
        yield return new ReflectionScriptHint("LastTrialSummary", "String", "LastTrialSummary : persisted trial text");
        yield return new ReflectionScriptHint("LastTrialReport", "String", "LastTrialReport : compact trial report");
        yield return new ReflectionScriptHint("LastTrialSuccess", "Boolean?", "LastTrialSuccess : persisted success state");
        yield return new ReflectionScriptHint("LastTrialReturnText", "String", "LastTrialReturnText : persisted return value text");
        yield return new ReflectionScriptHint("LastTrialErrorMessage", "String", "LastTrialErrorMessage : persisted error text");
        yield return new ReflectionScriptHint("LastDecisionSummary", "String", "LastDecisionSummary : persisted encounter decision text");
        yield return new ReflectionScriptHint("LastDecisionStatus", "String", "LastDecisionStatus : accepted/pending/rejected/accept failed");
        yield return new ReflectionScriptHint("LastDecisionAccepted", "Boolean?", "LastDecisionAccepted : persisted accepted state");
        yield return new ReflectionScriptHint("LastDecisionRejected", "Boolean?", "LastDecisionRejected : persisted rejected state");
        yield return new ReflectionScriptHint("LastDecisionImportedCount", "Int32", "LastDecisionImportedCount : int");
        yield return new ReflectionScriptHint("LastDecisionErrorMessage", "String", "LastDecisionErrorMessage : persisted decision error text");
        yield return new ReflectionScriptHint("HasMember()", "Boolean", "HasMember(name : string)", "HasMember(".Length, matchText: "HasMember()");
        yield return new ReflectionScriptHint("GetMemberNames()", "string[]", "GetMemberNames()", "GetMemberNames(".Length, matchText: "GetMemberNames()");
        yield return new ReflectionScriptHint("GetImportableMemberNames()", "string[]", "GetImportableMemberNames()", "GetImportableMemberNames(".Length, matchText: "GetImportableMemberNames()");
        yield return new ReflectionScriptHint("GetBlockedMemberNames()", "string[]", "GetBlockedMemberNames()", "GetBlockedMemberNames(".Length, matchText: "GetBlockedMemberNames()");
        yield return new ReflectionScriptHint("GetAction()", "String", "GetAction(name : string)", "GetAction(".Length, matchText: "GetAction()");
        yield return new ReflectionScriptHint("CanImport()", "Boolean", "CanImport(name : string)", "CanImport(".Length, matchText: "CanImport()");
        yield return new ReflectionScriptHint("CanTryRun()", "Boolean", "CanTryRun(name : string, allowCompatibilityOverride? : bool)", "CanTryRun(".Length, matchText: "CanTryRun()");
        yield return new ReflectionScriptHint("GetBlockedReason()", "String", "GetBlockedReason(name : string)", "GetBlockedReason(".Length, matchText: "GetBlockedReason()");
        yield return new ReflectionScriptHint("GetMemberSummary()", "String", "GetMemberSummary(name : string)", "GetMemberSummary(".Length, matchText: "GetMemberSummary()");
        yield return new ReflectionScriptHint("GetStoredMemberSummary()", "String", "GetStoredMemberSummary(name : string)", "GetStoredMemberSummary(".Length, matchText: "GetStoredMemberSummary()");
        yield return new ReflectionScriptHint("GetTrialSummary()", "String", "GetTrialSummary(name? : string)", "GetTrialSummary(".Length, matchText: "GetTrialSummary()");
        yield return new ReflectionScriptHint("GetCompatibilitySummary()", "EM compatibility summary", "GetCompatibilitySummary()", "GetCompatibilitySummary(".Length, matchText: "GetCompatibilitySummary()");
    }

    private static IEnumerable<ReflectionScriptHint> GetExtensionMemberTrialResultHints()
    {
        yield return new ReflectionScriptHint("Success", "Boolean", "Success : bool");
        yield return new ReflectionScriptHint("ReturnValue", "Object", "ReturnValue : object");
        yield return new ReflectionScriptHint("ReturnTypeName", "String", "ReturnTypeName : string");
        yield return new ReflectionScriptHint("ErrorMessage", "String", "ErrorMessage : string");
        yield return new ReflectionScriptHint("ErrorKind", "String", "ErrorKind : structured error kind");
        yield return new ReflectionScriptHint("ErrorCode", "String", "ErrorCode : structured error code");
        yield return new ReflectionScriptHint("ErrorMember", "String", "ErrorMember : structured error member");
        yield return new ReflectionScriptHint("WasLiveRun", "Boolean", "WasLiveRun : trial executed against live host");
        yield return new ReflectionScriptHint("RestoredExtensionMemberOverlay", "Boolean", "RestoredExtensionMemberOverlay : temporary EM overlay restored");
        yield return new ReflectionScriptHint("Warning", "String", "Warning : live trial side-effect warning");
        yield return new ReflectionScriptHint("MemberName", "String", "MemberName : tried member name");
        yield return new ReflectionScriptHint("Signature", "String", "Signature : tried EM signature");
        yield return new ReflectionScriptHint("DefaultParameterText", "String", "DefaultParameterText : optional/default parameters");
        yield return new ReflectionScriptHint("DependencyStatus", "String", "DependencyStatus : dependency check result");
        yield return new ReflectionScriptHint("SafetyStatus", "String", "SafetyStatus : Allowed/Denied/Unknown");
        yield return new ReflectionScriptHint("SafetySummary", "String", "SafetySummary : safety summary");
        yield return new ReflectionScriptHint("SafetyProblemLocation", "String", "SafetyProblemLocation : first denied/unknown source location");
        yield return new ReflectionScriptHint("SafetyProblemUsage", "String", "SafetyProblemUsage : first denied/unknown source usage");
        yield return new ReflectionScriptHint("SafetyProblemMessage", "String", "SafetyProblemMessage : first denied/unknown safety reason");
        yield return new ReflectionScriptHint("CompatibilityStatus", "String", "CompatibilityStatus : offer compatibility status");
        yield return new ReflectionScriptHint("SourceLength", "Int32", "SourceLength : script source length");
        yield return new ReflectionScriptHint("CanImport", "Boolean", "CanImport : preview row importable");
        yield return new ReflectionScriptHint("CanTryRun", "Boolean", "CanTryRun : trial-run allowed");
        yield return new ReflectionScriptHint("ArgumentTypesText", "String", "ArgumentTypesText : supplied argument runtime types");
        yield return new ReflectionScriptHint("Report", "String", "Report : compact trial report");
        yield return new ReflectionScriptHint("ImportedCount", "Int32", "ImportedCount : int");
        yield return new ReflectionScriptHint("CompatibilityOverrideCount", "Int32", "CompatibilityOverrideCount : int");
        yield return new ReflectionScriptHint("SkippedIncompatibleDataTypeCount", "Int32", "SkippedIncompatibleDataTypeCount : int");
    }

    private static IEnumerable<ReflectionScriptHint> GetExtensionMemberTrialAcceptResultHints()
    {
        yield return new ReflectionScriptHint("TrialSucceeded", "Boolean", "TrialSucceeded : bool");
        yield return new ReflectionScriptHint("Accepted", "Boolean", "Accepted : bool");
        yield return new ReflectionScriptHint("Rejected", "Boolean", "Rejected : bool");
        yield return new ReflectionScriptHint("Status", "String", "Status : accepted/pending/rejected/accept failed");
        yield return new ReflectionScriptHint("ErrorMessage", "String", "ErrorMessage : string");
        yield return new ReflectionScriptHint("Trial", "EM trial result", "Trial : trial result");
        yield return new ReflectionScriptHint("AcceptResult", "EM import result", "AcceptResult : accept result");
        yield return new ReflectionScriptHint("ImportedCount", "Int32", "ImportedCount : int");
    }

    private static IEnumerable<ReflectionScriptHint> GetExtensionMemberPeerShareResultHints()
    {
        yield return new ReflectionScriptHint("ImportedCount", "Int32", "ImportedCount : int");
        yield return new ReflectionScriptHint("CompatibilityOverrideCount", "Int32", "CompatibilityOverrideCount : int");
        yield return new ReflectionScriptHint("SkippedIncompatibleDataTypeCount", "Int32", "SkippedIncompatibleDataTypeCount : int");
        yield return new ReflectionScriptHint("SkippedPrivateConflictCount", "Int32", "SkippedPrivateConflictCount : int");
        yield return new ReflectionScriptHint("SkippedIncompatibleConflictCount", "Int32", "SkippedIncompatibleConflictCount : int");
        yield return new ReflectionScriptHint("SkippedNullCount", "Int32", "SkippedNullCount : int");
        yield return new ReflectionScriptHint("SkippedNonScriptCount", "Int32", "SkippedNonScriptCount : int");
        yield return new ReflectionScriptHint("SkippedSafetyCount", "Int32", "SkippedSafetyCount : int");
        yield return new ReflectionScriptHint("SafetyStatus", "String", "SafetyStatus : safety status when enforced");
        yield return new ReflectionScriptHint("SafetySummary", "String", "SafetySummary : safety summary when enforced");
        yield return new ReflectionScriptHint("Items", "EM import result item[]", "Items : per-member import rows");
    }

    private static IEnumerable<ReflectionScriptHint> GetExtensionMemberPeerShareResultItemHints()
    {
        yield return new ReflectionScriptHint("Name", "String", "Name : EM key");
        yield return new ReflectionScriptHint("LocalName", "String", "LocalName : local EM name");
        yield return new ReflectionScriptHint("IdentityText", "String", "IdentityText : root/fork summary");
        yield return new ReflectionScriptHint("IdentityRootName", "String", "IdentityRootName : identity root name");
        yield return new ReflectionScriptHint("IdentityForkName", "String", "IdentityForkName : identity fork name, empty for main fork");
        yield return new ReflectionScriptHint("IdentityIsMainFork", "Boolean", "IdentityIsMainFork : true when the EM is on the default main fork");
        yield return new ReflectionScriptHint("ScriptFingerprintShort", "String", "ScriptFingerprintShort : first 16 hex characters of the script fingerprint");
        yield return new ReflectionScriptHint("ScriptFingerprintHex", "String", "ScriptFingerprintHex : full 32-byte script fingerprint as hex");
        yield return new ReflectionScriptHint("SourceFingerprintHex", "String", "SourceFingerprintHex : full 32-byte normalized-source fingerprint as hex");
        yield return new ReflectionScriptHint("Kind", "String", "Kind : property/method kind");
        yield return new ReflectionScriptHint("Signature", "String", "Signature : EM signature");
        yield return new ReflectionScriptHint("ActionText", "String", "ActionText : preview/import action");
        yield return new ReflectionScriptHint("CanImport", "Boolean", "CanImport : preview row importable");
        yield return new ReflectionScriptHint("Selected", "Boolean", "Selected : selected for import");
        yield return new ReflectionScriptHint("Imported", "Boolean", "Imported : imported successfully");
        yield return new ReflectionScriptHint("Skipped", "Boolean", "Skipped : not imported");
        yield return new ReflectionScriptHint("CompatibilityOverride", "Boolean", "CompatibilityOverride : imported or trialed with data-type override");
        yield return new ReflectionScriptHint("ErrorKind", "String", "ErrorKind : structured error kind");
        yield return new ReflectionScriptHint("ErrorCode", "String", "ErrorCode : structured error code");
        yield return new ReflectionScriptHint("ErrorMember", "String", "ErrorMember : structured error member");
        yield return new ReflectionScriptHint("Message", "String", "Message : row explanation");
        yield return new ReflectionScriptHint("DependencyStatus", "String", "DependencyStatus : dependency status");
        yield return new ReflectionScriptHint("DependencyGraftingText", "String", "DependencyGraftingText : dependency grafting notes");
        yield return new ReflectionScriptHint("DependencyGraftingNotes", "String[]", "DependencyGraftingNotes : dependency grafting note lines");
        yield return new ReflectionScriptHint("CompatibilityStatus", "String", "CompatibilityStatus : compatibility status");
        yield return new ReflectionScriptHint("SafetyStatus", "String", "SafetyStatus : safety status when enforced");
        yield return new ReflectionScriptHint("SafetySummary", "String", "SafetySummary : safety summary when enforced");
        yield return new ReflectionScriptHint("SafetyProblemLocation", "String", "SafetyProblemLocation : first denied/unknown source location");
        yield return new ReflectionScriptHint("SafetyProblemUsage", "String", "SafetyProblemUsage : first denied/unknown source usage");
        yield return new ReflectionScriptHint("SafetyProblemMessage", "String", "SafetyProblemMessage : first denied/unknown safety reason");
    }

    private static IEnumerable<ReflectionScriptHint> GetExtensionMemberPeerSharePreviewItemHints()
    {
        yield return new ReflectionScriptHint("Key", "String", "Key : EM key");
        yield return new ReflectionScriptHint("IdentityText", "String", "IdentityText : root/fork summary");
        yield return new ReflectionScriptHint("IdentityRootName", "String", "IdentityRootName : identity root name");
        yield return new ReflectionScriptHint("IdentityForkName", "String", "IdentityForkName : identity fork name, empty for main fork");
        yield return new ReflectionScriptHint("IdentityIsMainFork", "Boolean", "IdentityIsMainFork : true when the EM is on the default main fork");
        yield return new ReflectionScriptHint("ScriptFingerprintShort", "String", "ScriptFingerprintShort : first 16 hex characters of the script fingerprint");
        yield return new ReflectionScriptHint("ScriptFingerprintHex", "String", "ScriptFingerprintHex : full 32-byte script fingerprint as hex");
        yield return new ReflectionScriptHint("SourceFingerprintHex", "String", "SourceFingerprintHex : full 32-byte normalized-source fingerprint as hex");
        yield return new ReflectionScriptHint("ActionText", "String", "ActionText : preview action");
        yield return new ReflectionScriptHint("CanImport", "Boolean", "CanImport : preview row importable");
        yield return new ReflectionScriptHint("IsSelected", "Boolean", "IsSelected : selected for import");
        yield return new ReflectionScriptHint("Kind", "String", "Kind : property/method kind");
        yield return new ReflectionScriptHint("Signature", "String", "Signature : EM signature");
        yield return new ReflectionScriptHint("ReturnTypeName", "String", "ReturnTypeName : return type");
        yield return new ReflectionScriptHint("ParameterText", "String", "ParameterText : parameters");
        yield return new ReflectionScriptHint("DefaultParameterText", "String", "DefaultParameterText : optional/default parameters");
        yield return new ReflectionScriptHint("DependencyStatus", "String", "DependencyStatus : dependency status");
        yield return new ReflectionScriptHint("DependencyGraftingText", "String", "DependencyGraftingText : dependency grafting notes");
        yield return new ReflectionScriptHint("DependencyGraftingNotes", "String[]", "DependencyGraftingNotes : dependency grafting note lines");
        yield return new ReflectionScriptHint("CanPeerShare", "Boolean", "CanPeerShare : target policy permits peer share");
        yield return new ReflectionScriptHint("SourceLength", "Int32", "SourceLength : script source length");
        yield return new ReflectionScriptHint("Message", "String", "Message : preview explanation");
        yield return new ReflectionScriptHint("Report", "String", "Report : preview report text");
        yield return new ReflectionScriptHint("SafetyStatus", "String", "SafetyStatus : Allowed/Denied/Unknown");
        yield return new ReflectionScriptHint("SafetySummary", "String", "SafetySummary : safety summary");
        yield return new ReflectionScriptHint("SafetyProblemLocation", "String", "SafetyProblemLocation : first denied/unknown source location");
        yield return new ReflectionScriptHint("SafetyProblemLine", "Int32", "SafetyProblemLine : first denied/unknown source line");
        yield return new ReflectionScriptHint("SafetyProblemColumn", "Int32", "SafetyProblemColumn : first denied/unknown source column");
        yield return new ReflectionScriptHint("SafetyProblemUsage", "String", "SafetyProblemUsage : first denied/unknown source usage");
        yield return new ReflectionScriptHint("SafetyProblemMessage", "String", "SafetyProblemMessage : first denied/unknown safety reason");
    }

    private static IEnumerable<ReflectionScriptHint> GetExtensionMemberCompatibilitySummaryHints()
    {
        yield return new ReflectionScriptHint("Status", "String", "Status : importable/blocked reason");
        yield return new ReflectionScriptHint("Message", "String", "Message : summary text");
        yield return new ReflectionScriptHint("TotalCount", "Int32", "TotalCount : int");
        yield return new ReflectionScriptHint("ImportableCount", "Int32", "ImportableCount : int");
        yield return new ReflectionScriptHint("BlockedCount", "Int32", "BlockedCount : int");
        yield return new ReflectionScriptHint("AllImportable", "Boolean", "AllImportable : bool");
        yield return new ReflectionScriptHint("HasBlockedDataType", "Boolean", "HasBlockedDataType : bool");
        yield return new ReflectionScriptHint("HasBlockedDependency", "Boolean", "HasBlockedDependency : bool");
        yield return new ReflectionScriptHint("HasConflict", "Boolean", "HasConflict : bool");
        yield return new ReflectionScriptHint("IncompatibleDataTypeCount", "Int32", "IncompatibleDataTypeCount : int");
        yield return new ReflectionScriptHint("BlockedDependencyCount", "Int32", "BlockedDependencyCount : int");
        yield return new ReflectionScriptHint("PrivateConflictCount", "Int32", "PrivateConflictCount : int");
        yield return new ReflectionScriptHint("IncompatibleConflictCount", "Int32", "IncompatibleConflictCount : int");
        yield return new ReflectionScriptHint("NonScriptCount", "Int32", "NonScriptCount : int");
        yield return new ReflectionScriptHint("InvalidCount", "Int32", "InvalidCount : int");
    }

    private static IEnumerable<ReflectionScriptHint> GetReflectionScriptSafetyResultHints()
    {
        yield return new ReflectionScriptHint("Allowed", "Boolean", "Allowed : no denied or unknown safety rows");
        yield return new ReflectionScriptHint("Status", "String", "Status : Allowed/Denied/Unknown");
        yield return new ReflectionScriptHint("Summary", "String", "Summary : compact safety summary");
        yield return new ReflectionScriptHint("AllowedCount", "Int32", "AllowedCount : allowed row count");
        yield return new ReflectionScriptHint("DeniedCount", "Int32", "DeniedCount : denied row count");
        yield return new ReflectionScriptHint("UnknownCount", "Int32", "UnknownCount : unknown row count");
        yield return new ReflectionScriptHint("Items", "ReflectionScript safety item[]", "Items : safety rows");
    }

    private static IEnumerable<ReflectionScriptHint> GetReflectionScriptSafetyItemHints()
    {
        yield return new ReflectionScriptHint("Status", "ReflectionScript safety status", "Status : Allowed/Denied/Unknown");
        yield return new ReflectionScriptHint("SourceMemberName", "String", "SourceMemberName : EM being checked");
        yield return new ReflectionScriptHint("Kind", "String", "Kind : Dependency/Type/ClrMember/DynMember/HostHelper/BuiltIn/Call");
        yield return new ReflectionScriptHint("Target", "String", "Target : referenced target");
        yield return new ReflectionScriptHint("Capability", "String", "Capability : required capability");
        yield return new ReflectionScriptHint("Message", "String", "Message : safety explanation");
        yield return new ReflectionScriptHint("ErrorCode", "String", "ErrorCode : structured error code");
        yield return new ReflectionScriptHint("SourceLocation", "String", "SourceLocation : source line/column");
        yield return new ReflectionScriptHint("Line", "Int32", "Line : 1-based source line");
        yield return new ReflectionScriptHint("Column", "Int32", "Column : 1-based source column");
        yield return new ReflectionScriptHint("Usage", "String", "Usage : referenced source text");
    }

    private IEnumerable<ReflectionScriptHint> GetStaticClrHints(Type type)
    {
        const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static;

        foreach (System.Reflection.PropertyInfo property in type.GetProperties(flags).OrderBy(property => property.Name, StringComparer.OrdinalIgnoreCase))
        {
            yield return new ReflectionScriptHint(
                property.Name,
                property.PropertyType.Name,
                isDisabled: IsClrMemberDenied(property, ReflectionScriptAccessCapability.StaticRead),
                disabledMarker: GetClrPropertyAccessMarker(property));
        }

        foreach (System.Reflection.FieldInfo field in type.GetFields(flags).OrderBy(field => field.Name, StringComparer.OrdinalIgnoreCase))
        {
            yield return new ReflectionScriptHint(
                field.Name,
                field.FieldType.Name,
                isDisabled: IsClrMemberDenied(field, ReflectionScriptAccessCapability.StaticRead),
                disabledMarker: GetClrFieldAccessMarker(field));
        }

        foreach (System.Reflection.MethodInfo method in type.GetMethods(flags).Where(method => !method.IsSpecialName).OrderBy(method => method.Name, StringComparer.OrdinalIgnoreCase))
        {
            yield return CreateClrMethodHint(
                method,
                IsClrMemberDenied(method, ReflectionScriptAccessCapability.StaticExecute));
        }
    }

    private IEnumerable<ReflectionScriptHint> GetConstructorHints(Type type)
    {
        foreach (System.Reflection.ConstructorInfo constructor in type.GetConstructors()
            .OrderBy(constructor => constructor.GetParameters().Length))
        {
            yield return CreateConstructorHint(
                type,
                constructor,
                IsClrMemberDenied(constructor, ReflectionScriptAccessCapability.Construct));
        }
    }

    private static ReflectionScriptHint CreateClrMethodHint(System.Reflection.MethodInfo method, bool isDisabled = false)
    {
        System.Reflection.ParameterInfo[] parameters = method.GetParameters();
        string displayText = method.Name + "(" + string.Join(", ", parameters.Select(FormatClrParameterHint)) + ")";
        string[] argumentSlots = CreateClrArgumentSlots(parameters);
        string insertText = method.Name + CreateArgumentSlots(argumentSlots);
        return new ReflectionScriptHint(
            insertText,
            method.ReturnType.Name,
            displayText,
            GetFirstEditableArgumentOffset(method.Name.Length + 1, argumentSlots),
            isDisabled: isDisabled);
    }

    private static ReflectionScriptHint CreateDynMethodHint(DynMethod method, string description, bool isDisabled = false, string displayName = null)
    {
        if (method is MethodWrapperDynMethod wrappedMethod
            && (string.IsNullOrWhiteSpace(displayName) || string.Equals(displayName, method.Name, StringComparison.Ordinal)))
        {
            return CreateClrMethodHint(wrappedMethod.Method, isDisabled);
        }

        (string ParamName, Type ParamType)[] parameters = method.Params ?? [];
        string memberName = string.IsNullOrWhiteSpace(displayName) ? method.Name : displayName;
        string displayText = memberName + "(" + string.Join(", ", parameters.Select((_, index) =>
            FormatDynParameterHint(method, index))) + ")";
        string[] argumentSlots = CreateDynArgumentSlots(method);
        string insertText = memberName + CreateArgumentSlots(argumentSlots);
        string returnType = method.ReturnType?.Name ?? description;
        return new ReflectionScriptHint(
            insertText,
            returnType,
            displayText,
            GetFirstEditableArgumentOffset(memberName.Length + 1, argumentSlots),
            isDisabled: isDisabled);
    }

    private ReflectionScriptHint CreateExtensionMemberHint(DynHost host, string extensionMemberKey, DynMember member)
    {
        ReflectionScriptAccessCapability capability = member is DynMethod
            ? ReflectionScriptAccessCapability.Execute
            : ReflectionScriptAccessCapability.Read;
        bool isDisabled = IsDynMemberDenied(host, member, capability, isExtensionMember: true);
        string description = BuildExtensionMemberHintDescription(host, member);

        if (member is DynMethod method)
        {
            (string ParamName, Type ParamType)[] parameters = method.Params ?? [];
            string displayText = "[EM] " + extensionMemberKey + "(" + string.Join(", ", parameters.Select((_, index) =>
                FormatDynParameterHint(method, index))) + ")";
            string[] argumentSlots = CreateDynArgumentSlots(method);
            string insertText = extensionMemberKey + CreateArgumentSlots(argumentSlots);
            return new ReflectionScriptHint(
                insertText,
                description,
                displayText,
                GetFirstEditableArgumentOffset(extensionMemberKey.Length + 1, argumentSlots),
                matchText: extensionMemberKey + "()",
                isDisabled: isDisabled);
        }

        return new ReflectionScriptHint(
            extensionMemberKey,
            description,
            "[EM] " + extensionMemberKey,
            isDisabled: isDisabled,
            disabledMarker: member is DynProperty property ? GetDynPropertyAccessMarker(property) : null);
    }

    private static string FormatDynParameterHint(DynMethod method, int index)
    {
        return ReflectionScriptDynMemberFormatter.FormatParameter(method, index, FormatParameterTypeHint);
    }

    private string BuildExtensionMemberHintDescription(DynHost host, DynMember member)
    {
        List<string> parts = new()
        {
            member is DynMethod ? "EM method" : "EM property"
        };

        if (member.ReturnType is not null)
        {
            parts.Add("returns " + FormatHintTypeName(member.ReturnType));
        }

        ReflectionScriptDocumentationDynAttribute docs = member.Attributes?
            .OfType<ReflectionScriptDocumentationDynAttribute>()
            .FirstOrDefault();
        if (!string.IsNullOrWhiteSpace(docs?.Summary))
        {
            parts.Add(docs.Summary.Trim());
        }

        if (!string.IsNullOrWhiteSpace(docs?.Usage))
        {
            parts.Add("usage: " + docs.Usage.Trim());
        }

        int dependencyCount = member.Attributes?
            .OfType<ReflectionScriptDependencyDynAttribute>()
            .Count(attribute => !string.IsNullOrWhiteSpace(attribute.MemberName))
            ?? 0;
        parts.Add("deps: " + dependencyCount);
        parts.Add(ReflectionScriptRecSiteDisplay.FormatMemberSummary(member));
        parts.Add("share: " + (this.Context.AccessPolicy.CanAccess(host, member, ReflectionScriptAccessCapability.PeerShare, isExtensionMember: true) ? "yes" : "no"));
        return string.Join("; ", parts);
    }

    private static ReflectionScriptHint CreateConstructorHint(Type type, System.Reflection.ConstructorInfo constructor, bool isDisabled = false)
    {
        System.Reflection.ParameterInfo[] parameters = constructor.GetParameters();
        string displayName = type.Name;
        string displayText = displayName + "(" + string.Join(", ", parameters.Select(FormatClrParameterHint)) + ")";
        string[] argumentSlots = CreateClrArgumentSlots(parameters);
        string insertText = CreateArgumentSlotContents(argumentSlots);
        return new ReflectionScriptHint(
            insertText,
            "constructor",
            displayText,
            GetFirstEditableArgumentOffset(0, argumentSlots),
            matchText: displayText,
            isDisabled: isDisabled);
    }

    private static string FormatClrParameterHint(System.Reflection.ParameterInfo parameter)
    {
        bool isParamArray = parameter.GetCustomAttributes(typeof(ParamArrayAttribute), inherit: false).Length > 0;
        string name = parameter.Name ?? "arg";
        if (isParamArray)
        {
            name += "...";
        }
        else if (parameter.IsOptional)
        {
            name += "?";
        }

        string text = name + " : " + FormatParameterTypeHint(parameter.ParameterType);
        if (parameter.IsOptional && !isParamArray)
        {
            text += " = " + FormatDefaultValue(
                ReflectionScriptDynMemberFormatter.GetOptionalDefaultValue(parameter),
                parameter.ParameterType);
        }

        return text;
    }

    private static string FormatDefaultValue(object value, Type declaredType = null)
    {
        if (value is null)
        {
            return "null";
        }

        if (value is DBNull)
        {
            return "default";
        }

        if (value is string text)
        {
            return "\"" + text.Replace("\"", "\"\"") + "\"";
        }

        if (value is bool boolValue)
        {
            return boolValue ? "true" : "false";
        }

        Type valueType = Nullable.GetUnderlyingType(declaredType) ?? declaredType ?? value.GetType();
        if (valueType.IsEnum)
        {
            object enumValue = value.GetType().IsEnum ? value : Enum.ToObject(valueType, value);
            string enumName = Enum.GetName(valueType, enumValue);
            if (!string.IsNullOrWhiteSpace(enumName))
            {
                return "{" + valueType.FullName + "}." + enumName;
            }
        }

        return Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture);
    }

    private ReflectionScriptHint CreatePolicyAwareDynHint(
        DynHost host,
        DynMember member,
        string insertText,
        string description,
        ReflectionScriptAccessCapability capability,
        bool isExtensionMember = false)
    {
        return new ReflectionScriptHint(
            insertText,
            description,
            isDisabled: IsDynMemberDenied(host, member, capability, isExtensionMember),
            disabledMarker: member is DynProperty property ? GetDynPropertyAccessMarker(property) : null);
    }

    private static bool TryGetDefaultExtensionMemberHintName(DynHost host, DynMember member, out string hintName)
    {
        hintName = member?.Name ?? "";
        if (host?.ExtensionMembers is null || member is null || !IsProjectedExtensionMember(member))
        {
            return true;
        }

        if (!host.ExtensionMembers.ContainsKey(member.Name))
        {
            return true;
        }

        ReflectionScriptExtensionMemberIdentity identity = ReflectionScriptExtensionMemberIdentity.Parse(member.Name);
        if (!identity.IsMainFork)
        {
            return false;
        }

        if (!ReflectionScriptExtensionMemberIdentity.TryResolveSingle(
            host.ExtensionMembers.Keys.Where(DynHost.IsCurrentHostExtensionKey),
            identity.RootName,
            out string resolvedKey,
            out _))
        {
            return false;
        }

        if (!string.Equals(resolvedKey, member.Name, StringComparison.Ordinal))
        {
            return false;
        }

        hintName = identity.RootName;
        return true;
    }

    private static bool IsProjectedExtensionMember(DynMember member)
    {
        return member?.Attributes?.Any(attribute => attribute is ProjectedExtensionMemberDynAttribute) == true;
    }

    private static string GetDynPropertyAccessMarker(DynProperty property)
    {
        if (property.canRead && property.canWrite)
        {
            return "RW";
        }

        if (property.canRead)
        {
            return "R";
        }

        if (property.canWrite)
        {
            return "W";
        }

        return "-";
    }

    private static string GetClrPropertyAccessMarker(System.Reflection.PropertyInfo property)
    {
        bool canRead = property.GetGetMethod() is not null;
        bool canWrite = property.GetSetMethod() is not null;
        if (canRead && canWrite)
        {
            return "RW";
        }

        if (canRead)
        {
            return "R";
        }

        if (canWrite)
        {
            return "W";
        }

        return "-";
    }

    private static string GetClrFieldAccessMarker(System.Reflection.FieldInfo field)
    {
        return field.IsInitOnly || field.IsLiteral ? "R" : "RW";
    }

    private bool IsDynMemberDenied(
        DynHost host,
        DynMember member,
        ReflectionScriptAccessCapability capability,
        bool isExtensionMember = false)
    {
        return !this.Context.AccessPolicy.CanAccess(host, member, capability, isExtensionMember);
    }

    private bool IsClrMemberDenied(System.Reflection.MemberInfo member, ReflectionScriptAccessCapability capability)
    {
        return !this.Context.AccessPolicy.CanAccessClrMember(this.Host, member, capability);
    }

    private static string CreateArgumentSlots(int parameterCount)
    {
        if (parameterCount <= 0)
        {
            return "()";
        }

        return "(" + CreateArgumentSlotContents(parameterCount) + ")";
    }

    private static string CreateArgumentSlots(IReadOnlyList<string> argumentSlots)
        => "(" + CreateArgumentSlotContents(argumentSlots) + ")";

    private static string CreateArgumentSlotContents(int parameterCount)
    {
        if (parameterCount <= 0)
        {
            return "";
        }

        return string.Join(", ", Enumerable.Repeat("", parameterCount));
    }

    private static string CreateArgumentSlotContents(IReadOnlyList<string> argumentSlots)
        => string.Join(", ", argumentSlots ?? []);

    private static string[] CreateClrArgumentSlots(System.Reflection.ParameterInfo[] parameters)
        => (parameters ?? []).Select(parameter =>
            parameter.IsOptional && !ReflectionScriptDynMemberFormatter.IsParamsParameter(parameter)
                ? FormatDefaultValue(
                    ReflectionScriptDynMemberFormatter.GetOptionalDefaultValue(parameter),
                    parameter.ParameterType)
                : "").ToArray();

    private static string[] CreateDynArgumentSlots(DynMethod method)
    {
        (string ParamName, Type ParamType)[] parameters = method.Params ?? [];
        return parameters.Select((parameter, index) =>
            ReflectionScriptDynMemberFormatter.TryGetDefaultValue(method, index, out object defaultValue)
                ? FormatDefaultValue(defaultValue, parameter.ParamType)
                : "").ToArray();
    }

    private static int? GetFirstEditableArgumentOffset(int argumentsStartOffset, IReadOnlyList<string> argumentSlots)
    {
        int position = argumentsStartOffset;
        for (int index = 0; index < (argumentSlots?.Count ?? 0); index++)
        {
            if (string.IsNullOrEmpty(argumentSlots[index]))
            {
                return position;
            }

            position += argumentSlots[index].Length + 2;
        }

        return null;
    }

    private static int? GetMethodCaretOffset(string methodName, int parameterCount)
    {
        return parameterCount > 0 ? methodName.Length + 1 : null;
    }

    private IEnumerable<ReflectionScriptHint> FilterHints(IEnumerable<ReflectionScriptHint> hints, string partial)
    {
        hints = DeduplicateHints(hints);
        if (string.IsNullOrWhiteSpace(partial))
        {
            return OrderHints(hints);
        }

        return hints
            .Select(hint => new
            {
                Hint = hint,
                Score = GetMatchScore(hint, partial)
            })
            .Where(item => item.Score > 0)
            .OrderBy(item => item.Hint.IsDisabled)
            .ThenBy(item => item.Score)
            .ThenBy(item => item.Hint.SortText, StringComparer.OrdinalIgnoreCase)
            .Select(item => item.Hint)
            .ToList();
    }

    private static IEnumerable<ReflectionScriptHint> DeduplicateHints(IEnumerable<ReflectionScriptHint> hints)
    {
        return hints
            .GroupBy(hint => new
            {
                hint.InsertText,
                hint.DisplayText,
                hint.Description,
                hint.CaretOffset,
                hint.MatchText,
                hint.IsDisabled,
                hint.DisabledMarker
            })
            .Select(group => group.First());
    }

    private static IEnumerable<ReflectionScriptHint> OrderHints(IEnumerable<ReflectionScriptHint> hints)
    {
        return hints
            .OrderBy(hint => hint.IsDisabled)
            .ThenBy(hint => hint.SortText, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private ReflectionScriptCompletionRequest GetCurrentCompletionRequest()
    {
        return this.completionService.GetRequest(this.txtScript.Text, this.txtScript.CaretIndex);
    }

    private void InsertHint(ReflectionScriptHint hint)
    {
        if (hint.IsDisabled)
        {
            ShowEditorMessage("Access denied: " + hint.MatchText);
            return;
        }

        ReflectionScriptCompletionRequest request = GetCurrentCompletionRequest();
        int caret = this.txtScript.CaretIndex;
        int start = request.ReplaceStart;

        this.txtScript.SelectionStart = start;
        this.txtScript.SelectionLength = caret - start;
        this.txtScript.SelectedText = hint.InsertText;
        this.txtScript.CaretIndex = start + (hint.CaretOffset ?? hint.InsertText.Length);
        this.txtScript.Focus();
        if (hint.CaretOffset is not null && TryGetActiveEnumArgumentTypes().Any())
        {
            RefreshHints();
        }
    }

    private void RefreshHostSummary()
    {
        this.blockHost.Text = "Host type: " + FormatTypeName(this.Host.DataType)
            + Environment.NewLine + "Data: " + FormatResult(this.Host.Data)
            + Environment.NewLine + "RecSite: " + ReflectionScriptRecSiteDisplay.FormatHostSummary(this.Host)
            + Environment.NewLine + "Execution mode: " + ReflectionScriptEditorRunService.FormatExecutionMode(this.Host, this.Context)
            + Environment.NewLine + "Budget: " + ReflectionScriptRunDiagnosticsFormatter.FormatExecutionBudget(
                this.editorRunService.ResolveCurrentExecutionBudget(this.Host, this.Context))
            + Environment.NewLine + "ReflectionScript members: " + CountCurrentHostScriptMembers();
        RefreshMemberInfo();
    }

    private void RefreshMemberInfo()
    {
        if (this.blockMemberInfo is null)
        {
            return;
        }

        ReflectionScriptEditableMember member = null;
        if (this.currentTemporaryDraft is not null)
        {
            member = this.currentTemporaryDraft.MemberTemplate;
            this.blockMemberInfo.Text = "Document: " + this.currentTemporaryDraft.Name
                + Environment.NewLine + "Status: temporary; discarded when this editor closes"
                + (member is null ? "" : Environment.NewLine + BuildMemberInformation(member));
        }
        else if (!string.IsNullOrWhiteSpace(this.currentExtensionMemberKey)
            && this.extensionMemberEditorService.TryLoad(this.Host, this.currentExtensionMemberKey, out member, out string errorMessage))
        {
            this.blockMemberInfo.Text = BuildMemberInformation(member);
        }
        else
        {
            this.blockMemberInfo.Text = string.IsNullOrWhiteSpace(this.currentExtensionMemberKey)
                ? "No member is open."
                : "Member information is unavailable.";
        }

        if (this.bttnReclassifyMainFork is not null)
        {
            this.bttnReclassifyMainFork.IsEnabled = member is not null
                && this.currentTemporaryDraft is null
                && ReflectionScriptExtensionMemberIdentity.Parse(
                    DynHost.GetExtensionMemberLocalName(member.ExtensionMemberKey)).IsMainFork;
        }
    }

    private string BuildMemberInformation(ReflectionScriptEditableMember member)
    {
        ReflectionScriptMemberMetadataEditModel metadata = this.extensionMemberEditorService.CreateMetadataModel(this.Host, member);
        string parameters = member.Kind == ReflectionScriptEditableMemberKind.Method
            ? string.Join(Environment.NewLine, (member.Parameters ?? []).Select((parameter, index) =>
                "  " + parameter.Item1 + " : " + FormatTypeName(parameter.Item2)
                + (member.ArgDefaultValues is not null && index < member.ArgDefaultValues.Length
                    ? " = " + ReflectionScriptDynMemberFormatter.FormatDefaultValue(member.ArgDefaultValues[index])
                    : "")))
            : "  (none)";
        return "Signature: " + ScriptMemberListItem.CreateSignature(member)
            + Environment.NewLine + "Extension key: " + (member.ExtensionMemberKey ?? "(new)")
            + Environment.NewLine + "Kind: " + member.Kind
            + Environment.NewLine + "Object type: " + FormatTypeName(member.ObjectType)
            + Environment.NewLine + "Return type: " + FormatTypeName(member.ReturnType)
            + Environment.NewLine + "Identity: " + metadata.IdentityDisplayText
            + Environment.NewLine + metadata.RecSiteDisplayText
            + Environment.NewLine + metadata.RecSiteHistoryDisplayText
            + Environment.NewLine + "Change: " + (string.IsNullOrWhiteSpace(metadata.ChangeKind) ? "none" : metadata.ChangeKind)
            + " (" + metadata.ChangeRatioText + ")"
            + Environment.NewLine + "Parameters:"
            + Environment.NewLine + parameters;
    }

    private static string FormatResult(object value)
    {
        return value is null ? "null" : value.ToString();
    }

    private static string FormatTypeName(Type type)
    {
        return type?.FullName ?? "null";
    }

    private static string FormatHintTypeName(Type type)
    {
        return type?.Name ?? "object";
    }

    private static string FormatParameterTypeHint(Type type)
    {
        return FormatHintTypeName(type) + FormatEnumValueSuffix(type);
    }

    private static string FormatEnumValueSuffix(Type type)
    {
        Type enumType = Nullable.GetUnderlyingType(type) ?? type;
        return enumType?.IsEnum == true
            ? " {" + string.Join(", ", Enum.GetNames(enumType)) + "}"
            : "";
    }

    private static bool IsCompletionFilterKey(Key key)
    {
        return key is >= Key.A and <= Key.Z
            or >= Key.D0 and <= Key.D9
            or >= Key.NumPad0 and <= Key.NumPad9
            or Key.Back
            or Key.Delete;
    }

    private static bool IsTabKey(KeyEventArgs e)
    {
        return e.Key == Key.Tab || e.SystemKey == Key.Tab;
    }

    private static bool IsEnterKey(KeyEventArgs e)
    {
        return e.Key == Key.Enter || e.Key == Key.Return || e.SystemKey == Key.Enter || e.SystemKey == Key.Return;
    }

    private bool IsInTypeCompletion()
    {
        return GetCurrentCompletionRequest().Target == "{";
    }

    private static bool IsCtrlSpaceKey(KeyEventArgs e)
    {
        return (e.Key == Key.Space || e.SystemKey == Key.Space || e.ImeProcessedKey == Key.Space)
            && Keyboard.Modifiers.HasFlag(ModifierKeys.Control);
    }

    private static bool TryResolveTypeLiteral(string text, out Type type)
    {
        type = null;
        if (!text.StartsWith('{') || !text.EndsWith('}') || text.Length < 3)
        {
            return false;
        }

        string typeName = text[1..^1].Trim();
        return ReflectionScriptTypeCatalog.TryResolveTypeName(typeName, out type);
    }

    private bool TryInferExpressionType(string expression, out Type type)
    {
        ReflectionScriptAnalysisResult analysis = this.currentScriptAnalysis
            ?? ReflectionScriptScriptAnalyzer.Default.Analyze(this.txtScript?.Text ?? "");
        ReflectionScriptEditorExpressionTypeContext context = new(
            this.scriptInferredVariableTypes,
            analysis,
            new HashSet<string>(StringComparer.Ordinal));
        return TryInferExpressionType(expression, context, out type);
    }

    private bool TryInferExpressionType(string expression, ReflectionScriptEditorExpressionTypeContext inferenceContext, out Type type)
    {
        type = null;
        expression = expression?.Trim();
        if (string.IsNullOrWhiteSpace(expression))
        {
            return false;
        }

        if (TryInferLiteralType(expression, out type))
        {
            return true;
        }

        if (TryInferCastExpressionType(expression, out type))
        {
            return true;
        }

        if (TryInferConstructorExpressionType(expression, out type))
        {
            return true;
        }

        if (TryInferArrayLiteralExpressionType(expression, inferenceContext, out type))
        {
            return true;
        }

        if (this.editorInferenceService.TryInferLocalFunctionCallType(
            expression,
            inferenceContext,
            TryInferExpressionType,
            out type))
        {
            return true;
        }

        if (TryInferGlobalFunctionCallType(expression, out type))
        {
            return true;
        }

        string[] parts = SplitCompletionPath(expression);
        if (parts.Length == 0)
        {
            return false;
        }

        Type currentType = null;
        DynHost currentHost = null;
        bool isStaticType = false;
        if (!TrySplitIndexedCompletionPart(parts[0], out string rootPart, out string[] rootIndexes))
        {
            rootPart = parts[0];
            rootIndexes = [];
        }

        if (TryResolveTypeLiteral(rootPart, out Type literalType))
        {
            currentType = literalType;
            isStaticType = true;
        }
        else if (rootPart == "this")
        {
            currentType = this.Host.DataType;
            currentHost = this.Host;
        }
        else if (rootPart == "host")
        {
            currentType = typeof(DynHost);
            currentHost = null;
        }
        else if (rootPart == "root")
        {
            currentType = typeof(DynHost);
            currentHost = null;
        }
        else if (rootPart == "results")
        {
            currentType = typeof(ReflectionScriptRunResultClipboard);
        }
        else if (rootPart == "policy")
        {
            currentType = typeof(ReflectionScriptPolicyHelper);
        }
        else if (this.Context.Variables.TryGetValue(rootPart, out object value) && value is not null)
        {
            currentType = value.GetType();
        }
        else if (inferenceContext.InferredTypes.TryGetValue(rootPart, out Type inferredVariableType))
        {
            currentType = inferredVariableType;
        }
        else if (this.editorVariableTypes.TryGetValue(rootPart, out Type declaredVariableType))
        {
            currentType = declaredVariableType;
        }
        else if (TryInferLiteralType(rootPart, out Type rootLiteralType))
        {
            currentType = rootLiteralType;
        }
        else if (TryInferCastExpressionType(rootPart, out Type castType))
        {
            currentType = castType;
        }
        else
        {
            return false;
        }

        if (!TryApplyIndexersToType(currentType, rootIndexes, out currentType))
        {
            return false;
        }

        if (rootIndexes.Length > 0)
        {
            currentHost = null;
            isStaticType = false;
        }

        if (parts.Length == 1)
        {
            type = currentType;
            return type is not null;
        }

        for (int i = 1; i < parts.Length; i++)
        {
            if (!TrySplitIndexedCompletionPart(parts[i], out string basePart, out string[] indexes))
            {
                basePart = parts[i];
                indexes = [];
            }

            string memberName = GetCompletionMemberName(basePart);
            if (string.IsNullOrWhiteSpace(memberName) || currentType is null)
            {
                return false;
            }

            if (isStaticType)
            {
                if (!TryGetStaticMemberType(currentType, memberName, out currentType))
                {
                    return false;
                }

                isStaticType = false;
                currentHost = null;
            }
            else if (currentType == typeof(DynHost) && memberName == "em")
            {
                currentType = typeof(ReflectionScriptExtensionMemberInspector);
                currentHost = null;
            }
            else if (currentType == typeof(DynHost) && memberName == "emReceptor")
            {
                currentType = typeof(ReflectionScriptExtensionMemberReceptor);
                currentHost = null;
            }
            else if (currentType == typeof(DynHost) && memberName == "app")
            {
                currentType = typeof(ReflectionScriptAppLauncher);
                currentHost = null;
            }
            else if (currentType == typeof(DynHost) && memberName == "results")
            {
                currentType = typeof(ReflectionScriptRunResultClipboard);
                currentHost = null;
            }
            else if (currentType == typeof(DynHost) && memberName == "policy")
            {
                currentType = typeof(ReflectionScriptPolicyHelper);
                currentHost = null;
            }
            else if (currentHost is not null && TryGetDynHostDataMemberType(currentHost, memberName, out currentType))
            {
                currentHost = null;
            }
            else if (!TryGetInstanceMemberType(currentType, memberName, out currentType))
            {
                return false;
            }

            if (!TryApplyIndexersToType(currentType, indexes, out currentType))
            {
                return false;
            }

            currentHost = null;
        }

        type = currentType;
        return type is not null;
    }

    private bool TryInferGlobalFunctionCallType(string expression, out Type type)
    {
        type = null;
        expression = expression?.Trim();
        if (string.IsNullOrWhiteSpace(expression) || !expression.EndsWith(')'))
        {
            return false;
        }

        int argsStart = expression.IndexOf('(');
        if (argsStart <= 0
            || FindMatchingCompletionToken(expression, argsStart, '(', ')') != expression.Length - 1)
        {
            return false;
        }

        string functionName = expression[..argsStart].Trim();
        if (!this.Context.GlobalFunctions.TryGetValue(functionName, out ReflectionScriptGlobalFunction function)
            || CountCompletionArguments(expression[(argsStart + 1)..^1]) != function.Parameters.Count
            || function.ReturnType == typeof(void))
        {
            return false;
        }

        type = function.ReturnType;
        return true;
    }

    private bool TryInferArrayLiteralExpressionType(string expression, ReflectionScriptEditorExpressionTypeContext inferenceContext, out Type type)
    {
        type = null;
        expression = expression?.Trim();
        if (string.IsNullOrWhiteSpace(expression) || expression[0] != '[')
        {
            return false;
        }

        int closeIndex = FindMatchingBracket(expression, 0);
        if (closeIndex < 0)
        {
            return false;
        }

        string argsText = expression[1..closeIndex];
        string[] args = SplitCompletionArguments(argsText);
        if (args.Length == 0)
        {
            return false;
        }

        Type elementType = null;
        foreach (string arg in args)
        {
            if (!TryInferExpressionType(arg, inferenceContext, out Type argType) || argType is null)
            {
                return false;
            }

            if (elementType is null)
            {
                elementType = argType;
            }
            else if (elementType != argType)
            {
                return false;
            }
        }

        if (elementType is null)
        {
            return false;
        }

        Type currentType = elementType.MakeArrayType();
        string tail = expression[(closeIndex + 1)..].Trim();
        while (tail.Length > 0)
        {
            if (tail[0] != '[')
            {
                return false;
            }

            int indexClose = FindMatchingBracket(tail, 0);
            if (indexClose < 0)
            {
                return false;
            }

            if (!TryGetIndexerResultType(currentType, CountCompletionArguments(tail[1..indexClose]), out currentType))
            {
                return false;
            }

            tail = tail[(indexClose + 1)..].Trim();
        }

        type = currentType;
        return type is not null;
    }

    private void RefreshScriptInferredVariableTypes()
    {
        this.scriptInferredVariableTypes.Clear();
        if (this.txtScript is null)
        {
            return;
        }

        string source = this.txtScript.Text ?? "";
        int caret = Math.Clamp(this.txtScript.CaretIndex, 0, source.Length);
        if (this.cachedInferenceTypes is not null
            && this.cachedInferenceCaret == caret
            && string.Equals(this.cachedInferenceSource, source, StringComparison.Ordinal))
        {
            foreach ((string name, Type type) in this.cachedInferenceTypes)
            {
                this.scriptInferredVariableTypes[name] = type;
            }

            return;
        }

        ReflectionScriptAnalysisResult analysis = this.currentScriptAnalysis
            ?? ReflectionScriptScriptAnalyzer.Default.Analyze(source);
        Dictionary<string, Type> inferredTypes = this.editorInferenceService.InferVariableTypes(
            source,
            caret,
            analysis,
            TryInferExpressionType);
        this.cachedInferenceSource = source;
        this.cachedInferenceCaret = caret;
        this.cachedInferenceTypes = new Dictionary<string, Type>(inferredTypes, StringComparer.Ordinal);
        foreach ((string name, Type type) in inferredTypes)
        {
            this.scriptInferredVariableTypes[name] = type;
        }
    }

    private void InvalidateInferenceCache()
    {
        this.cachedInferenceSource = null;
        this.cachedInferenceCaret = -1;
        this.cachedInferenceTypes = null;
    }

    private static bool TryInferCastExpressionType(string expression, out Type type)
    {
        type = null;
        expression = expression?.Trim();
        if (string.IsNullOrWhiteSpace(expression)
            || !expression.StartsWith("cast(", StringComparison.Ordinal)
            || !expression.EndsWith(")", StringComparison.Ordinal))
        {
            return false;
        }

        string argsText = expression["cast(".Length..^1];
        string[] args = SplitCompletionArguments(argsText);
        if (args.Length < 2)
        {
            return false;
        }

        return TryResolveTypeLiteral(args[0], out type);
    }

    private static bool TryInferConstructorExpressionType(string expression, out Type type)
    {
        type = null;
        expression = expression?.Trim();
        if (string.IsNullOrWhiteSpace(expression)
            || !expression.StartsWith("new ", StringComparison.Ordinal))
        {
            return false;
        }

        int typeStart = "new ".Length;
        while (typeStart < expression.Length && char.IsWhiteSpace(expression[typeStart]))
        {
            typeStart++;
        }

        if (typeStart >= expression.Length || expression[typeStart] != '{')
        {
            return false;
        }

        int typeEnd = FindMatchingCompletionToken(expression, typeStart, '{', '}');
        if (typeEnd < 0
            || !TryResolveTypeLiteral(expression[typeStart..(typeEnd + 1)], out type))
        {
            type = null;
            return false;
        }

        int argsStart = typeEnd + 1;
        while (argsStart < expression.Length && char.IsWhiteSpace(expression[argsStart]))
        {
            argsStart++;
        }

        if (argsStart >= expression.Length || expression[argsStart] != '(')
        {
            type = null;
            return false;
        }

        int argsEnd = FindMatchingCompletionToken(expression, argsStart, '(', ')');
        if (argsEnd < 0 || !string.IsNullOrWhiteSpace(expression[(argsEnd + 1)..]))
        {
            type = null;
            return false;
        }

        return true;
    }

    private static int FindMatchingCompletionToken(string text, int openIndex, char openToken, char closeToken)
    {
        bool inString = false;
        int level = 0;
        for (int i = openIndex; i < text.Length; i++)
        {
            char c = text[i];
            if (c == '"')
            {
                if (inString && i + 1 < text.Length && text[i + 1] == '"')
                {
                    i++;
                    continue;
                }

                inString = !inString;
                continue;
            }

            if (inString)
            {
                continue;
            }

            if (c == openToken)
            {
                level++;
            }
            else if (c == closeToken)
            {
                level--;
                if (level == 0)
                {
                    return i;
                }
            }
        }

        return -1;
    }

    private static bool TryInferLiteralType(string expression, out Type type)
    {
        type = null;
        if (expression.StartsWith('"') && expression.EndsWith('"') && expression.Length >= 2)
        {
            type = typeof(string);
            return true;
        }

        if (expression is "true" or "false")
        {
            type = typeof(bool);
            return true;
        }

        if (int.TryParse(expression, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out _))
        {
            type = typeof(int);
            return true;
        }

        if (double.TryParse(expression, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out _))
        {
            type = typeof(double);
            return true;
        }

        return false;
    }

    private static bool TryGetDynHostDataMemberType(DynHost host, string memberName, out Type type)
    {
        type = host.MyDataClass.Properties.FirstOrDefault(property => property.Name == memberName)?.ReturnType;
        if (type is not null)
        {
            return true;
        }

        type = host.MyDataClass.Methods.FirstOrDefault(method => method.Name == memberName)?.ReturnType;
        return type is not null;
    }

    private static bool TryGetInstanceMemberType(Type sourceType, string memberName, out Type type)
    {
        if (sourceType is null)
        {
            type = null;
            return false;
        }

        type = sourceType.GetProperty(memberName)?.PropertyType
            ?? sourceType.GetField(memberName)?.FieldType
            ?? sourceType.GetMethods()
                .Where(method => !method.IsSpecialName && method.Name == memberName)
                .OrderBy(method => method.GetParameters().Length)
                .FirstOrDefault()?.ReturnType;
        return type is not null;
    }

    private static bool TryGetStaticMemberType(Type sourceType, string memberName, out Type type)
    {
        if (sourceType is null)
        {
            type = null;
            return false;
        }

        const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static;
        type = sourceType.GetProperty(memberName, flags)?.PropertyType
            ?? sourceType.GetField(memberName, flags)?.FieldType
            ?? sourceType.GetMethods(flags)
                .Where(method => !method.IsSpecialName && method.Name == memberName)
                .OrderBy(method => method.GetParameters().Length)
                .FirstOrDefault()?.ReturnType;
        return type is not null;
    }

    private static string GetCompletionMemberName(string part)
    {
        int openIndex = part.IndexOf('(');
        return (openIndex > 0 ? part[..openIndex] : part).Trim();
    }

    private static bool TrySplitIndexedCompletionPart(string part, out string basePart, out string[] indexes)
    {
        basePart = part;
        indexes = [];
        int firstOpen = FindTopLevelBracket(part, '[');
        if (firstOpen < 0)
        {
            return false;
        }

        basePart = part[..firstOpen].Trim();
        if (basePart.Length == 0)
        {
            return false;
        }

        List<string> result = new();
        int position = firstOpen;
        while (position < part.Length)
        {
            while (position < part.Length && char.IsWhiteSpace(part[position]))
            {
                position++;
            }

            if (position >= part.Length || part[position] != '[')
            {
                return false;
            }

            int close = FindMatchingBracket(part, position);
            if (close < 0)
            {
                return false;
            }

            result.Add(part[(position + 1)..close]);
            position = close + 1;
        }

        indexes = result.ToArray();
        return true;
    }

    private static bool TryApplyIndexersToType(Type sourceType, string[] indexes, out Type type)
    {
        type = sourceType;
        foreach (string index in indexes)
        {
            if (!TryGetIndexerResultType(type, CountCompletionArguments(index), out type))
            {
                return false;
            }
        }

        return true;
    }

    private static bool TryGetIndexerResultType(Type sourceType, int argumentCount, out Type type)
    {
        type = null;
        if (sourceType is null)
        {
            return false;
        }

        if (sourceType == typeof(string) && argumentCount == 1)
        {
            type = typeof(char);
            return true;
        }

        if (sourceType.IsArray && argumentCount == sourceType.GetArrayRank())
        {
            type = sourceType.GetElementType();
            return type is not null;
        }

        if (typeof(System.Collections.IDictionary).IsAssignableFrom(sourceType) && argumentCount == 1)
        {
            type = TryGetGenericInterfaceArgument(sourceType, typeof(IDictionary<,>), 1) ?? typeof(object);
            return true;
        }

        if (typeof(System.Collections.IList).IsAssignableFrom(sourceType) && argumentCount == 1)
        {
            type = TryGetGenericInterfaceArgument(sourceType, typeof(IList<>), 0) ?? typeof(object);
            return true;
        }

        System.Reflection.PropertyInfo indexer = sourceType.GetProperties()
            .Where(property => property.GetIndexParameters().Length == argumentCount)
            .OrderBy(property => property.Name, StringComparer.OrdinalIgnoreCase)
            .FirstOrDefault();
        type = indexer?.PropertyType;
        return type is not null;
    }

    private static Type TryGetGenericInterfaceArgument(Type sourceType, Type genericInterfaceDefinition, int argumentIndex)
    {
        Type match = sourceType.IsGenericType && sourceType.GetGenericTypeDefinition() == genericInterfaceDefinition
            ? sourceType
            : sourceType.GetInterfaces().FirstOrDefault(candidate =>
                candidate.IsGenericType && candidate.GetGenericTypeDefinition() == genericInterfaceDefinition);
        Type[] arguments = match?.GetGenericArguments();
        return arguments is not null && argumentIndex < arguments.Length ? arguments[argumentIndex] : null;
    }

    private static int CountCompletionArguments(string argsText)
    {
        if (string.IsNullOrWhiteSpace(argsText))
        {
            return 0;
        }

        return SplitCompletionArguments(argsText).Length;
    }

    private static string[] SplitCompletionArguments(string argsText)
    {
        List<string> parts = new();
        System.Text.StringBuilder current = new();
        bool inString = false;
        int parenthesisLevel = 0;
        int braceLevel = 0;
        int bracketLevel = 0;

        for (int i = 0; i < argsText.Length; i++)
        {
            char c = argsText[i];
            if (c == '"')
            {
                current.Append(c);
                inString = !inString;
                continue;
            }

            if (!inString)
            {
                if (c == '(')
                {
                    parenthesisLevel++;
                }
                else if (c == ')')
                {
                    parenthesisLevel--;
                }
                else if (c == '{')
                {
                    braceLevel++;
                }
                else if (c == '}')
                {
                    braceLevel--;
                }
                else if (c == '[')
                {
                    bracketLevel++;
                }
                else if (c == ']')
                {
                    bracketLevel--;
                }
                else if (c == ',' && parenthesisLevel == 0 && braceLevel == 0 && bracketLevel == 0)
                {
                    AddPart();
                    continue;
                }
            }

            current.Append(c);
        }

        AddPart();
        return parts.ToArray();

        void AddPart()
        {
            string part = current.ToString().Trim();
            if (part.Length > 0)
            {
                parts.Add(part);
            }

            current.Clear();
        }
    }

    private static int FindTopLevelBracket(string text, char bracket)
    {
        bool inString = false;
        int parenthesisLevel = 0;
        int braceLevel = 0;
        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (c == '"')
            {
                inString = !inString;
                continue;
            }

            if (inString)
            {
                continue;
            }

            if (c == '(')
            {
                parenthesisLevel++;
            }
            else if (c == ')')
            {
                parenthesisLevel--;
            }
            else if (c == '{')
            {
                braceLevel++;
            }
            else if (c == '}')
            {
                braceLevel--;
            }
            else if (c == bracket && parenthesisLevel == 0 && braceLevel == 0)
            {
                return i;
            }
        }

        return -1;
    }

    private static int FindMatchingBracket(string text, int openIndex)
    {
        bool inString = false;
        int level = 0;
        for (int i = openIndex; i < text.Length; i++)
        {
            char c = text[i];
            if (c == '"')
            {
                inString = !inString;
                continue;
            }

            if (inString)
            {
                continue;
            }

            if (c == '[')
            {
                level++;
            }
            else if (c == ']')
            {
                level--;
                if (level == 0)
                {
                    return i;
                }
            }
        }

        return -1;
    }

    private static string[] SplitCompletionPath(string expression)
    {
        List<string> parts = new();
        System.Text.StringBuilder current = new();
        bool inString = false;
        int braceLevel = 0;
        int parenthesisLevel = 0;
        int bracketLevel = 0;

        for (int i = 0; i < expression.Length; i++)
        {
            char c = expression[i];
            if (c == '"')
            {
                current.Append(c);
                inString = !inString;
                continue;
            }

            if (!inString)
            {
                if (c == '{')
                {
                    braceLevel++;
                }
                else if (c == '}')
                {
                    braceLevel--;
                }
                else if (c == '(')
                {
                    parenthesisLevel++;
                }
                else if (c == ')')
                {
                    parenthesisLevel--;
                }
                else if (c == '[')
                {
                    bracketLevel++;
                }
                else if (c == ']')
                {
                    bracketLevel--;
                }
                else if (c == '.' && braceLevel == 0 && parenthesisLevel == 0 && bracketLevel == 0)
                {
                    AddPart();
                    continue;
                }
            }

            current.Append(c);
        }

        AddPart();
        return parts.ToArray();

        void AddPart()
        {
            string part = current.ToString().Trim();
            if (part.Length > 0)
            {
                parts.Add(part);
            }

            current.Clear();
        }
    }

    private static int GetMatchScore(ReflectionScriptHint hint, string partial)
    {
        string cleanCandidate = hint.MatchText;
        if (cleanCandidate.StartsWith('{') && cleanCandidate.EndsWith('}'))
        {
            cleanCandidate = cleanCandidate[1..^1];
            if (!partial.Contains('.'))
            {
                int lastDot = cleanCandidate.LastIndexOf('.');
                if (lastDot >= 0)
                {
                    cleanCandidate = cleanCandidate[(lastDot + 1)..];
                }
            }
        }
        else if (cleanCandidate.EndsWith("()", StringComparison.Ordinal))
        {
            cleanCandidate = cleanCandidate[..^2];
        }

        if (cleanCandidate.Equals(partial, StringComparison.OrdinalIgnoreCase))
        {
            return 1;
        }

        if (cleanCandidate.StartsWith(partial, StringComparison.OrdinalIgnoreCase))
        {
            return 2;
        }

        if (cleanCandidate.Contains(partial, StringComparison.OrdinalIgnoreCase))
        {
            return 3;
        }

        return 0;
    }

    private static bool IsCurrentHostMemberName(string name)
    {
        return !string.IsNullOrWhiteSpace(name)
            && !name.Contains('.')
            && !name.Contains('[')
            && !name.Contains(']');
    }

    private sealed class ScriptMemberListItem
    {
        public ScriptMemberListItem(ReflectionScriptEditableMember member, int collisionIndex = 0)
        {
            this.Key = member.ExtensionMemberKey;
            this.Member = member;
            string signature = CreateSignature(member);
            this.DisplayName = collisionIndex > 0 ? signature + " [" + collisionIndex + "]" : signature;
        }

        public ScriptMemberListItem(TemporaryScriptDraft draft)
        {
            this.Draft = draft;
            this.DisplayName = draft.Name;
        }

        public string Key { get; }

        public ReflectionScriptEditableMember Member { get; }

        public TemporaryScriptDraft Draft { get; }

        public string DisplayName { get; }

        public static string CreateSignature(ReflectionScriptEditableMember member)
        {
            string returnType = FormatHintTypeName(member.ReturnType);
            string localName = string.IsNullOrWhiteSpace(member.ExtensionMemberKey)
                ? member.Name
                : DynHost.GetExtensionMemberLocalName(member.ExtensionMemberKey);
            ReflectionScriptExtensionMemberIdentity identity = ReflectionScriptExtensionMemberIdentity.Parse(
                localName);
            string surfaceName = identity.IsMainFork
                ? identity.RootName
                : identity.MinorKey;
            if (member.Kind == ReflectionScriptEditableMemberKind.Method)
            {
                string parameters = string.Join(", ", (member.Parameters ?? []).Select(parameter =>
                    parameter.Item1 + " : " + FormatHintTypeName(parameter.Item2)));
                return surfaceName + "(" + parameters + ") : " + returnType;
            }

            return surfaceName + " : " + returnType;
        }

        public override string ToString() => this.DisplayName;
    }

    private sealed class TemporaryScriptDraft
    {
        public TemporaryScriptDraft(
            string name,
            string source,
            ReflectionScriptEditableMember memberTemplate = null,
            string saveHostPath = null)
        {
            this.Id = Guid.NewGuid();
            this.Name = name;
            this.Source = source ?? "";
            this.CheckpointSource = this.Source;
            this.MemberTemplate = memberTemplate;
            this.SaveHostPath = string.IsNullOrWhiteSpace(saveHostPath)
                ? DynHost.CurrentHostExtensionPath
                : saveHostPath;
        }

        public Guid Id { get; }

        public string Name { get; }

        public string Source { get; set; }

        public string CheckpointSource { get; set; }

        public int CaretIndex { get; set; }

        public string TestAssignments { get; set; } = "";

        public ReflectionScriptEditableMember MemberTemplate { get; }

        public string SaveHostPath { get; }
    }

    private sealed class ReceptorOfferListItem
    {
        public ReceptorOfferListItem(ReflectionScriptExtensionMemberOffer offer)
        {
            this.OfferId = offer.OfferId;
            this.DisplayText = CreateDisplayText(offer);
        }

        public Guid OfferId { get; }

        public string DisplayText { get; }

        public override string ToString()
        {
            return this.DisplayText;
        }

        private static string CreateDisplayText(ReflectionScriptExtensionMemberOffer offer)
        {
            string received = offer.ReceivedAt.ToLocalTime().ToString("g", System.Globalization.CultureInfo.CurrentCulture);
            string source = string.IsNullOrWhiteSpace(offer.SourceHostTypeName)
                ? string.IsNullOrWhiteSpace(offer.SourceHostId) ? "unknown source" : offer.SourceHostId
                : offer.SourceHostTypeName;
            string note = string.IsNullOrWhiteSpace(offer.Note) ? "" : " | " + offer.Note.Trim();
            string trial = offer.TrialCount > 0
                ? " | trials " + offer.TrialCount + " " + (offer.LastTrialSuccess == true ? "OK" : "Error")
                : "";
            return "[" + offer.Status + "] "
                + offer.MemberCount
                + " EM"
                + (offer.MemberCount == 1 ? "" : "s")
                + " | "
                + received
                + " | "
                + source
                + trial
                + note;
        }
    }

    private sealed class ScriptSourceMemberListItem
    {
        public ScriptSourceMemberListItem(Type declaringType, MemberInfo member, string scriptHash, RecSiteDynAttribute recSite)
        {
            this.DeclaringTypeName = declaringType?.FullName ?? "";
            this.MemberName = member?.Name ?? "";
            this.MemberKind = member?.MemberType.ToString() ?? "";
            this.ScriptHash = scriptHash ?? "";
            this.RecSite = recSite?.RecSite ?? "";
            this.RecSiteText = ReflectionScriptRecSiteDisplay.FormatAttributeSummary(recSite);
            this.Member = member;
            this.DisplayText = this.DeclaringTypeName
                + "."
                + this.MemberName
                + " | "
                + this.MemberKind
                + " | "
                + ShortHash(this.ScriptHash)
                + (string.IsNullOrWhiteSpace(this.RecSite) ? "" : " | rec " + ReflectionScriptRecSiteDisplay.ShortHex(this.RecSite, 8));
        }

        public string DeclaringTypeName { get; }

        public string MemberName { get; }

        public string MemberKind { get; }

        public string ScriptHash { get; }

        public string RecSite { get; }

        public string RecSiteText { get; }

        public string DisplayText { get; }

        public MemberInfo Member { get; }

        public override string ToString()
        {
            return this.DisplayText;
        }

        private static string ShortHash(string hash)
        {
            return string.IsNullOrWhiteSpace(hash)
                ? ""
                : hash[..Math.Min(16, hash.Length)];
        }
    }

    private sealed class EmLibraryScriptListItem
    {
        public string ScriptHash { get; init; } = "";

        public string ScriptFile { get; init; } = "";

        public int SourceLength { get; init; }

        public string CurrentHostMember { get; init; } = "";

        public string PrototypeHash { get; init; } = "";

        public string PackageDirectory { get; init; } = "";

        public string ExtensionMemberKey { get; init; } = "";

        public string LocalName { get; init; } = "";

        public string Kind { get; init; } = "";

        public string Signature { get; init; } = "";

        public string Role { get; init; } = "";

        public string PackageScriptPath { get; init; } = "";

        public bool? WasTranslated { get; init; }

        public bool? UsesRuntimeFallback { get; init; }

        public string SourcePreview { get; init; } = "";

        public string DisplayText => ShortHash(this.ScriptHash)
            + " | "
            + (string.IsNullOrWhiteSpace(this.ExtensionMemberKey) ? "(no EM reference)" : this.ExtensionMemberKey)
            + " | "
            + this.Kind
            + " | "
            + this.Role
            + (string.IsNullOrWhiteSpace(this.CurrentHostMember) ? "" : " | current: " + this.CurrentHostMember);

        public override string ToString()
        {
            return this.DisplayText;
        }

        private static string ShortHash(string hash)
        {
            return string.IsNullOrWhiteSpace(hash)
                ? ""
                : hash[..Math.Min(16, hash.Length)];
        }
    }

    private sealed class ExternalPrototypeTypeListItem
    {
        public ExternalPrototypeTypeListItem(Type type, DynHost host)
        {
            this.Type = type;
            this.FullName = type?.FullName ?? type?.Name ?? "";
            this.BaseTypeName = type?.BaseType?.FullName ?? "";
            ProtoTypeDynAttribute prototype = type?.GetCustomAttribute<ProtoTypeDynAttribute>(inherit: false);
            this.HasPrototypeAttribute = prototype is not null;
            this.PrototypeHostId = prototype?.PrototypeHostId ?? "";
            this.PrototypeDataTypeName = prototype?.PrototypeDataTypeName ?? "";
            Type hostType = host?.DefType;
            this.CanPromote = type is not null
                && (hostType is null || hostType == typeof(object) || hostType.IsAssignableFrom(type));
            this.CompatibilityText = this.CanPromote
                ? "compatible"
                : "not assignable to " + (hostType?.FullName ?? hostType?.Name ?? "host definition type");
        }

        [System.ComponentModel.Browsable(false)]
        public Type Type { get; }

        public string FullName { get; }

        public string BaseTypeName { get; }

        public bool HasPrototypeAttribute { get; }

        public string PrototypeHostId { get; }

        public string PrototypeDataTypeName { get; }

        public bool CanPromote { get; }

        public string CompatibilityText { get; }

        public override string ToString()
        {
            return this.FullName;
        }
    }

    private readonly record struct ScriptSelection(int Start, int Length);
}


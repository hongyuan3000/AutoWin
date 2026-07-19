using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using System.IO;
using System.Windows.Threading;
using WinAutomator.Api;
using WinAutomator.Input;
using WinAutomator.Ocr;
using WinAutomator.Recording;
using WinAutomator.Scripting;
using AutoWin.DynType;
using AutoWin.ReflectionScript;
using AutoWin.Display;

namespace WinAutomator.UI;

public partial class WinAutomatorEditorWindow : Window
{
    private const string KeyboardInputParameter = "KeyboardInput";
    private const string WindowWidthParameter = "WindowWidth";
    private const string WindowHeightParameter = "WindowHeight";
    private const string WindowXParameter = "WindowX";
    private const string WindowYParameter = "WindowY";
    private const string TimeoutMillisecondsParameter = "TimeoutMilliseconds";
    private const string OcrTextParameter = "OcrText";
    private const string DragStartXParameter = "DragStartX";
    private const string DragStartYParameter = "DragStartY";
    private const string DragEndXParameter = "DragEndX";
    private const string DragEndYParameter = "DragEndY";
    private const string DragSpeedParameter = "DragSpeedPixelsPerSecond";
    private const string ImageAssetIdsParameter = "ImageAssetIds";
    private const string ImageAssetNamesParameter = "ImageAssetNames";
    private const string ImageSetIdParameter = "ImageSetId";
    private const string ImageSelectionParameter = "ImageSelection";
    private const string ImageVariantLabelParameter = "ImageVariantLabel";
    private const string ImageRegionXParameter = "ImageRegionX";
    private const string ImageRegionYParameter = "ImageRegionY";
    private const string ImageRegionWidthParameter = "ImageRegionWidth";
    private const string ImageRegionHeightParameter = "ImageRegionHeight";
    private const string OcrRegionModeParameter = "OcrRegionMode";
    private const string OcrRegionXParameter = "OcrRegionX";
    private const string OcrRegionYParameter = "OcrRegionY";
    private const string OcrRegionWidthParameter = "OcrRegionWidth";
    private const string OcrRegionHeightParameter = "OcrRegionHeight";
    private const string OcrMatchModeParameter = "OcrMatchMode";
    private const string OcrClickPointParameter = "OcrClickPoint";
    private const string OcrClickOffsetXParameter = "OcrClickOffsetX";
    private const string OcrClickOffsetYParameter = "OcrClickOffsetY";
    private const string SearchAreaXParameter = "SearchAreaX";
    private const string SearchAreaYParameter = "SearchAreaY";
    private const string SearchAreaWidthParameter = "SearchAreaWidth";
    private const string SearchAreaHeightParameter = "SearchAreaHeight";
    private const string UseSearchAreaParameter = "UseSearchArea";
    private const string ClickImageOffsetXParameter = "ClickImageOffsetX";
    private const string ClickImageOffsetYParameter = "ClickImageOffsetY";
    private const string ImageActionModeParameter = "ImageActionMode";
    private const string WindowActionModeParameter = "WindowActionMode";
    private const string OcrReadTextParameter = "OCR_ReadText";
    private const string OcrReadDiagnosticParameter = "OCR_ReadDiagnostic";
    private const int DefaultDragSpeedPixelsPerSecond = 4000;
    private const int ImageCaptureDelaySeconds = 5;

    private ManualStepRecorder? manualRecorder;
    private ManualRecordingHotkeyHook? hotkeyHook;
    private ManualRecordingMouseWheelHook? mouseWheelHook;
    private ManualRecordingOverlayWindow? overlayWindow;
    private AutomaticRecordingInputHook? automaticInputHook;
    private AutomaticStepRecorder? automaticRecorder;
    private DispatcherTimer? automaticFlushTimer;
    private readonly WindowsManualStepCaptureProvider windowsCaptureProvider = new();
    private List<Guid> insertionSelection = [];
    private Guid? insertionAnchorId;
    private DateTimeOffset? lastAutomaticStepAt;
    private RecordedWinTarget? loadedTarget;
    private bool isLoadingStep;
    private bool isLoadingTarget;
    private readonly AutomatorRegistry? automatorRegistry;
    private Automator? targetAutomator;
    private string? explicitRecordingPath;

    public WinAutomatorEditorWindow()
        : this(new RecordedAutomation(), App.Automators)
    {
    }

    public WinAutomatorEditorWindow(RecordedAutomation recording)
        : this(recording, App.Automators)
    {
    }

    public WinAutomatorEditorWindow(RecordedAutomation recording, AutomatorRegistry? automatorRegistry)
        : this(recording, automatorRegistry, null)
    {
    }

    public WinAutomatorEditorWindow(
        RecordedAutomation recording,
        AutomatorRegistry? automatorRegistry,
        string? recordingPath)
        : this(recording, automatorRegistry, recordingPath, null)
    {
    }

    public WinAutomatorEditorWindow(
        RecordedAutomation recording,
        AutomatorRegistry? automatorRegistry,
        string? recordingPath,
        Automator? automator)
    {
        InitializeComponent();
        this.Recording = recording ?? throw new ArgumentNullException(nameof(recording));
        this.automatorRegistry = automatorRegistry;
        BindRecordingAutomator(automator);
        this.explicitRecordingPath = recordingPath;
        ApplyAppSettingsToEditorDefaults();
        RelaxGeneratedTargetChildMatchers();
        InitializeOptionLists();
        RefreshSteps();
        RefreshTargets();
        UpdateWindowTitle();
    }

    public RecordedAutomation Recording { get; private set; }

    public RecordingEditorSettings EditorSettings { get; } = new();

    public RecordedStep? SelectedStep => this.listSteps.SelectedItem as RecordedStep;

    public RecordedWinTarget? SelectedTarget => this.listTargets.SelectedItem as RecordedWinTarget;

    private void ApplyAppSettingsToEditorDefaults()
    {
        this.EditorSettings.AutoInsertWaitAfterStep = AppSettings.Current.DefaultAutoInsertWaitAfterStep;
        this.EditorSettings.AutoInsertedWaitMilliseconds = AppSettings.Current.DefaultAutoInsertedWaitMilliseconds;
        this.chkAutoInsertWait.IsChecked = this.EditorSettings.AutoInsertWaitAfterStep;
        this.txtAutoWaitMilliseconds.Text = this.EditorSettings.AutoInsertedWaitMilliseconds.ToString();
    }

    private void OpenRecording_Click(object sender, RoutedEventArgs e)
    {
        Directory.CreateDirectory(RecordingPersistenceStore.TempRecordingDirectory);
        Microsoft.Win32.OpenFileDialog dialog = new()
        {
            Title = "Open WinAutomator Recording",
            Filter = "WinAutomator Recording (*.winrec.json)|*.winrec.json|JSON files (*.json)|*.json|All files (*.*)|*.*",
            InitialDirectory = RecordingPersistenceStore.TempRecordingDirectory,
            CheckFileExists = true
        };
        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        try
        {
            SaveRecentSnapshotIfNeeded();
            StopRecording("");
            this.Recording = RecordingPersistenceStore.Load(dialog.FileName);
            BindRecordingAutomator(null);
            this.explicitRecordingPath = dialog.FileName;
            this.loadedTarget = null;
            RelaxGeneratedTargetChildMatchers();
            RefreshSteps();
            RefreshTargets();
            this.listSteps.SelectedItem = this.Recording.Steps.FirstOrDefault();
            UpdateWindowTitle();
            this.txtStatus.Text = "Loaded recording " + this.Recording.Name + ".";
        }
        catch (Exception ex)
        {
            AutoWin.AW.PromptChoice("Could not open recording: " + ex.Message, "OK");
        }
    }

    private void SaveRecording_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            string recentPath = RecordingPersistenceStore.SaveRecent(
                this.Recording,
                AppSettings.Current.RecorderMaximumRecentRecordings);
            if (!string.IsNullOrWhiteSpace(this.explicitRecordingPath))
            {
                RecordingPersistenceStore.Save(this.Recording, this.explicitRecordingPath);
            }

            this.txtStatus.Text = "Recording saved to "
                + (this.explicitRecordingPath ?? recentPath)
                + ".";
        }
        catch (Exception ex)
        {
            AutoWin.AW.PromptChoice("Could not save recording: " + ex.Message, "OK");
        }
    }

    private void SaveRecordingAs_Click(object sender, RoutedEventArgs e)
    {
        Directory.CreateDirectory(RecordingPersistenceStore.TempRecordingDirectory);
        Microsoft.Win32.SaveFileDialog dialog = new()
        {
            Title = "Save WinAutomator Recording",
            Filter = "WinAutomator Recording (*.winrec.json)|*.winrec.json|JSON files (*.json)|*.json",
            InitialDirectory = RecordingPersistenceStore.TempRecordingDirectory,
            FileName = this.Recording.Name + RecordingPersistenceStore.FileExtension,
            AddExtension = true,
            OverwritePrompt = true
        };
        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        try
        {
            this.Recording.Name = RecordingPersistenceStore.GetRecordingNameFromPath(dialog.FileName);
            this.explicitRecordingPath = dialog.FileName;
            RecordingPersistenceStore.Save(this.Recording, dialog.FileName);
            RecordingPersistenceStore.SaveRecent(
                this.Recording,
                AppSettings.Current.RecorderMaximumRecentRecordings);
            UpdateWindowTitle();
            this.txtStatus.Text = "Recording saved as " + this.Recording.Name + ".";
        }
        catch (Exception ex)
        {
            AutoWin.AW.PromptChoice("Could not save recording: " + ex.Message, "OK");
        }
    }

    private void UpdateWindowTitle()
    {
        this.Title = "WinAutomator Recorder - " + this.Recording.Name
            + (this.targetAutomator is null ? "" : " [" + this.targetAutomator.Name + "]");
    }

    private void BindRecordingAutomator(Automator? preferred)
    {
        this.targetAutomator = preferred
            ?? (this.Recording.AutomatorId is Guid id
                ? this.automatorRegistry?.Automators.FirstOrDefault(item => item.Id == id)
                : null)
            ?? (!string.IsNullOrWhiteSpace(this.Recording.AutomatorName)
                ? this.automatorRegistry?.Find(this.Recording.AutomatorName)
                : null)
            ?? this.targetAutomator;
        if (this.targetAutomator is not null)
        {
            this.Recording.AutomatorId = this.targetAutomator.Id;
            this.Recording.AutomatorName = this.targetAutomator.Name;
        }
    }

    private void RelaxGeneratedTargetChildMatchers()
    {
        foreach (RecordedWinTarget target in this.Recording.WinTargets.Where(target => !target.IsUserNamed))
        {
            target.Selector.ChildWindowClassNameMatchMode = TextMatchMode.Ignore;
            target.Selector.ChildWindowTitleMatchMode = TextMatchMode.Ignore;
        }
    }

    private void InitializeOptionLists()
    {
        Array textMatchModes = Enum.GetValues(typeof(TextMatchMode));
        this.comboAction.ItemsSource = Enum.GetValues(typeof(ManualRecordingAction));
        this.comboCoordinateMode.ItemsSource = Enum.GetValues(typeof(CoordinateMode));
        this.comboProcessMatch.ItemsSource = textMatchModes;
        this.comboTopClassMatch.ItemsSource = textMatchModes;
        this.comboTopTitleMatch.ItemsSource = textMatchModes;
        this.comboChildClassMatch.ItemsSource = textMatchModes;
        this.comboChildTextMatch.ItemsSource = textMatchModes;
        this.comboOcrMatch.ItemsSource = textMatchModes;
        this.comboOcrRegion.ItemsSource = Enum.GetValues(typeof(OcrRegionMode));
        this.comboOcrClickPoint.ItemsSource = Enum.GetValues(typeof(OcrClickPoint));
        this.comboImageActionMode.ItemsSource = Enum.GetValues(typeof(ImageActionMode));
        this.comboWindowActionMode.ItemsSource = Enum.GetValues(typeof(WindowActionMode));
        this.comboCaptureMode.ItemsSource = Enum.GetValues(typeof(RecordingCaptureMode));
        this.comboCaptureMode.SelectedItem = RecordingCaptureMode.Manual;
        this.comboInsertMode.ItemsSource = Enum.GetValues(typeof(RecordingInsertMode));
        this.comboInsertMode.SelectedItem = RecordingInsertMode.Append;
    }

    private void RefreshSteps()
    {
        foreach (RecordedStep step in this.Recording.Steps)
        {
            step.DisplayTargetName = GetStepTarget(step)?.Name ?? "";
            step.DisplayActionName = GetDetailedActionName(step);
        }

        this.listSteps.ItemsSource = null;
        this.listSteps.ItemsSource = this.Recording.Steps;
        this.txtStatus.Text = this.Recording.Steps.Count == 0
            ? "No recorded steps."
            : this.Recording.Steps.Count + " step(s).";
    }

    private void RefreshTargets()
    {
        object? selected = this.listTargets.SelectedItem;
        this.listTargets.ItemsSource = null;
        this.listTargets.ItemsSource = this.Recording.WinTargets;
        this.comboStepTarget.ItemsSource = null;
        this.comboStepTarget.ItemsSource = this.Recording.WinTargets;
        if (selected is RecordedWinTarget target && this.Recording.WinTargets.Contains(target))
        {
            this.listTargets.SelectedItem = target;
        }
    }

    private void ListSteps_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        LoadSelectedStep();
    }

    private void ListTargets_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (this.SelectedTarget is RecordedWinTarget target)
        {
            LoadTarget(target);
        }
    }

    private void ComboStepTarget_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (this.isLoadingStep || this.SelectedStep is not RecordedStep step || this.comboStepTarget.SelectedItem is not RecordedWinTarget target)
        {
            return;
        }

        step.TargetId = target.Id;
        this.listTargets.SelectedItem = target;
        LoadTarget(target);
    }

    private void TargetNameChanged(object sender, TextChangedEventArgs e)
    {
        if (this.isLoadingTarget || this.loadedTarget is not RecordedWinTarget target)
        {
            return;
        }

        target.Name = WinTargetNameSuggester.ToIdentifier(this.txtTargetName.Text);
        target.IsUserNamed = true;
        RefreshTargets();
        this.listTargets.SelectedItem = target;
        this.comboStepTarget.SelectedItem = target;
    }

    private void TargetSelectorChanged(object sender, EventArgs e)
    {
        if (this.isLoadingTarget || this.loadedTarget is not RecordedWinTarget target)
        {
            return;
        }

        target.Selector.ProcessName = EmptyToNull(this.txtProcessName.Text);
        target.Selector.ProcessNameMatchMode = GetSelected(this.comboProcessMatch, TextMatchMode.Exact);
        target.Selector.TopWindowClassName = EmptyToNull(this.txtTopClass.Text);
        target.Selector.TopWindowClassNameMatchMode = GetSelected(this.comboTopClassMatch, TextMatchMode.Exact);
        target.Selector.TopWindowTitle = EmptyToNull(this.txtTopTitle.Text);
        target.Selector.TopWindowTitleMatchMode = GetSelected(this.comboTopTitleMatch, TextMatchMode.Exact);
        target.Selector.ChildWindowClassName = EmptyToNull(this.txtChildClass.Text);
        target.Selector.ChildWindowClassNameMatchMode = GetSelected(this.comboChildClassMatch, TextMatchMode.Ignore);
        target.Selector.ChildWindowTitle = EmptyToNull(this.txtChildText.Text);
        target.Selector.ChildWindowTitleMatchMode = GetSelected(this.comboChildTextMatch, TextMatchMode.Ignore);
        target.IsUserNamed = true;
    }

    private static string? EmptyToNull(string text)
    {
        return string.IsNullOrWhiteSpace(text) ? null : text.Trim();
    }

    private static T GetSelected<T>(System.Windows.Controls.ComboBox comboBox, T fallback)
    {
        return comboBox.SelectedItem is T value ? value : fallback;
    }

    private void ActivateTargetChanged(object sender, RoutedEventArgs e)
    {
        if (this.isLoadingStep || this.SelectedStep is not RecordedStep step)
        {
            return;
        }

        step.Parameters[StepActivationPolicy.ActivateTargetBeforeRunParameter] = this.chkActivateTarget.IsChecked.GetValueOrDefault().ToString();
    }

    private void NewTarget_Click(object sender, RoutedEventArgs e)
    {
        RecordedWinTarget target = new()
        {
            Name = WinTargetNameSuggester.SuggestForTarget(this.SelectedStep?.Context ?? new RecordedStepContext(), this.Recording.WinTargets),
            Selector = this.SelectedStep is null ? new WindowSelector() : WindowSelector.FromContextForTarget(this.SelectedStep.Context),
            LastKnownBounds = this.SelectedStep?.Context.TopWindow?.Bounds
        };
        if (this.SelectedStep is not null)
        {
            UpdateTargetRuntimeIdentity(target, this.SelectedStep.Context);
        }

        this.Recording.WinTargets.Add(target);
        RefreshTargets();
        this.listTargets.SelectedItem = target;
        if (this.SelectedStep is not null)
        {
            this.SelectedStep.TargetId = target.Id;
            this.comboStepTarget.SelectedItem = target;
        }
    }

    private void PromoteTarget_Click(object sender, RoutedEventArgs e)
    {
        if (this.SelectedStep is null)
        {
            this.txtStatus.Text = "Select a step to promote.";
            return;
        }

        RecordedWinTarget target = new()
        {
            Name = WinTargetNameSuggester.SuggestForTarget(this.SelectedStep.Context, this.Recording.WinTargets),
            Selector = WindowSelector.FromContextForTarget(this.SelectedStep.Context),
            LastKnownBounds = this.SelectedStep.Context.TopWindow?.Bounds
        };
        UpdateTargetRuntimeIdentity(target, this.SelectedStep.Context);
        target.SourceStepIds.Add(this.SelectedStep.Id);
        this.Recording.WinTargets.Add(target);
        this.SelectedStep.TargetId = target.Id;
        RefreshTargets();
        this.listTargets.SelectedItem = target;
        this.comboStepTarget.SelectedItem = target;
    }

    private void LoadTarget(RecordedWinTarget? target)
    {
        this.isLoadingTarget = true;
        this.loadedTarget = target;
        if (target is null)
        {
            this.txtTargetName.Text = "";
            this.txtProcessName.Text = "";
            this.txtTopClass.Text = "";
            this.txtTopTitle.Text = "";
            this.txtChildClass.Text = "";
            this.txtChildText.Text = "";
            this.isLoadingTarget = false;
            return;
        }

        WindowSelector selector = target.Selector;
        this.txtTargetName.Text = target.Name;
        this.txtProcessName.Text = selector.ProcessName ?? "";
        this.comboProcessMatch.SelectedItem = selector.ProcessNameMatchMode;
        this.txtTopClass.Text = selector.TopWindowClassName ?? "";
        this.comboTopClassMatch.SelectedItem = selector.TopWindowClassNameMatchMode;
        this.txtTopTitle.Text = selector.TopWindowTitle ?? "";
        this.comboTopTitleMatch.SelectedItem = selector.TopWindowTitleMatchMode;
        this.txtChildClass.Text = selector.ChildWindowClassName ?? "";
        this.comboChildClassMatch.SelectedItem = selector.ChildWindowClassNameMatchMode;
        this.txtChildText.Text = selector.ChildWindowTitle ?? "";
        this.comboChildTextMatch.SelectedItem = selector.ChildWindowTitleMatchMode;
        this.isLoadingTarget = false;
    }

    private void LoadSelectedStep()
    {
        RecordedStep? step = this.SelectedStep;
        if (step is null)
        {
            return;
        }

        this.isLoadingStep = true;
        this.comboAction.SelectedItem = step.Action;
        this.comboCoordinateMode.SelectedItem = step.CoordinateMode;
        RecordedWinTarget? target = GetStepTarget(step);
        this.comboStepTarget.SelectedItem = target;
        this.listTargets.SelectedItem = target;
        this.chkActivateTarget.IsChecked = GetActivateTarget(step);
        this.txtActionNotes.Text = step.Notes ?? "";
        this.txtKeyboardInput.Text = GetParameter(step, KeyboardInputParameter);
        this.txtWindowWidth.Text = GetParameter(step, WindowWidthParameter, step.Context.TopWindow?.Bounds.Width);
        this.txtWindowHeight.Text = GetParameter(step, WindowHeightParameter, step.Context.TopWindow?.Bounds.Height);
        this.txtWindowX.Text = GetParameter(step, WindowXParameter, step.Context.TopWindow?.Bounds.X);
        this.txtWindowY.Text = GetParameter(step, WindowYParameter, step.Context.TopWindow?.Bounds.Y);
        this.txtTimeoutMilliseconds.Text = GetParameter(step, TimeoutMillisecondsParameter);
        this.txtOcrText.Text = GetParameter(step, OcrTextParameter);
        this.comboOcrRegion.SelectedItem = TryGetOcrRegionMode(step);
        this.comboOcrMatch.SelectedItem = TryGetOcrMatchMode(step);
        this.comboOcrClickPoint.SelectedItem = TryGetOcrClickPoint(step);
        this.txtOcrClickOffsetX.Text = GetParameter(step, OcrClickOffsetXParameter, 0);
        this.txtOcrClickOffsetY.Text = GetParameter(step, OcrClickOffsetYParameter, 0);
        this.txtOcrRegionX.Text = GetParameter(step, OcrRegionXParameter);
        this.txtOcrRegionY.Text = GetParameter(step, OcrRegionYParameter);
        this.txtOcrRegionWidth.Text = GetParameter(step, OcrRegionWidthParameter);
        this.txtOcrRegionHeight.Text = GetParameter(step, OcrRegionHeightParameter);
        this.txtOcrReadResult.Text = GetParameter(step, OcrReadTextParameter);
        if (string.IsNullOrWhiteSpace(this.txtOcrReadResult.Text))
        {
            this.txtOcrReadResult.Text = GetParameter(step, OcrReadDiagnosticParameter);
        }
        FillDragFields(step, useStoredValues: true);
        RefreshImageSelectionOptions(step);
        this.comboImageActionMode.SelectedItem = TryGetImageActionMode(step);
        this.comboWindowActionMode.SelectedItem = TryGetWindowActionMode(step);
        this.txtImageNames.Text = GetParameter(step, ImageAssetNamesParameter);
        this.txtClickImageOffsetX.Text = GetParameter(step, ClickImageOffsetXParameter);
        this.txtClickImageOffsetY.Text = GetParameter(step, ClickImageOffsetYParameter);
        this.txtSearchAreaX.Text = GetParameter(step, SearchAreaXParameter);
        this.txtSearchAreaY.Text = GetParameter(step, SearchAreaYParameter);
        this.txtSearchAreaWidth.Text = GetParameter(step, SearchAreaWidthParameter);
        this.txtSearchAreaHeight.Text = GetParameter(step, SearchAreaHeightParameter);
        this.chkUseSearchArea.IsChecked = GetBoolParameter(step, UseSearchAreaParameter, false);
        LoadTarget(target);
        this.txtCoordinateSummary.Text = FormatCoordinateSummary(step.Context, step.EndContext);
        this.txtScriptPreview.Text = "// Script preview will be generated from the selected recording.";
        RefreshStepImages(step);
        UpdateActionSpecificVisibility(step.Action);
        this.isLoadingStep = false;
    }

    private void RefreshStepImages(RecordedStep step)
    {
        List<StepImageDisplayItem> items = GetStepImageAssets(step)
            .Select(asset => new StepImageDisplayItem(
                CreateBitmapImage(asset.Bytes),
                asset.Name
                + Environment.NewLine
                + asset.Role
                + "  "
                + asset.Width
                + "x"
                + asset.Height
                + "  region="
                + FormatRegion(asset.SourceTopWindowRegion)))
            .ToList();
        this.listStepImages.ItemsSource = items.Count == 0
            ? [new StepImageDisplayItem(null, "No captured images for this step.")]
            : items;
        this.btnCaptureMoreImage.IsEnabled = GetStepImageSet(step)?.Variants.Count > 0;
    }

    private async void CaptureMoreImage_Click(object sender, RoutedEventArgs e)
    {
        if (this.SelectedStep is not RecordedStep step || GetStepImageSet(step) is not RecordedImageSet imageSet)
        {
            this.txtStatus.Text = "Select a step with captured images first.";
            return;
        }

        RecordedImageAsset? reference = imageSet.Variants
            .Select(variant => this.Recording.FindImageAsset(variant.AssetId))
            .FirstOrDefault(asset => asset?.SourceTopWindowRegion is not null);
        if (reference?.SourceTopWindowRegion is not AutomationRect topRegion
            || topRegion.Width <= 0
            || topRegion.Height <= 0)
        {
            this.txtStatus.Text = "The selected image set has no reusable top-window-relative region.";
            return;
        }

        string defaultLabel = CreateUniqueVariantLabel(imageSet, "Variant" + (imageSet.Variants.Count + 1));
        string? requestedLabel = AutoWin.AW.PromptText(
            "New image variant label",
            defaultLabel,
            "Examples: Normal, Hovered, Selected, SelectedHovered",
            multipleLine: false);
        if (requestedLabel is null)
        {
            return;
        }

        string label = CreateUniqueVariantLabel(imageSet, requestedLabel);
        WindowContextCaptureCountdownWindow? countdown = null;
        string status;
        this.btnCaptureMoreImage.IsEnabled = false;
        this.Hide();
        try
        {
            countdown = new WindowContextCaptureCountdownWindow(
                "Capture image variant",
                "Arrange the target for '" + label + "'.");
            countdown.Show();
            for (int remaining = ImageCaptureDelaySeconds; remaining >= 1; remaining--)
            {
                countdown.SetSecondsRemaining(remaining);
                await Task.Delay(1000);
            }

            countdown.Close();
            countdown = null;
            await Task.Delay(150);

            if (!TryResolveStepTargetWindow(step, out RecordedWindowSnapshot topWindow, out _, out string message))
            {
                status = "Could not capture another image: " + message;
            }
            else
            {
                AutomationRect screenRegion = new(
                    topWindow.Bounds.X + topRegion.X,
                    topWindow.Bounds.Y + topRegion.Y,
                    topRegion.Width,
                    topRegion.Height);
                byte[] bytes = ScreenCaptureService.CapturePng(screenRegion);
                RecordedImageAsset? duplicate = imageSet.Variants
                    .Select(variant => this.Recording.FindImageAsset(variant.AssetId))
                    .FirstOrDefault(asset => asset?.Bytes.SequenceEqual(bytes) == true);
                if (duplicate is not null)
                {
                    status = "The captured pixels match existing variant '" + duplicate.Role + "'; no image was added.";
                }
                else
                {
                    RecordedImageAsset asset = CreateImageAsset(step, label, bytes, screenRegion, topRegion);
                    this.Recording.ImageAssets.Add(asset);
                    imageSet.Variants.Add(new RecordedImageVariant { Label = label, AssetId = asset.Id });
                    if (string.IsNullOrWhiteSpace(imageSet.PreferredLabel))
                    {
                        imageSet.PreferredLabel = label;
                    }

                    RefreshImageSetReferences(imageSet);
                    status = "Captured '" + label + "' after five seconds. "
                        + imageSet.Name + " now has " + imageSet.Variants.Count + " variants.";
                }
            }
        }
        catch (Exception ex)
        {
            status = "Could not capture another image: " + ex.Message;
        }
        finally
        {
            countdown?.Close();
            this.Show();
            this.Activate();
        }

        RefreshStepImages(step);
        this.isLoadingStep = true;
        RefreshImageSelectionOptions(step);
        this.isLoadingStep = false;
        this.txtStatus.Text = status;
    }

    private void RefreshImageSetReferences(RecordedImageSet imageSet)
    {
        foreach (RecordedStep step in this.Recording.Steps.Where(candidate =>
                     candidate.Parameters.TryGetValue(ImageSetIdParameter, out string? idText)
                     && Guid.TryParse(idText, out Guid id)
                     && id == imageSet.Id))
        {
            AttachImageSet(step, imageSet);
        }
    }

    private static string CreateUniqueVariantLabel(RecordedImageSet imageSet, string requestedLabel)
    {
        string root = string.IsNullOrWhiteSpace(requestedLabel) ? "Variant" + (imageSet.Variants.Count + 1) : requestedLabel.Trim();
        string candidate = root;
        int suffix = 2;
        while (imageSet.Variants.Any(variant => string.Equals(variant.Label, candidate, StringComparison.OrdinalIgnoreCase)))
        {
            candidate = root + suffix++;
        }

        return candidate;
    }

    private RecordedImageSet? GetStepImageSet(RecordedStep step)
    {
        return step.Parameters.TryGetValue(ImageSetIdParameter, out string? setIdText)
            && Guid.TryParse(setIdText, out Guid setId)
            ? this.Recording.FindImageSet(setId)
            : null;
    }

    private static BitmapImage? CreateBitmapImage(byte[] bytes)
    {
        if (bytes.Length == 0)
        {
            return null;
        }

        using MemoryStream stream = new(bytes);
        BitmapImage image = new();
        image.BeginInit();
        image.CacheOption = BitmapCacheOption.OnLoad;
        image.StreamSource = stream;
        image.EndInit();
        image.Freeze();
        return image;
    }

    private IEnumerable<RecordedImageAsset> GetStepImageAssets(RecordedStep step)
    {
        if (step.Parameters.TryGetValue(ImageSetIdParameter, out string? setIdText)
            && Guid.TryParse(setIdText, out Guid setId)
            && this.Recording.FindImageSet(setId) is RecordedImageSet imageSet)
        {
            return imageSet.Variants
                .Select(variant => this.Recording.FindImageAsset(variant.AssetId))
                .Where(asset => asset is not null)
                .Cast<RecordedImageAsset>();
        }

        if (!step.Parameters.TryGetValue(ImageAssetIdsParameter, out string? idsText))
        {
            return [];
        }

        return idsText.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(text => Guid.TryParse(text, out Guid id) ? this.Recording.FindImageAsset(id) : null)
            .Where(asset => asset is not null)
            .Cast<RecordedImageAsset>();
    }

    private static string FormatRegion(AutomationRect? region)
    {
        return region is null
            ? "n/a"
            : region.Value.X + "," + region.Value.Y + "," + region.Value.Width + "," + region.Value.Height;
    }

    private RecordedWinTarget? GetStepTarget(RecordedStep step)
    {
        return step.TargetId is Guid targetId
            ? this.Recording.WinTargets.FirstOrDefault(target => target.Id == targetId)
            : null;
    }

    private bool TryResolveStepTargetWindow(
        RecordedStep step,
        out RecordedWindowSnapshot topWindow,
        out RecordedWindowSnapshot? childWindow,
        out string message)
    {
        RecordedWinTarget? target = GetStepTarget(step);
        bool resolved = target is not null
            ? RuntimeWindowResolver.TryFind(target, out topWindow, out childWindow)
            : RuntimeWindowResolver.TryFind(step.TargetWindow, out topWindow, out childWindow);

        if (!resolved)
        {
            topWindow = null!;
            childWindow = null;
            message = target is null
                ? "No matching window for step selector."
                : "No matching window for target '" + target.Name + "'.";
            return false;
        }

        if (target is not null)
        {
            target.LastKnownTopWindowHandle = topWindow.HandleValue;
            target.LastKnownProcessId = topWindow.ProcessId;
            target.LastKnownBounds = topWindow.Bounds;
        }

        if (CoordinateModeGeometry.IsChildWindow(step.CoordinateMode)
            && step.Context.ChildWindow is RecordedWindowSnapshot recordedChild
            && recordedChild.HandleValue != topWindow.HandleValue)
        {
            RecorderCaptureRules.GetChildClassMatch(
                recordedChild.ClassName,
                out string? childClassName,
                out TextMatchMode childClassMode);
            if (!RuntimeWindowResolver.TryFindChild(
                topWindow.HandleValue,
                childClassName,
                recordedChild.Title,
                childClassMode,
                string.IsNullOrWhiteSpace(recordedChild.Title) ? TextMatchMode.Ignore : TextMatchMode.Exact,
                out RecordedWindowSnapshot resolvedChild))
            {
                childWindow = null;
                message = "Could not resolve recorded child window for " + step.Action + ".";
                return false;
            }

            childWindow = resolvedChild;
        }

        message = "";
        return true;
    }

    private static bool GetActivateTarget(RecordedStep step)
    {
        return !step.Parameters.TryGetValue(StepActivationPolicy.ActivateTargetBeforeRunParameter, out string? value)
            ? StepActivationPolicy.ShouldActivateByDefault(step.Action)
            : bool.TryParse(value, out bool parsed) && parsed;
    }

    private static string FormatCoordinateSummary(RecordedStepContext context, RecordedStepContext? endContext = null)
    {
        string summary = "Screen: " + FormatPoint(context.MouseScreenPoint)
            + Environment.NewLine
            + "Top window: " + FormatNullablePoint(context.MouseTopWindowPoint)
            + Environment.NewLine
            + "Child window: " + FormatNullablePoint(context.MouseChildWindowPoint);
        if (endContext is not null)
        {
            summary += Environment.NewLine
                + "End screen: " + FormatPoint(endContext.MouseScreenPoint)
                + Environment.NewLine
                + "End top window: " + FormatNullablePoint(endContext.MouseTopWindowPoint)
                + Environment.NewLine
                + "End child window: " + FormatNullablePoint(endContext.MouseChildWindowPoint);
        }

        return summary;
    }

    private static string FormatPoint(AutomationPoint point)
    {
        return point.X + ", " + point.Y;
    }

    private static string FormatNullablePoint(AutomationPoint? point)
    {
        return point is null ? "n/a" : FormatPoint(point.Value);
    }

    private void RecordToggle_Click(object sender, RoutedEventArgs e)
    {
        if (this.hotkeyHook?.IsInstalled == true || this.automaticInputHook?.IsInstalled == true)
        {
            StopRecording("Recording stopped.");
            return;
        }

        BeginTimelineInsertion();
        if (this.comboCaptureMode.SelectedItem is RecordingCaptureMode.Automatic)
        {
            StartAutomaticRecording();
        }
        else
        {
            StartManualRecording();
        }
    }

    private void StartManualRecording()
    {
        if (this.hotkeyHook?.IsInstalled == true)
        {
            this.txtStatus.Text = "Recording is already active.";
            return;
        }

        this.manualRecorder = new ManualStepRecorder(this.windowsCaptureProvider, this.Recording);
        this.hotkeyHook = new ManualRecordingHotkeyHook();
        this.hotkeyHook.EnableShiftActions = this.chkCaptureShift.IsChecked.GetValueOrDefault();
        this.hotkeyHook.CaptureOrCommitRequested += HotkeyHook_CaptureOrCommitRequested;
        this.hotkeyHook.NextActionRequested += HotkeyHook_NextActionRequested;
        this.hotkeyHook.PreviousActionRequested += HotkeyHook_PreviousActionRequested;
        this.hotkeyHook.Install();

        if (this.chkCaptureWheel.IsChecked.GetValueOrDefault())
        {
            this.mouseWheelHook = new ManualRecordingMouseWheelHook();
            this.mouseWheelHook.WheelDownRequested += MouseWheelHook_WheelDownRequested;
            this.mouseWheelHook.WheelUpRequested += MouseWheelHook_WheelUpRequested;
            this.mouseWheelHook.Install();
        }

        this.overlayWindow = new ManualRecordingOverlayWindow
        {
            Owner = this
        };
        this.overlayWindow.SetActionChoices(this.manualRecorder.ActionCycle);
        this.overlayWindow.Show();
        this.txtStatus.Text = "Recording active. CapsLock captures/commits. Mouse wheel or LeftShift cycles actions. RightShift cycles backward.";
        this.btnRecordToggle.Content = "Stop";
    }

    private void StartAutomaticRecording()
    {
        if (this.automaticInputHook?.IsInstalled == true)
        {
            this.txtStatus.Text = "Automatic recording is already active.";
            return;
        }

        AppSettings settings = AppSettings.Current;
        this.lastAutomaticStepAt = null;
        this.automaticRecorder = new AutomaticStepRecorder(
            keyboard => keyboard
                ? this.windowsCaptureProvider.CaptureForegroundStepContext()
                : this.windowsCaptureProvider.CaptureStepContext(),
            PublishAutomaticStep,
            TimeSpan.FromMilliseconds(Math.Max(100, settings.AutomaticRecordingKeyboardGroupingMilliseconds)),
            dragThresholdPixels: Math.Max(1, settings.AutomaticRecordingDragThresholdPixels));
        this.automaticInputHook = new AutomaticRecordingInputHook();
        this.automaticInputHook.MouseInput += AutomaticInputHook_MouseInput;
        this.automaticInputHook.KeyboardInput += AutomaticInputHook_KeyboardInput;
        this.automaticInputHook.Install();

        this.automaticFlushTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
        this.automaticFlushTimer.Tick += AutomaticFlushTimer_Tick;
        this.automaticFlushTimer.Start();
        this.btnRecordToggle.Content = "Stop";
        this.txtStatus.Text = "Automatic recording active. Use other applications normally, then click Stop.";
    }

    private void AutomaticInputHook_MouseInput(AutomaticMouseInput input)
    {
        Dispatcher.BeginInvoke((Action)(() => this.automaticRecorder?.HandleMouse(input)));
    }

    private void AutomaticInputHook_KeyboardInput(AutomaticKeyboardInput input)
    {
        Dispatcher.BeginInvoke((Action)(() => this.automaticRecorder?.HandleKeyboard(input)));
    }

    private void AutomaticFlushTimer_Tick(object? sender, EventArgs e)
    {
        this.automaticRecorder?.FlushExpired(DateTimeOffset.Now);
    }

    private void PublishAutomaticStep(RecordedStep step)
    {
        if (step.Context.TopWindow?.ProcessId == Environment.ProcessId)
        {
            this.lastAutomaticStepAt = null;
            return;
        }

        List<RecordedStep> additions = [];
        if (AppSettings.Current.AutomaticRecordingRecordTiming
            && this.lastAutomaticStepAt is DateTimeOffset previous)
        {
            int delay = (int)Math.Round(((step.CaptureStartedAt ?? step.Context.CapturedAt) - previous).TotalMilliseconds);
            if (delay >= Math.Max(0, AppSettings.Current.AutomaticRecordingWaitThresholdMilliseconds))
            {
                RecordedStep wait = new()
                {
                    Action = ManualRecordingAction.Wait,
                    Context = step.Context,
                    Origin = RecordingStepOrigin.Generated,
                    Notes = "Inferred from automatic recording timing."
                };
                wait.Parameters[TimeoutMillisecondsParameter] = delay.ToString();
                additions.Add(wait);
            }
        }

        AssignTargetAndDefaults(step);
        additions.Add(step);
        InsertCapturedSteps(additions);
        this.lastAutomaticStepAt = step.CaptureCompletedAt ?? step.Context.CapturedAt;
        RefreshSteps();
        this.listSteps.SelectedItem = step;
        this.listSteps.ScrollIntoView(step);
        this.txtStatus.Text = "Automatic recording: " + step.DisplayActionName + ".";
    }

    private void BeginTimelineInsertion()
    {
        this.insertionSelection = this.listSteps.SelectedItems.Cast<RecordedStep>().Select(step => step.Id).ToList();
        if (this.insertionSelection.Count == 0 && this.SelectedStep is not null)
        {
            this.insertionSelection.Add(this.SelectedStep.Id);
        }
        this.insertionAnchorId = null;
    }

    private void InsertCapturedSteps(IEnumerable<RecordedStep> steps)
    {
        List<RecordedStep> additions = steps.ToList();
        if (additions.Count == 0)
        {
            return;
        }

        RecordingInsertMode configuredMode = this.comboInsertMode.SelectedItem is RecordingInsertMode selectedMode
            ? selectedMode
            : RecordingInsertMode.Append;
        RecordingInsertMode mode = this.insertionAnchorId is null ? configuredMode : RecordingInsertMode.InsertAfter;
        IEnumerable<Guid> selectedIds = this.insertionAnchorId is Guid anchor ? [anchor] : this.insertionSelection;
        RecordingTimelineEditor.Insert(this.Recording, additions, mode, selectedIds);
        this.insertionAnchorId = additions[^1].Id;
    }

    private void Run_Click(object sender, RoutedEventArgs e)
    {
        if (this.hotkeyHook?.IsInstalled == true || this.automaticInputHook?.IsInstalled == true)
        {
            StopRecording("Recording stopped for test run.");
        }

        UpdateEditorSettings();
        ClearTestLog();
        AppendTestLog("Run all started.");
        using IDisposable interruptionScope = AutoWin.ActionInterruptionService.BeginCapsLockSuspensionScope();
        foreach (RecordedStep step in this.Recording.Steps.OrderBy(step => step.Number))
        {
            if (!TryRunStep(step, out string message))
            {
                AppendTestLog("FAIL step " + step.Number + " " + step.Action + ": " + message);
                this.txtStatus.Text = "Run stopped at step " + step.Number + ": " + message;
                return;
            }

            AppendTestLog("PASS step " + step.Number + " " + step.Action + ": " + message);
        }

        AppendTestLog("Run all completed.");
        this.txtStatus.Text = "Run completed.";
    }

    private void RunSelected_Click(object sender, RoutedEventArgs e)
    {
        if (this.hotkeyHook?.IsInstalled == true || this.automaticInputHook?.IsInstalled == true)
        {
            StopRecording("Recording stopped for test run.");
        }

        UpdateEditorSettings();
        List<RecordedStep> selectedSteps = this.listSteps.SelectedItems
            .Cast<RecordedStep>()
            .OrderBy(step => step.Number)
            .ToList();
        if (selectedSteps.Count == 0 && this.SelectedStep is not null)
        {
            selectedSteps.Add(this.SelectedStep);
        }

        if (selectedSteps.Count == 0)
        {
            this.txtStatus.Text = "Select one or more steps to run.";
            return;
        }

        ClearTestLog();
        AppendTestLog("Run selected started: " + string.Join(", ", selectedSteps.Select(step => step.Number)) + ".");
        using IDisposable interruptionScope = AutoWin.ActionInterruptionService.BeginCapsLockSuspensionScope();
        foreach (RecordedStep step in selectedSteps)
        {
            if (!TryRunStep(step, out string message))
            {
                AppendTestLog("FAIL step " + step.Number + " " + step.Action + ": " + message);
                this.txtStatus.Text = "Selected run stopped at step " + step.Number + ": " + message;
                this.listSteps.SelectedItem = step;
                LoadSelectedStep();
                return;
            }

            AppendTestLog("PASS step " + step.Number + " " + step.Action + ": " + message);
        }

        RecordedStep last = selectedSteps[^1];
        this.listSteps.SelectedItem = last;
        LoadSelectedStep();
        AppendTestLog("Run selected completed.");
        this.txtStatus.Text = "Ran " + selectedSteps.Count + " selected step(s).";
    }

    private void ClearTestLog()
    {
        this.txtTestLog.Text = "";
    }

    private void Settings_Click(object sender, RoutedEventArgs e)
    {
        string? reply = AutoWin.AW.ShowObjectDialog(AppSettings.Current, "Save", "Cancel");
        if (string.Equals(reply, "Save", StringComparison.OrdinalIgnoreCase))
        {
            AppSettings.Current.Save();
            ApplyAppSettingsToEditorDefaults();
            this.txtStatus.Text = "Settings saved to " + AppSettings.SettingsFilePath + ".";
        }
    }

    private void AppendTestLog(string message)
    {
        this.txtTestLog.AppendText(DateTime.Now.ToString("HH:mm:ss") + "  " + message + Environment.NewLine);
        this.txtTestLog.ScrollToEnd();
    }

    private void AddAsExtensionMember_Click(object sender, RoutedEventArgs e)
    {
        if (this.automatorRegistry is null || this.automatorRegistry.Automators.Count == 0)
        {
            this.txtStatus.Text = "No Automator holder is available.";
            return;
        }

        Automator? automator = this.targetAutomator;
        string automatorName = automator?.Name ?? "";
        if (automator is null)
        {
            string defaultAutomatorName = this.automatorRegistry.Automators[0].Name;
            automatorName = AutoWin.AW.PromptText(
                "This recording is not bound to an Automator. Add it to which Automator?",
                defaultAutomatorName,
                "Enter an existing Automator name.",
                multipleLine: false);
            automator = this.automatorRegistry.Find(automatorName);
        }

        if (automator is null)
        {
            this.txtStatus.Text = "Automator '" + automatorName.Trim() + "' was not found.";
            return;
        }

        BindRecordingAutomator(automator);

        RecordingValidationResult validation = ValidateAndDisplay("host", switchToScriptOnErrors: true);
        if (!validation.IsValid)
        {
            this.txtStatus.Text = "Cannot add as EM: " + validation.Summary + ".";
            return;
        }

        string proposedName = Guid.TryParse(this.Recording.Name, out _)
            ? "RecordedAutomation"
            : WinTargetNameSuggester.ToIdentifier(this.Recording.Name);
        string methodName = WinTargetNameSuggester.ToIdentifier(AutoWin.AW.PromptText(
            "Extension method name",
            proposedName,
            "The name must be a ReflectionScript identifier.",
            multipleLine: false));
        if (string.IsNullOrWhiteSpace(methodName))
        {
            return;
        }

        HashSet<string> imageMemberNames = this.Recording.ImageSets
            .Select(set => ImageAssetScriptReferenceBuilder.CreateSafeIdentifier(set.Name))
            .ToHashSet(StringComparer.Ordinal);
        if (imageMemberNames.Contains(methodName))
        {
            this.txtStatus.Text = "The method name conflicts with a captured image EM name.";
            return;
        }

        foreach (string imageMemberName in imageMemberNames)
        {
            DynMember? existingImageMember = automator.Host.ExtensionMembers.Values
                .FirstOrDefault(member => string.Equals(member.Name, imageMemberName, StringComparison.Ordinal));
            if (existingImageMember is not null
                && (existingImageMember is not ReflectionScriptDynProperty property
                    || !property.IsStored
                    || (property.ReturnType != typeof(ImageValue) && property.ReturnType != typeof(ImageSet))))
            {
                this.txtStatus.Text = "Image EM '" + imageMemberName + "' conflicts with a non-image extension member.";
                return;
            }
        }

        DynMember? existingMethodMember = automator.Host.ExtensionMembers.Values
            .FirstOrDefault(member => string.Equals(member.Name, methodName, StringComparison.Ordinal));
        if (existingMethodMember is not null)
        {
            string replace = AutoWin.AW.PromptChoice(
                "An extension member named '" + methodName + "' already exists on " + automator.Name + ".",
                "Replace",
                "Cancel");
            if (!string.Equals(replace, "Replace", StringComparison.Ordinal))
            {
                return;
            }
        }

        List<KeyValuePair<string, DynMember>> originalMembers = automator.Host.ExtensionMembers
            .Select(item => new KeyValuePair<string, DynMember>(item.Key, AutoWin.SerializeExt.DeepClone(item.Value)))
            .ToList();

        try
        {
            foreach (RecordedImageSet imageSet in this.Recording.ImageSets)
            {
                ImageSet imageValue = RecordedImageValueFactory.Create(this.Recording, imageSet);
                string imageMemberName = ImageAssetScriptReferenceBuilder.CreateSafeIdentifier(imageSet.Name);
                ReflectionScriptExtensionMemberFactory.AddStoredProperty(
                    automator.Host,
                    "",
                    imageMemberName,
                    imageValue.GetType(),
                    imageValue,
                    new ReflectionScriptExtensionMemberOptions
                    {
                        Summary = "Captured WinAutomator image set.",
                        Notes = "Created from recording " + this.Recording.Id.ToString("D") + "."
                    });
            }

            string source = RecordedAutomationScriptPreviewBuilder.Build(this.Recording, "host");
            ReflectionScriptExtensionMemberFactory.AddMethod(
                automator.Host,
                "",
                methodName,
                typeof(object),
                [],
                source,
                new ReflectionScriptExtensionMemberOptions
                {
                    Summary = "Recorded WinAutomator sequence.",
                    Notes = "CapsLock can interrupt execution when enabled by the host runner."
                });
            bool saved = this.automatorRegistry.SaveIfAutoSaveEnabled();
            this.txtScriptPreview.Text = source;
            this.tabsEditor.SelectedItem = this.tabScript;
            this.txtStatus.Text = methodName + " added to " + automator.Name + "."
                + (saved ? "" : " Registry auto-save is disabled; changes are in memory only.");
        }
        catch (Exception ex)
        {
            automator.Host.ReplaceExtensionMembers(originalMembers);
            this.txtStatus.Text = "Could not add extension method: " + ex.Message;
        }
    }

    private void ScriptPreview_Click(object sender, RoutedEventArgs e)
    {
        this.txtScriptPreview.Text = RecordedAutomationScriptPreviewBuilder.Build(this.Recording);
        RecordingValidationResult validation = ValidateAndDisplay(null, switchToScriptOnErrors: false);
        this.tabsEditor.SelectedItem = this.tabScript;
        this.txtStatus.Text = "Script preview updated: " + validation.Summary + ".";
    }

    private void ValidateRecording_Click(object sender, RoutedEventArgs e)
    {
        RecordingValidationResult validation = ValidateAndDisplay(null, switchToScriptOnErrors: false);
        this.txtScriptPreview.Text = RecordedAutomationScriptPreviewBuilder.Build(this.Recording);
        this.tabsEditor.SelectedItem = this.tabScript;
        this.txtStatus.Text = "Validation completed: " + validation.Summary + ".";
    }

    private RecordingValidationResult ValidateAndDisplay(string? imagePropertyReceiver, bool switchToScriptOnErrors)
    {
        RecordingValidationResult validation = RecordedAutomationValidator.Validate(this.Recording, imagePropertyReceiver);
        this.listValidationIssues.ItemsSource = validation.Issues;
        this.txtValidationSummary.Text = validation.Summary;
        if (switchToScriptOnErrors && !validation.IsValid)
        {
            this.tabsEditor.SelectedItem = this.tabScript;
        }
        return validation;
    }

    private void ValidationIssue_DoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (this.listValidationIssues.SelectedItem is not RecordingValidationIssue issue)
        {
            return;
        }

        RecordedStep? step = issue.StepId is Guid id
            ? this.Recording.Steps.FirstOrDefault(candidate => candidate.Id == id)
            : this.Recording.Steps.FirstOrDefault(candidate => candidate.Number == issue.StepNumber);
        if (step is null)
        {
            return;
        }

        this.listSteps.SelectedItems.Clear();
        this.listSteps.SelectedItem = step;
        this.listSteps.ScrollIntoView(step);
        this.tabsEditor.SelectedItem = this.tabStepEditor;
        LoadSelectedStep();
    }

    private void MoveStepUp_Click(object sender, RoutedEventArgs e)
    {
        MoveSelectedStep(-1);
    }

    private void MoveStepDown_Click(object sender, RoutedEventArgs e)
    {
        MoveSelectedStep(1);
    }

    private void DeleteStep_Click(object sender, RoutedEventArgs e)
    {
        List<RecordedStep> selectedSteps = this.listSteps.SelectedItems
            .Cast<RecordedStep>()
            .OrderByDescending(step => step.Number)
            .ToList();
        if (selectedSteps.Count == 0 && this.SelectedStep is not null)
        {
            selectedSteps.Add(this.SelectedStep);
        }

        if (selectedSteps.Count == 0)
        {
            this.txtStatus.Text = "Select one or more steps to delete.";
            return;
        }

        foreach (RecordedStep step in selectedSteps)
        {
            this.Recording.Steps.Remove(step);
        }

        RenumberSteps();
        RefreshSteps();
        this.txtStatus.Text = selectedSteps.Count + " step(s) deleted.";
    }

    private async void TestSelector_Click(object sender, RoutedEventArgs e)
    {
        if (this.SelectedStep is null)
        {
            this.txtStatus.Text = "Select a step to test.";
            return;
        }

        for (int i = 5; i >= 1; i--)
        {
            this.txtStatus.Text = "Move mouse over target window. Testing in " + i + "...";
            await Task.Delay(1000);
        }

        RecordedStepContext context = new WindowsManualStepCaptureProvider().CaptureStepContext();
        WindowSelector selector = GetStepTarget(this.SelectedStep)?.Selector ?? this.SelectedStep.TargetWindow;
        bool matched = WindowSelectorMatcher.Matches(selector, context, out string message);
        this.txtStatus.Text = matched ? message : message;
    }

    private void ComboAction_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (this.comboAction.SelectedItem is not ManualRecordingAction action)
        {
            return;
        }

        if (!this.isLoadingStep && this.SelectedStep is RecordedStep step)
        {
            step.Action = action;
            RefreshSteps();
            this.listSteps.SelectedItem = step;
        }

        UpdateActionSpecificVisibility(action);
    }

    private void ComboCoordinateMode_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (this.isLoadingStep)
        {
            return;
        }

        if (this.comboCoordinateMode.SelectedItem is not CoordinateMode mode || this.SelectedStep is not RecordedStep step)
        {
            return;
        }

        step.CoordinateMode = mode;
        this.txtCoordinateSummary.Text = FormatCoordinateSummary(step.Context, step.EndContext);
        if (step.Action == ManualRecordingAction.MouseDrag)
        {
            FillDragFields(step, useStoredValues: false);
            PersistDragFields(step);
        }
    }

    private void ComboImageSelection_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (this.isLoadingStep
            || this.SelectedStep is not RecordedStep step
            || this.comboImageSelection.SelectedItem is not ImageSelectionOption selection)
        {
            return;
        }

        step.Parameters[ImageSelectionParameter] = selection.Mode.ToString();
        SetParameter(step, ImageVariantLabelParameter, selection.VariantLabel ?? "");
    }

    private void ComboImageActionMode_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (this.isLoadingStep || this.SelectedStep is not RecordedStep step || this.comboImageActionMode.SelectedItem is not ImageActionMode mode)
        {
            return;
        }

        step.Parameters[ImageActionModeParameter] = mode.ToString();
        RefreshSteps();
        this.listSteps.SelectedItem = step;
    }

    private void ComboWindowActionMode_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (this.isLoadingStep || this.SelectedStep is not RecordedStep step || this.comboWindowActionMode.SelectedItem is not WindowActionMode mode)
        {
            return;
        }

        step.Parameters[WindowActionModeParameter] = mode.ToString();
        RefreshSteps();
        this.listSteps.SelectedItem = step;
    }

    private void ComboOcrRegion_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (this.isLoadingStep || this.SelectedStep is not RecordedStep step || this.comboOcrRegion.SelectedItem is not OcrRegionMode mode)
        {
            return;
        }

        step.Parameters[OcrRegionModeParameter] = mode.ToString();
    }

    private void ComboOcrMatch_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (this.isLoadingStep || this.SelectedStep is not RecordedStep step || this.comboOcrMatch.SelectedItem is not TextMatchMode mode)
        {
            return;
        }

        step.Parameters[OcrMatchModeParameter] = mode.ToString();
    }

    private void ComboOcrClickPoint_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (this.isLoadingStep || this.SelectedStep is not RecordedStep step || this.comboOcrClickPoint.SelectedItem is not OcrClickPoint clickPoint)
        {
            return;
        }

        step.Parameters[OcrClickPointParameter] = clickPoint.ToString();
        UpdateOcrVisibility(step.Action);
    }

    private void ParameterTextChanged(object sender, TextChangedEventArgs e)
    {
        if (this.isLoadingStep || this.SelectedStep is not RecordedStep step)
        {
            return;
        }

        step.Notes = this.txtActionNotes.Text;
        SetParameter(step, KeyboardInputParameter, this.txtKeyboardInput.Text);
        SetParameter(step, WindowWidthParameter, this.txtWindowWidth.Text);
        SetParameter(step, WindowHeightParameter, this.txtWindowHeight.Text);
        SetParameter(step, WindowXParameter, this.txtWindowX.Text);
        SetParameter(step, WindowYParameter, this.txtWindowY.Text);
        SetParameter(step, TimeoutMillisecondsParameter, this.txtTimeoutMilliseconds.Text);
        SetParameter(step, OcrTextParameter, this.txtOcrText.Text);
        SetParameter(step, OcrRegionXParameter, this.txtOcrRegionX.Text);
        SetParameter(step, OcrRegionYParameter, this.txtOcrRegionY.Text);
        SetParameter(step, OcrRegionWidthParameter, this.txtOcrRegionWidth.Text);
        SetParameter(step, OcrRegionHeightParameter, this.txtOcrRegionHeight.Text);
        SetParameter(step, OcrClickOffsetXParameter, this.txtOcrClickOffsetX.Text);
        SetParameter(step, OcrClickOffsetYParameter, this.txtOcrClickOffsetY.Text);
        PersistDragFields(step);
        if (step.Parameters.TryGetValue(ImageSetIdParameter, out string? imageSetIdText)
            && Guid.TryParse(imageSetIdText, out Guid imageSetId)
            && this.Recording.FindImageSet(imageSetId) is RecordedImageSet imageSet
            && !string.IsNullOrWhiteSpace(this.txtImageNames.Text))
        {
            imageSet.Name = CreateUniqueImageSetName(this.txtImageNames.Text, imageSet);
            AttachImageSet(step, imageSet);
        }
        SetParameter(step, ClickImageOffsetXParameter, this.txtClickImageOffsetX.Text);
        SetParameter(step, ClickImageOffsetYParameter, this.txtClickImageOffsetY.Text);
        SetParameter(step, SearchAreaXParameter, this.txtSearchAreaX.Text);
        SetParameter(step, SearchAreaYParameter, this.txtSearchAreaY.Text);
        SetParameter(step, SearchAreaWidthParameter, this.txtSearchAreaWidth.Text);
        SetParameter(step, SearchAreaHeightParameter, this.txtSearchAreaHeight.Text);
        step.Parameters[UseSearchAreaParameter] = this.chkUseSearchArea.IsChecked.GetValueOrDefault().ToString();
    }

    private void ParameterCheckChanged(object sender, RoutedEventArgs e)
    {
        if (this.isLoadingStep || this.SelectedStep is not RecordedStep step)
        {
            return;
        }

        step.Parameters[UseSearchAreaParameter] = this.chkUseSearchArea.IsChecked.GetValueOrDefault().ToString();
    }

    private void UpdateActionSpecificVisibility(ManualRecordingAction action)
    {
        this.panelKeyboardParams.Visibility = IsKeyboardTextAction(action) ? Visibility.Visible : Visibility.Collapsed;
        this.panelWindowSizeParams.Visibility = action == ManualRecordingAction.WindowResize ? Visibility.Visible : Visibility.Collapsed;
        this.panelWindowPositionParams.Visibility = action == ManualRecordingAction.WindowMove ? Visibility.Visible : Visibility.Collapsed;
        this.panelWindowActionParams.Visibility = action == ManualRecordingAction.WindowAction ? Visibility.Visible : Visibility.Collapsed;
        this.panelMouseDragParams.Visibility = action == ManualRecordingAction.MouseDrag ? Visibility.Visible : Visibility.Collapsed;
        this.panelWaitParams.Visibility = UsesTimeout(action) ? Visibility.Visible : Visibility.Collapsed;
        this.panelImageParams.Visibility = UsesImageAssets(action) ? Visibility.Visible : Visibility.Collapsed;
        this.txtImageActionModeLabel.Visibility = action == ManualRecordingAction.ImageAction ? Visibility.Visible : Visibility.Collapsed;
        this.comboImageActionMode.Visibility = action == ManualRecordingAction.ImageAction ? Visibility.Visible : Visibility.Collapsed;
        this.panelClickImageOffset.Visibility = action == ManualRecordingAction.ImageAction ? Visibility.Visible : Visibility.Collapsed;
        this.panelFindImageSearchArea.Visibility = action == ManualRecordingAction.FindImage ? Visibility.Visible : Visibility.Collapsed;
        this.groupTargetWindow.Visibility = UsesTargetWindow(action) ? Visibility.Visible : Visibility.Collapsed;
        this.groupCoordinates.Visibility = UsesCoordinates(action) ? Visibility.Visible : Visibility.Collapsed;
        this.groupOcr.Visibility = IsOcrAction(action) ? Visibility.Visible : Visibility.Collapsed;
        this.groupSnapshot.Visibility = UsesSnapshot(action) ? Visibility.Visible : Visibility.Collapsed;
        UpdateOcrVisibility(action);
        UpdateKeyboardInputLabel(action);
        FillWindowGeometryDefaults(action);
        FillDragDefaults(action);
    }

    private void UpdateOcrVisibility(ManualRecordingAction action)
    {
        bool usesOcrInputText = action is ManualRecordingAction.OCR_WaitTextAppear
            or ManualRecordingAction.OCR_WaitTextDisappear
            or ManualRecordingAction.OCR_ClickText
            or ManualRecordingAction.OCR_AssertText;
        bool usesOcrMatch = usesOcrInputText;
        bool usesOcrClickPoint = action == ManualRecordingAction.OCR_ClickText;
        bool usesOcrCustomOffset = usesOcrClickPoint
            && this.comboOcrClickPoint.SelectedItem is OcrClickPoint.CustomOffset;
        bool showsReadResult = action is ManualRecordingAction.OCR_ReadText
            or ManualRecordingAction.OCR_CaptureRegion
            or ManualRecordingAction.OCR_WaitTextAppear
            or ManualRecordingAction.OCR_WaitTextDisappear
            or ManualRecordingAction.OCR_ClickText
            or ManualRecordingAction.OCR_AssertText;
        bool showsOcrRegionFields = action == ManualRecordingAction.OCR_CaptureRegion;

        this.txtOcrTextLabel.Visibility = usesOcrInputText ? Visibility.Visible : Visibility.Collapsed;
        this.txtOcrText.Visibility = usesOcrInputText ? Visibility.Visible : Visibility.Collapsed;
        this.txtOcrMatchLabel.Visibility = usesOcrMatch ? Visibility.Visible : Visibility.Collapsed;
        this.comboOcrMatch.Visibility = usesOcrMatch ? Visibility.Visible : Visibility.Collapsed;
        this.txtOcrClickPointLabel.Visibility = usesOcrClickPoint ? Visibility.Visible : Visibility.Collapsed;
        this.comboOcrClickPoint.Visibility = usesOcrClickPoint ? Visibility.Visible : Visibility.Collapsed;
        this.panelOcrClickOffset.Visibility = usesOcrCustomOffset ? Visibility.Visible : Visibility.Collapsed;
        this.txtOcrReadResultLabel.Visibility = showsReadResult ? Visibility.Visible : Visibility.Collapsed;
        this.txtOcrReadResult.Visibility = showsReadResult ? Visibility.Visible : Visibility.Collapsed;
        this.panelOcrRegionFields.Visibility = showsOcrRegionFields ? Visibility.Visible : Visibility.Collapsed;
    }

    private void UpdateKeyboardInputLabel(ManualRecordingAction action)
    {
        this.txtKeyboardInputLabel.Text = action switch
        {
            ManualRecordingAction.KeyboardSendKey => "SendKeys Pattern",
            ManualRecordingAction.KeyboardSendText => "Text",
            ManualRecordingAction.ClipboardSetText => "Clipboard Text",
            _ => "Keyboard Input"
        };

        this.txtKeyboardInputHelp.Visibility = action == ManualRecordingAction.KeyboardSendKey
            ? Visibility.Visible
            : Visibility.Collapsed;
        this.panelNamedKeyButtons.Visibility = action == ManualRecordingAction.KeyboardSendKey
            ? Visibility.Visible
            : Visibility.Collapsed;
    }

    private void FillWindowGeometryDefaults(ManualRecordingAction action)
    {
        if (this.isLoadingStep || this.SelectedStep is not RecordedStep step || step.Context.TopWindow is null)
        {
            return;
        }

        AutomationRect bounds = step.Context.TopWindow.Bounds;
        if (action == ManualRecordingAction.WindowMove)
        {
            if (string.IsNullOrWhiteSpace(this.txtWindowX.Text))
            {
                this.txtWindowX.Text = bounds.X.ToString();
            }

            if (string.IsNullOrWhiteSpace(this.txtWindowY.Text))
            {
                this.txtWindowY.Text = bounds.Y.ToString();
            }
        }

        if (action == ManualRecordingAction.WindowResize)
        {
            if (string.IsNullOrWhiteSpace(this.txtWindowWidth.Text))
            {
                this.txtWindowWidth.Text = bounds.Width.ToString();
            }

            if (string.IsNullOrWhiteSpace(this.txtWindowHeight.Text))
            {
                this.txtWindowHeight.Text = bounds.Height.ToString();
            }
        }
    }

    private static bool IsKeyboardTextAction(ManualRecordingAction action)
    {
        return action is ManualRecordingAction.KeyboardSendKey
            or ManualRecordingAction.KeyboardSendText
            or ManualRecordingAction.ClipboardSetText;
    }

    private static bool IsOcrAction(ManualRecordingAction action)
    {
        return action is ManualRecordingAction.OCR_WaitTextAppear
            or ManualRecordingAction.OCR_WaitTextDisappear
            or ManualRecordingAction.OCR_ClickText
            or ManualRecordingAction.OCR_ReadText
            or ManualRecordingAction.OCR_AssertText
            or ManualRecordingAction.OCR_CaptureRegion;
    }

    private static bool UsesTimeout(ManualRecordingAction action)
    {
        return action is ManualRecordingAction.Wait
            or ManualRecordingAction.WaitWindowAppear
            or ManualRecordingAction.WaitWindowDisappear
            or ManualRecordingAction.FindImage
            or ManualRecordingAction.OCR_WaitTextAppear
            or ManualRecordingAction.OCR_WaitTextDisappear;
    }

    private static bool UsesTargetWindow(ManualRecordingAction action)
    {
        return action is ManualRecordingAction.MouseLeftClick
            or ManualRecordingAction.MouseRightClick
            or ManualRecordingAction.MouseMiddleClick
            or ManualRecordingAction.MouseDoubleClick
            or ManualRecordingAction.MouseMove
            or ManualRecordingAction.MouseLeftDown
            or ManualRecordingAction.MouseLeftUp
            or ManualRecordingAction.MouseRightDown
            or ManualRecordingAction.MouseRightUp
            or ManualRecordingAction.MouseDrag
            or ManualRecordingAction.WindowMove
            or ManualRecordingAction.WindowResize
            or ManualRecordingAction.WindowAction
            or ManualRecordingAction.WaitWindowAppear
            or ManualRecordingAction.WaitWindowDisappear
            or ManualRecordingAction.FindImage
            or ManualRecordingAction.ImageAction
            or ManualRecordingAction.ScreenCapture
            || IsOcrAction(action);
    }

    private static bool UsesCoordinates(ManualRecordingAction action)
    {
        return action is ManualRecordingAction.MouseLeftClick
            or ManualRecordingAction.MouseRightClick
            or ManualRecordingAction.MouseMiddleClick
            or ManualRecordingAction.MouseDoubleClick
            or ManualRecordingAction.MouseMove
            or ManualRecordingAction.MouseLeftDown
            or ManualRecordingAction.MouseLeftUp
            or ManualRecordingAction.MouseRightDown
            or ManualRecordingAction.MouseRightUp
            or ManualRecordingAction.MouseDrag
            or ManualRecordingAction.ImageAction;
    }

    private static bool UsesSnapshot(ManualRecordingAction action)
    {
        return action is ManualRecordingAction.ScreenCapture
            or ManualRecordingAction.ImageAction
            or ManualRecordingAction.FindImage
            || IsOcrAction(action);
    }

    private static bool UsesImageAssets(ManualRecordingAction action)
    {
        return action is ManualRecordingAction.ScreenCapture
            or ManualRecordingAction.ImageAction
            or ManualRecordingAction.FindImage
            || IsOcrAction(action);
    }

    private static string GetParameter(RecordedStep step, string name, int? defaultValue = null)
    {
        return step.Parameters.TryGetValue(name, out string? value) ? value : defaultValue?.ToString() ?? "";
    }

    private void RefreshImageSelectionOptions(RecordedStep step)
    {
        RecordedImageSet? set = GetStepImageSet(step);
        bool isOcr = IsOcrAction(step.Action);
        List<ImageSelectionOption> options = [];
        if (!isOcr)
        {
            options.Add(new("All variants", ImageAssetSelectionMode.AllVariants, null));
        }
        options.Add(new(
                string.IsNullOrWhiteSpace(set?.PreferredLabel)
                    ? "Preferred variant"
                    : "Preferred: " + set.PreferredLabel,
                ImageAssetSelectionMode.Preferred,
                null));
        if (set is not null)
        {
            options.AddRange(set.Variants.Select(variant =>
                new ImageSelectionOption(variant.Label, ImageAssetSelectionMode.SpecificVariant, variant.Label)));
        }

        ImageAssetSelectionMode mode = TryGetImageSelection(step);
        string? variantLabel = GetSelectedImageVariantLabel(step);
        this.comboImageSelection.ItemsSource = options;
        this.comboImageSelection.SelectedItem = options.FirstOrDefault(option =>
                option.Mode == mode
                && (mode != ImageAssetSelectionMode.SpecificVariant
                    || string.Equals(option.VariantLabel, variantLabel, StringComparison.OrdinalIgnoreCase)))
            ?? options.First(option => option.Mode == (isOcr
                ? ImageAssetSelectionMode.Preferred
                : ImageAssetSelectionMode.AllVariants));
    }

    private static ImageAssetSelectionMode TryGetImageSelection(RecordedStep step)
    {
        if (!Enum.TryParse(GetParameter(step, ImageSelectionParameter), out ImageAssetSelectionMode selection))
        {
            return IsOcrAction(step.Action)
                ? ImageAssetSelectionMode.Preferred
                : ImageAssetSelectionMode.AllVariants;
        }

        ImageAssetSelectionMode normalized = selection switch
        {
            ImageAssetSelectionMode.Single => ImageAssetSelectionMode.Preferred,
            ImageAssetSelectionMode.Both => ImageAssetSelectionMode.AllVariants,
            ImageAssetSelectionMode.Highlighted or ImageAssetSelectionMode.NonHighlighted => ImageAssetSelectionMode.SpecificVariant,
            _ => selection
        };
        return IsOcrAction(step.Action) && normalized == ImageAssetSelectionMode.AllVariants
            ? ImageAssetSelectionMode.Preferred
            : normalized;
    }

    private static string? GetSelectedImageVariantLabel(RecordedStep step)
    {
        string explicitLabel = GetParameter(step, ImageVariantLabelParameter);
        if (!string.IsNullOrWhiteSpace(explicitLabel))
        {
            return explicitLabel;
        }

        return GetParameter(step, ImageSelectionParameter) switch
        {
            nameof(ImageAssetSelectionMode.Highlighted) => "Highlighted",
            nameof(ImageAssetSelectionMode.NonHighlighted) => "NonHighlighted",
            _ => null
        };
    }

    private static ImageActionMode TryGetImageActionMode(RecordedStep step)
    {
        return Enum.TryParse(GetParameter(step, ImageActionModeParameter), out ImageActionMode mode)
            ? mode
            : ImageActionMode.LeftClick;
    }

    private static OcrRegionMode TryGetOcrRegionMode(RecordedStep step)
    {
        return Enum.TryParse(GetParameter(step, OcrRegionModeParameter), out OcrRegionMode mode)
            ? mode
            : OcrRegionMode.TopWindow;
    }

    private static TextMatchMode TryGetOcrMatchMode(RecordedStep step)
    {
        return Enum.TryParse(GetParameter(step, OcrMatchModeParameter), out TextMatchMode mode)
            ? mode
            : TextMatchMode.Partial;
    }

    private static OcrClickPoint TryGetOcrClickPoint(RecordedStep step)
    {
        return Enum.TryParse(GetParameter(step, OcrClickPointParameter), out OcrClickPoint clickPoint)
            ? clickPoint
            : OcrClickPoint.Center;
    }

    private static WindowActionMode TryGetWindowActionMode(RecordedStep step)
    {
        return Enum.TryParse(GetParameter(step, WindowActionModeParameter), out WindowActionMode mode)
            ? mode
            : WindowActionMode.Activate;
    }

    private static string GetDetailedActionName(RecordedStep step)
    {
        return step.Action switch
        {
            ManualRecordingAction.ImageAction => "ImageAction:" + TryGetImageActionMode(step),
            ManualRecordingAction.WindowAction => "WindowAction:" + TryGetWindowActionMode(step),
            _ => ManualRecordingActionDisplay.GetName(step.Action)
        };
    }

    private static void SetParameter(RecordedStep step, string name, string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            step.Parameters.Remove(name);
            return;
        }

        step.Parameters[name] = value;
    }

    private void FillDragDefaults(ManualRecordingAction action)
    {
        if (this.isLoadingStep || action != ManualRecordingAction.MouseDrag || this.SelectedStep is not RecordedStep step)
        {
            return;
        }

        FillDragFields(step, useStoredValues: true);
        PersistDragFields(step);
    }

    private void FillDragFields(RecordedStep step, bool useStoredValues)
    {
        AutomationPoint start = GetPointForMode(step.Context, step.CoordinateMode);
        AutomationPoint end = GetPointForMode(step.EndContext ?? step.Context, step.CoordinateMode);
        this.txtDragStartX.Text = useStoredValues ? GetParameter(step, DragStartXParameter, start.X) : start.X.ToString();
        this.txtDragStartY.Text = useStoredValues ? GetParameter(step, DragStartYParameter, start.Y) : start.Y.ToString();
        this.txtDragEndX.Text = useStoredValues ? GetParameter(step, DragEndXParameter, end.X) : end.X.ToString();
        this.txtDragEndY.Text = useStoredValues ? GetParameter(step, DragEndYParameter, end.Y) : end.Y.ToString();
        this.txtDragSpeed.Text = GetParameter(step, DragSpeedParameter, DefaultDragSpeedPixelsPerSecond);
    }

    private void PersistDragFields(RecordedStep step)
    {
        SetParameter(step, DragStartXParameter, this.txtDragStartX.Text);
        SetParameter(step, DragStartYParameter, this.txtDragStartY.Text);
        SetParameter(step, DragEndXParameter, this.txtDragEndX.Text);
        SetParameter(step, DragEndYParameter, this.txtDragEndY.Text);
        SetParameter(step, DragSpeedParameter, this.txtDragSpeed.Text);
    }

    private static AutomationPoint GetPointForMode(RecordedStepContext context, CoordinateMode mode)
    {
        if (mode == CoordinateMode.Screen)
        {
            return context.MouseScreenPoint;
        }

        if (CoordinateModeGeometry.IsTopWindow(mode))
        {
            AutomationPoint point = context.MouseTopWindowPoint ?? context.MouseScreenPoint;
            return context.TopWindow is null
                ? point
                : CoordinateModeGeometry.EncodeFromTopLeft(point, context.TopWindow.Bounds.Size, mode);
        }

        if (CoordinateModeGeometry.IsChildWindow(mode))
        {
            AutomationPoint point = context.MouseChildWindowPoint
                ?? context.MouseTopWindowPoint
                ?? context.MouseScreenPoint;
            return context.ChildWindow is null
                ? point
                : CoordinateModeGeometry.EncodeFromTopLeft(point, context.ChildWindow.Bounds.Size, mode);
        }

        return context.MouseScreenPoint;
    }

    protected override void OnClosed(EventArgs e)
    {
        StopRecording("");
        try
        {
            SaveRecentSnapshotIfNeeded();
            if (HasRecordingContent() && !string.IsNullOrWhiteSpace(this.explicitRecordingPath))
            {
                RecordingPersistenceStore.Save(this.Recording, this.explicitRecordingPath);
            }
        }
        catch (Exception ex)
        {
            AutoWin.AW.PromptChoice("Could not auto-save recording: " + ex.Message, "OK");
        }

        base.OnClosed(e);
    }

    private void SaveRecentSnapshotIfNeeded()
    {
        if (!HasRecordingContent())
        {
            return;
        }

        RecordingPersistenceStore.SaveRecent(
            this.Recording,
            AppSettings.Current.RecorderMaximumRecentRecordings);
    }

    private bool HasRecordingContent()
    {
        return this.Recording.Steps.Count > 0
            || this.Recording.WinTargets.Count > 0
            || this.Recording.ImageAssets.Count > 0;
    }

    private void HotkeyHook_CaptureOrCommitRequested(object? sender, EventArgs e)
    {
        Dispatcher.BeginInvoke((Action)(() =>
        {
            if (this.manualRecorder is null)
            {
                return;
            }

            ManualRecorderTransition transition = this.manualRecorder.BeginOrCommitStep();
            ApplyRecorderTransition(transition);
        }));
    }

    private void HotkeyHook_NextActionRequested(object? sender, EventArgs e)
    {
        Dispatcher.BeginInvoke((Action)(() =>
        {
            ManualRecorderTransition? transition = this.manualRecorder?.CycleNextAction();
            if (transition is not null)
            {
                ApplyRecorderTransition(transition);
            }
        }));
    }

    private void HotkeyHook_PreviousActionRequested(object? sender, EventArgs e)
    {
        Dispatcher.BeginInvoke((Action)(() =>
        {
            ManualRecorderTransition? transition = this.manualRecorder?.CyclePreviousAction();
            if (transition is not null)
            {
                ApplyRecorderTransition(transition);
            }
        }));
    }

    private void MouseWheelHook_WheelDownRequested(object? sender, EventArgs e)
    {
        Dispatcher.BeginInvoke((Action)(() =>
        {
            if (this.manualRecorder?.State == ManualRecorderState.Idle)
            {
                this.overlayWindow?.ScrollActionList(1);
                return;
            }

            ManualRecorderTransition? transition = this.manualRecorder?.CycleNextAction();
            if (transition is not null)
            {
                ApplyRecorderTransition(transition);
            }
        }));
    }

    private void MouseWheelHook_WheelUpRequested(object? sender, EventArgs e)
    {
        Dispatcher.BeginInvoke((Action)(() =>
        {
            if (this.manualRecorder?.State == ManualRecorderState.Idle)
            {
                this.overlayWindow?.ScrollActionList(-1);
                return;
            }

            ManualRecorderTransition? transition = this.manualRecorder?.CyclePreviousAction();
            if (transition is not null)
            {
                ApplyRecorderTransition(transition);
            }
        }));
    }

    private void ApplyRecorderTransition(ManualRecorderTransition transition)
    {
        this.overlayWindow?.ShowTransition(transition);
        this.txtStatus.Text = transition.Message
            + (transition.Action is null ? "" : " Action: " + transition.Action);

        if (transition.Kind == ManualRecorderTransitionKind.ChangedAction
            && transition.Action == ManualRecordingAction.ScreenCapture
            && transition.Draft is not null)
        {
            EnsureAutoImageBaseName(transition.Draft.StepNumber);
        }

        if (transition.Kind == ManualRecorderTransitionKind.CommittedStep)
        {
            if (transition.Step is not null)
            {
                this.Recording.Steps.Remove(transition.Step);
                InsertCapturedSteps([transition.Step]);
                AssignTargetAndDefaults(transition.Step);
                _ = FinalizeCommittedStepAsync(transition.Step);
            }

            RefreshSteps();
            this.listSteps.SelectedItem = transition.Step;
        }
    }

    private async Task FinalizeCommittedStepAsync(RecordedStep step)
    {
        try
        {
            string? finalStatus = null;
            if (step.Action == ManualRecordingAction.ScreenCapture)
            {
                await FinalizeScreenCaptureStepAsync(step);
            }
            else if (step.Action == ManualRecordingAction.ImageAction)
            {
                FinalizeImageActionStep(step);
            }
            else if (step.Action == ManualRecordingAction.FindImage)
            {
                FinalizeFindImageStep(step);
            }
            else if (step.Action == ManualRecordingAction.OCR_CaptureRegion)
            {
                finalStatus = await FinalizeOcrCaptureRegionStepAsync(step);
            }
            else if (IsOcrAction(step.Action))
            {
                AttachLastImageAssetsIfNeeded(step);
                if (step.Action == ManualRecordingAction.OCR_ReadText)
                {
                    _ = TryRunOcrReadText(step, out string ocrMessage);
                    finalStatus = ocrMessage;
                }
            }

            InsertAutoWaitAfterStepIfNeeded(step);
            int stepIndex = this.Recording.Steps.IndexOf(step);
            if (stepIndex >= 0
                && stepIndex + 1 < this.Recording.Steps.Count
                && this.Recording.Steps[stepIndex + 1].Origin == RecordingStepOrigin.Generated)
            {
                this.insertionAnchorId = this.Recording.Steps[stepIndex + 1].Id;
            }
            RefreshSteps();
            this.listSteps.SelectedItem = step;
            if (step.Action is ManualRecordingAction.OCR_ReadText or ManualRecordingAction.OCR_CaptureRegion)
            {
                LoadSelectedStep();
                this.txtStatus.Text = finalStatus ?? GetParameter(step, OcrReadDiagnosticParameter);
            }
        }
        catch (Exception ex)
        {
            this.txtStatus.Text = "Finalize step failed: " + ex.Message;
        }
    }

    private void AssignTargetAndDefaults(RecordedStep step)
    {
        WindowSelector selector = WindowSelector.FromContextForTarget(step.Context);
        RecorderCaptureRules.ApplyToNewTargetSelector(selector, step.Context, AppSettings.Current);
        RecorderCaptureRules.ApplyToStep(step, AppSettings.Current);
        RecordedWinTarget? target = WinTargetMatcher.FindForRecording(this.Recording.WinTargets, step.Context);
        if (target is null)
        {
            target = new RecordedWinTarget
            {
                Name = WinTargetNameSuggester.SuggestForTarget(step.Context, this.Recording.WinTargets),
                Selector = selector,
                LastKnownBounds = step.Context.TopWindow?.Bounds
            };
            this.Recording.WinTargets.Add(target);
        }
        else
        {
            if (AppSettings.Current.RecorderRelaxTitleWhenSameWindowChanges)
            {
                RelaxUnstableTitleMatcher(target, step.Context.TopWindow);
            }
        }

        UpdateTargetRuntimeIdentity(target, step.Context);
        if (!target.SourceStepIds.Contains(step.Id))
        {
            target.SourceStepIds.Add(step.Id);
        }

        step.TargetId = target.Id;
        step.DisplayTargetName = target.Name;
        step.TargetWindow = target.Selector;
        if (!step.Parameters.ContainsKey(StepActivationPolicy.ActivateTargetBeforeRunParameter))
        {
            step.Parameters[StepActivationPolicy.ActivateTargetBeforeRunParameter] =
                StepActivationPolicy.ShouldActivateByDefault(step.Action).ToString();
        }
        if (step.Action == ManualRecordingAction.WindowAction && !step.Parameters.ContainsKey(WindowActionModeParameter))
        {
            step.Parameters[WindowActionModeParameter] = WindowActionMode.Activate.ToString();
        }
        RefreshTargets();
    }

    private static void UpdateTargetRuntimeIdentity(RecordedWinTarget target, RecordedStepContext context)
    {
        if (context.TopWindow is null)
        {
            return;
        }

        target.LastKnownTopWindowHandle = context.TopWindow.HandleValue;
        target.LastKnownProcessId = context.TopWindow.ProcessId;
        target.LastKnownBounds = context.TopWindow.Bounds;
    }

    private static void RelaxUnstableTitleMatcher(RecordedWinTarget target, RecordedWindowSnapshot? currentTopWindow)
    {
        if (target.IsUserNamed
            || currentTopWindow is null
            || target.Selector.TopWindowTitleMatchMode == TextMatchMode.Ignore
            || string.IsNullOrWhiteSpace(target.Selector.TopWindowTitle)
            || WindowSelectorMatcher.TextMatches(
                currentTopWindow.Title ?? "",
                target.Selector.TopWindowTitle,
                target.Selector.TopWindowTitleMatchMode))
        {
            return;
        }

        target.Selector.TopWindowTitleMatchMode = TextMatchMode.Ignore;
    }

    private async Task FinalizeScreenCaptureStepAsync(RecordedStep step)
    {
        if (step.EndContext is null)
        {
            this.txtStatus.Text = "ScreenCapture needs two CapsLock positions.";
            return;
        }

        AutomationRect screenRegion = ScreenCaptureService.CreateRegion(
            step.Context.MouseScreenPoint,
            step.EndContext.MouseScreenPoint);
        AutomationRect topRegion = ScreenCaptureService.ToTopWindowRegion(screenRegion, step.Context.TopWindow);
        if (screenRegion.Width <= 0 || screenRegion.Height <= 0)
        {
            this.txtStatus.Text = "ScreenCapture region is empty.";
            return;
        }

        byte[] highlighted = await CapturePngWithoutOverlayAsync(screenRegion);
        for (int i = ImageCaptureDelaySeconds; i >= 1; i--)
        {
            this.overlayWindow?.ShowCountdown(i, "Capturing non-highlighted image in");
            await Task.Delay(1000);
        }

        byte[] nonHighlighted = await CapturePngWithoutOverlayAsync(screenRegion);
        bool same = highlighted.SequenceEqual(nonHighlighted);

        List<RecordedImageAsset> assets = [];
        RecordedImageAsset highlightedAsset = CreateImageAsset(step, "Highlighted", highlighted, screenRegion, topRegion);
        if (same)
        {
            assets.Add(highlightedAsset);
            step.Parameters[ImageSelectionParameter] = ImageAssetSelectionMode.AllVariants.ToString();
        }
        else
        {
            RecordedImageAsset nonHighlightedAsset = CreateImageAsset(step, "NonHighlighted", nonHighlighted, screenRegion, topRegion);
            assets.Add(highlightedAsset);
            assets.Add(nonHighlightedAsset);
            step.Parameters[ImageSelectionParameter] = ImageAssetSelectionMode.AllVariants.ToString();
        }

        foreach (RecordedImageAsset asset in assets)
        {
            this.Recording.ImageAssets.Add(asset);
        }

        RecordedImageSet imageSet = CreateRecordedImageSet(
            step,
            assets,
            same ? "Highlighted" : "NonHighlighted");
        AttachImageSet(step, imageSet);
        step.Parameters[ImageRegionXParameter] = topRegion.X.ToString();
        step.Parameters[ImageRegionYParameter] = topRegion.Y.ToString();
        step.Parameters[ImageRegionWidthParameter] = topRegion.Width.ToString();
        step.Parameters[ImageRegionHeightParameter] = topRegion.Height.ToString();
        this.txtStatus.Text = same
            ? "Screen capture saved one image set with one variant; highlighted and delayed images matched."
            : "Screen capture saved one image set with highlighted and non-highlighted variants. Non-highlighted is preferred.";
        RefreshStepImages(step);
    }

    private void FinalizeImageActionStep(RecordedStep step)
    {
        RecordedImageSet? imageSet = this.Recording.LastImageSetId is Guid setId
            ? this.Recording.FindImageSet(setId)
            : null;
        List<RecordedImageAsset> assets = (imageSet?.Variants ?? [])
            .Select(variant => this.Recording.FindImageAsset(variant.AssetId))
            .Where(asset => asset is not null)
            .Cast<RecordedImageAsset>()
            .ToList();
        if (assets.Count == 0)
        {
            this.txtStatus.Text = "ImageAction needs a previous ScreenCapture image.";
            return;
        }

        AutomationRect? region = assets.First().SourceTopWindowRegion;
        AutomationPoint clickPoint = step.Context.MouseTopWindowPoint ?? step.Context.MouseScreenPoint;
        if (region is not null)
        {
            step.Parameters[ClickImageOffsetXParameter] = (clickPoint.X - region.Value.X).ToString();
            step.Parameters[ClickImageOffsetYParameter] = (clickPoint.Y - region.Value.Y).ToString();
        }

        AttachImageSet(step, imageSet!);
        step.Parameters[ImageSelectionParameter] = ImageAssetSelectionMode.AllVariants.ToString();
        if (!step.Parameters.ContainsKey(ImageActionModeParameter))
        {
            step.Parameters[ImageActionModeParameter] = ImageActionMode.LeftClick.ToString();
        }
        RefreshStepImages(step);
    }

    private void FinalizeFindImageStep(RecordedStep step)
    {
        AttachLastImageAssetsIfNeeded(step);
        AutomationRect searchArea = CreateTopWindowSearchArea(step);
        step.Parameters[SearchAreaXParameter] = searchArea.X.ToString();
        step.Parameters[SearchAreaYParameter] = searchArea.Y.ToString();
        step.Parameters[SearchAreaWidthParameter] = searchArea.Width.ToString();
        step.Parameters[SearchAreaHeightParameter] = searchArea.Height.ToString();
        step.Parameters[UseSearchAreaParameter] = false.ToString();
        if (!step.Parameters.ContainsKey(TimeoutMillisecondsParameter))
        {
            step.Parameters[TimeoutMillisecondsParameter] = "30000";
        }

        RefreshStepImages(step);
    }

    private async Task<string> FinalizeOcrCaptureRegionStepAsync(RecordedStep step)
    {
        if (step.EndContext is null)
        {
            return "OCR_CaptureRegion needs two CapsLock positions.";
        }

        AutomationRect screenRegion = ScreenCaptureService.CreateRegion(
            step.Context.MouseScreenPoint,
            step.EndContext.MouseScreenPoint);
        AutomationRect topRegion = ScreenCaptureService.ToTopWindowRegion(screenRegion, step.Context.TopWindow);
        if (screenRegion.Width <= 0 || screenRegion.Height <= 0 || topRegion.Width <= 0 || topRegion.Height <= 0)
        {
            return "OCR_CaptureRegion region is empty.";
        }

        step.Parameters[OcrRegionModeParameter] = OcrRegionMode.CustomRegion.ToString();
        step.Parameters[OcrRegionXParameter] = topRegion.X.ToString();
        step.Parameters[OcrRegionYParameter] = topRegion.Y.ToString();
        step.Parameters[OcrRegionWidthParameter] = topRegion.Width.ToString();
        step.Parameters[OcrRegionHeightParameter] = topRegion.Height.ToString();

        byte[] imageBytes = await CapturePngWithoutOverlayAsync(screenRegion);
        RecordedImageAsset asset = CreateImageAsset(step, "OCR", imageBytes, screenRegion, topRegion);
        this.Recording.ImageAssets.Add(asset);
        RecordedImageSet imageSet = CreateRecordedImageSet(step, [asset], "OCR");
        AttachImageSet(step, imageSet);
        step.Parameters[ImageSelectionParameter] = ImageAssetSelectionMode.Preferred.ToString();
        step.Parameters[ImageRegionXParameter] = topRegion.X.ToString();
        step.Parameters[ImageRegionYParameter] = topRegion.Y.ToString();
        step.Parameters[ImageRegionWidthParameter] = topRegion.Width.ToString();
        step.Parameters[ImageRegionHeightParameter] = topRegion.Height.ToString();
        RefreshStepImages(step);

        _ = TryRunOcrReadText(step, out string ocrMessage);
        return "OCR region captured: " + FormatRegion(topRegion) + ". " + ocrMessage;
    }

    private static AutomationRect CreateTopWindowSearchArea(RecordedStep step)
    {
        if (step.EndContext is not null)
        {
            AutomationRect screenRegion = ScreenCaptureService.CreateRegion(
                step.Context.MouseScreenPoint,
                step.EndContext.MouseScreenPoint);
            AutomationRect topRegion = ScreenCaptureService.ToTopWindowRegion(screenRegion, step.Context.TopWindow);
            if (topRegion.Width > 0 && topRegion.Height > 0)
            {
                return topRegion;
            }
        }

        AutomationRect bounds = step.Context.TopWindow?.Bounds ?? AutomationRect.Empty;
        return new AutomationRect(0, 0, bounds.Width, bounds.Height);
    }

    private void AttachLastImageAssetsIfNeeded(RecordedStep step)
    {
        if (step.Parameters.ContainsKey(ImageSetIdParameter))
        {
            return;
        }

        RecordedImageSet? imageSet = this.Recording.LastImageSetId is Guid setId
            ? this.Recording.FindImageSet(setId)
            : null;
        List<RecordedImageAsset> assets = (imageSet?.Variants ?? [])
            .Select(variant => this.Recording.FindImageAsset(variant.AssetId))
            .Where(asset => asset is not null)
            .Cast<RecordedImageAsset>()
            .ToList();
        if (assets.Count == 0)
        {
            return;
        }

        AttachImageSet(step, imageSet!);
        step.Parameters[ImageSelectionParameter] = IsOcrAction(step.Action)
            ? ImageAssetSelectionMode.Preferred.ToString()
            : ImageAssetSelectionMode.AllVariants.ToString();
        AutomationRect? ocrRegion = assets.FirstOrDefault(asset => asset.SourceTopWindowRegion is not null)?.SourceTopWindowRegion;
        if (ocrRegion is not null && !step.Parameters.ContainsKey(OcrRegionWidthParameter))
        {
            step.Parameters[OcrRegionModeParameter] = OcrRegionMode.CustomRegion.ToString();
            step.Parameters[OcrRegionXParameter] = ocrRegion.Value.X.ToString();
            step.Parameters[OcrRegionYParameter] = ocrRegion.Value.Y.ToString();
            step.Parameters[OcrRegionWidthParameter] = ocrRegion.Value.Width.ToString();
            step.Parameters[OcrRegionHeightParameter] = ocrRegion.Value.Height.ToString();
        }
    }

    private async Task<byte[]> CapturePngWithoutOverlayAsync(AutomationRect screenRegion)
    {
        bool restoreOverlay = this.overlayWindow?.IsVisible == true;
        if (restoreOverlay)
        {
            this.overlayWindow!.Hide();
            await Task.Delay(150);
        }

        try
        {
            return ScreenCaptureService.CapturePng(screenRegion);
        }
        finally
        {
            if (restoreOverlay)
            {
                this.overlayWindow!.Show();
            }
        }
    }

    private RecordedImageAsset CreateImageAsset(
        RecordedStep step,
        string role,
        byte[] bytes,
        AutomationRect screenRegion,
        AutomationRect topRegion)
    {
        return new RecordedImageAsset
        {
            Name = CreateUniqueImageAssetName(step, role),
            Bytes = bytes,
            Width = screenRegion.Width,
            Height = screenRegion.Height,
            SourceStepId = step.Id,
            Role = role,
            SourceScreenRegion = screenRegion,
            SourceTopWindowRegion = topRegion
        };
    }

    private RecordedImageSet CreateRecordedImageSet(
        RecordedStep step,
        IReadOnlyList<RecordedImageAsset> assets,
        string preferredLabel)
    {
        string requested = this.txtNextImageBaseName.Text;
        string rawName = string.IsNullOrWhiteSpace(requested) ? "Image_" + step.Number : requested.Trim();
        string name = CreateUniqueImageSetName(rawName);

        RecordedImageSet imageSet = new()
        {
            Name = name,
            SourceStepId = step.Id,
            PreferredLabel = preferredLabel
        };
        foreach (RecordedImageAsset asset in assets)
        {
            imageSet.Variants.Add(new RecordedImageVariant
            {
                Label = string.IsNullOrWhiteSpace(asset.Role) ? "Image" : asset.Role,
                AssetId = asset.Id
            });
        }

        this.Recording.ImageSets.Add(imageSet);
        this.Recording.LastImageSetId = imageSet.Id;
        return imageSet;
    }

    private string CreateUniqueImageSetName(string requestedName, RecordedImageSet? currentSet = null)
    {
        string baseName = ImageAssetScriptReferenceBuilder.CreateSafeIdentifier(requestedName);
        string candidate = baseName;
        int suffix = 2;
        while (this.Recording.ImageSets.Any(set => !ReferenceEquals(set, currentSet)
                   && string.Equals(set.Name, candidate, StringComparison.OrdinalIgnoreCase))
            || this.targetAutomator?.Host.ExtensionMembers.Keys.Any(key =>
                string.Equals(
                    AutoWin.DynType.DynHost.GetExtensionMemberLocalName(key),
                    candidate,
                    StringComparison.OrdinalIgnoreCase)) == true)
        {
            candidate = baseName + suffix++;
        }

        return candidate;
    }

    private static void AttachImageSet(RecordedStep step, RecordedImageSet imageSet)
    {
        step.Parameters[ImageSetIdParameter] = imageSet.Id.ToString("D");
        step.Parameters[ImageAssetIdsParameter] = string.Join(",", imageSet.Variants.Select(variant => variant.AssetId));
        step.Parameters[ImageAssetNamesParameter] = imageSet.Name;
    }

    private string CreateUniqueImageAssetName(RecordedStep step, string role)
    {
        string requested = this.txtNextImageBaseName.Text;
        string rawBaseName = string.IsNullOrWhiteSpace(requested)
            ? "Image_" + step.Number
            : requested.Trim();
        string baseName = ImageAssetScriptReferenceBuilder.CreateSafeIdentifier(rawBaseName + "_" + role);
        string candidate = baseName;
        int suffix = 2;
        while (this.Recording.ImageAssets.Any(asset => string.Equals(asset.Name, candidate, StringComparison.Ordinal)))
        {
            candidate = baseName + suffix;
            suffix++;
        }

        return candidate;
    }

    private void EnsureAutoImageBaseName(int stepNumber)
    {
        string current = this.txtNextImageBaseName.Text.Trim();
        if (string.IsNullOrWhiteSpace(current) || System.Text.RegularExpressions.Regex.IsMatch(current, @"^Image_\d+$", System.Text.RegularExpressions.RegexOptions.IgnoreCase))
        {
            this.txtNextImageBaseName.Text = "Image_" + stepNumber;
        }
    }

    private void NextImage_Click(object sender, RoutedEventArgs e)
    {
        if (this.SelectedStep is null)
        {
            this.txtStatus.Text = "Select a step before cycling images.";
            return;
        }

        List<RecordedImageSet> imageSets = GetImageSets();
        if (imageSets.Count == 0)
        {
            this.txtStatus.Text = "No captured images to cycle.";
            return;
        }

        int currentIndex = GetCurrentImageSetIndex(this.SelectedStep, imageSets);
        int nextIndex = (currentIndex + 1 + imageSets.Count) % imageSets.Count;
        ApplyImageSet(this.SelectedStep, imageSets[nextIndex]);
        RefreshStepImages(this.SelectedStep);
        LoadSelectedStep();
        this.txtStatus.Text = "Selected image set " + (nextIndex + 1) + " of " + imageSets.Count + ".";
    }

    private List<RecordedImageSet> GetImageSets()
    {
        return this.Recording.ImageSets
            .OrderBy(set => set.Name, StringComparer.Ordinal)
            .ToList();
    }

    private static int GetCurrentImageSetIndex(RecordedStep step, List<RecordedImageSet> imageSets)
    {
        if (!step.Parameters.TryGetValue(ImageSetIdParameter, out string? idText)
            || !Guid.TryParse(idText, out Guid id))
        {
            return -1;
        }

        return imageSets.FindIndex(set => set.Id == id);
    }

    private static void ApplyImageSet(RecordedStep step, RecordedImageSet imageSet)
    {
        AttachImageSet(step, imageSet);
        step.Parameters[ImageSelectionParameter] = IsOcrAction(step.Action)
            ? ImageAssetSelectionMode.Preferred.ToString()
            : ImageAssetSelectionMode.AllVariants.ToString();
        step.Parameters.Remove(ImageVariantLabelParameter);
    }

    private void InsertAutoWaitAfterStepIfNeeded(RecordedStep step)
    {
        UpdateEditorSettings();
        if (!this.EditorSettings.AutoInsertWaitAfterStep || !ShouldAutoInsertWaitAfter(step.Action))
        {
            return;
        }

        int index = this.Recording.Steps.IndexOf(step);
        if (index < 0)
        {
            return;
        }

        RecordedStep wait = new()
        {
            Action = ManualRecordingAction.Wait,
            Context = step.Context,
            TargetWindow = step.TargetWindow,
            CoordinateMode = step.CoordinateMode,
            Origin = RecordingStepOrigin.Generated,
            Notes = "Auto inserted wait."
        };
        wait.Parameters[TimeoutMillisecondsParameter] = this.EditorSettings.AutoInsertedWaitMilliseconds.ToString();
        this.Recording.Steps.Insert(index + 1, wait);
        RenumberSteps();
    }

    private void UpdateEditorSettings()
    {
        this.EditorSettings.AutoInsertWaitAfterStep = this.chkAutoInsertWait.IsChecked.GetValueOrDefault();
        if (int.TryParse(this.txtAutoWaitMilliseconds.Text, out int milliseconds) && milliseconds >= 0)
        {
            this.EditorSettings.AutoInsertedWaitMilliseconds = milliseconds;
        }

    }

    private static bool ShouldAutoInsertWaitAfter(ManualRecordingAction action)
    {
        return action is ManualRecordingAction.MouseLeftClick
            or ManualRecordingAction.MouseRightClick
            or ManualRecordingAction.MouseMiddleClick
            or ManualRecordingAction.MouseDoubleClick
            or ManualRecordingAction.MouseDrag
            or ManualRecordingAction.KeyboardSendKey
            or ManualRecordingAction.KeyboardSendText
            or ManualRecordingAction.ClipboardSetText
            or ManualRecordingAction.WindowMove
            or ManualRecordingAction.WindowResize
            or ManualRecordingAction.WindowAction
            or ManualRecordingAction.OCR_ClickText
            or ManualRecordingAction.ImageAction;
    }

    private void MoveSelectedStep(int direction)
    {
        RecordedStep? selected = this.SelectedStep;
        if (selected is null)
        {
            this.txtStatus.Text = "Select a step to move.";
            return;
        }

        int index = this.Recording.Steps.IndexOf(selected);
        int newIndex = index + direction;
        if (index < 0 || newIndex < 0 || newIndex >= this.Recording.Steps.Count)
        {
            return;
        }

        this.Recording.Steps.RemoveAt(index);
        this.Recording.Steps.Insert(newIndex, selected);
        RenumberSteps();
        RefreshSteps();
        this.listSteps.SelectedItem = selected;
        this.txtStatus.Text = "Step moved.";
    }

    private void RenumberSteps()
    {
        for (int i = 0; i < this.Recording.Steps.Count; i++)
        {
            this.Recording.Steps[i].Number = i + 1;
        }
    }

    private bool TryRunStep(RecordedStep step, out string message)
    {
        try
        {
            AutoWin.ActionInterruptionService.ThrowIfCapsLockSuspensionRequested();
            if (ShouldActivateBeforeRun(step) && !TryActivateStepTarget(step, out message))
            {
                return false;
            }

            switch (step.Action)
            {
                case ManualRecordingAction.Wait:
                    WinWait.Milliseconds(ParseIntParameter(step, TimeoutMillisecondsParameter, 500));
                    message = "Wait completed.";
                    return true;
                case ManualRecordingAction.KeyboardSendKey:
                    WinKeyboard.SendKeys(GetParameter(step, KeyboardInputParameter));
                    message = "Keys sent.";
                    return true;
                case ManualRecordingAction.KeyboardSendText:
                    WinKeyboard.SendText(GetParameter(step, KeyboardInputParameter));
                    message = "Text sent.";
                    return true;
                case ManualRecordingAction.ClipboardSetText:
                    WinClipboard.SetText(GetParameter(step, KeyboardInputParameter));
                    message = "Clipboard set.";
                    return true;
                case ManualRecordingAction.WindowMove:
                    return TryRunWindowGeometry(step, resize: false, out message);
                case ManualRecordingAction.WindowResize:
                    return TryRunWindowGeometry(step, resize: true, out message);
                case ManualRecordingAction.WindowAction:
                    return TryRunWindowAction(step, out message);
                case ManualRecordingAction.WaitWindowAppear:
                    return TryRunWindowWait(step, shouldAppear: true, out message);
                case ManualRecordingAction.WaitWindowDisappear:
                    return TryRunWindowWait(step, shouldAppear: false, out message);
                case ManualRecordingAction.MouseMove:
                case ManualRecordingAction.MouseLeftClick:
                case ManualRecordingAction.MouseRightClick:
                case ManualRecordingAction.MouseMiddleClick:
                case ManualRecordingAction.MouseDoubleClick:
                case ManualRecordingAction.MouseLeftDown:
                case ManualRecordingAction.MouseLeftUp:
                case ManualRecordingAction.MouseRightDown:
                case ManualRecordingAction.MouseRightUp:
                    return TryRunMouseAction(step, out message);
                case ManualRecordingAction.MouseDrag:
                    return TryRunMouseDrag(step, out message);
                case ManualRecordingAction.ImageAction:
                    return TryRunImageAction(step, out message);
                case ManualRecordingAction.FindImage:
                    return TryRunFindImage(step, out message);
                case ManualRecordingAction.OCR_ReadText:
                    return TryRunOcrReadText(step, out message);
                case ManualRecordingAction.OCR_AssertText:
                    return TryRunOcrAssertText(step, out message);
                case ManualRecordingAction.OCR_WaitTextAppear:
                    return TryRunOcrWaitText(step, shouldAppear: true, out message);
                case ManualRecordingAction.OCR_WaitTextDisappear:
                    return TryRunOcrWaitText(step, shouldAppear: false, out message);
                case ManualRecordingAction.OCR_ClickText:
                    return TryRunOcrClickText(step, out message);
                case ManualRecordingAction.OCR_CaptureRegion:
                    return TryRunOcrReadText(step, out message);
                case ManualRecordingAction.ScreenCapture:
                    int imageCount = GetStepImageAssets(step).Count();
                    message = imageCount + " captured image(s) available.";
                    return imageCount > 0;
                case ManualRecordingAction.None:
                    message = "No action requested.";
                    return true;
                case ManualRecordingAction.Cancel:
                    message = "Canceled recording step skipped.";
                    return true;
                default:
                    message = step.Action + " execution is not wired yet.";
                    return false;
            }
        }
        catch (Exception ex)
        {
            message = ex.Message;
            return false;
        }
    }

    private static bool ShouldActivateBeforeRun(RecordedStep step)
    {
        return step.Action != ManualRecordingAction.Wait
            && step.Action != ManualRecordingAction.WindowAction
            && step.Action != ManualRecordingAction.WaitWindowAppear
            && step.Action != ManualRecordingAction.WaitWindowDisappear
            && GetActivateTarget(step);
    }

    private bool TryRunWindowWait(RecordedStep step, bool shouldAppear, out string message)
    {
        RecordedWinTarget? target = GetStepTarget(step);
        if (target is null)
        {
            message = "Window wait needs a recorded target.";
            return false;
        }

        int timeout = ParseIntParameter(step, TimeoutMillisecondsParameter, 30000);
        if (shouldAppear)
        {
            DateTime deadline = DateTime.UtcNow.AddMilliseconds(Math.Max(0, timeout));
            do
            {
                if (RuntimeWindowResolver.TryFind(target, out RecordedWindowSnapshot topWindow, out _))
                {
                    target.LastKnownTopWindowHandle = topWindow.HandleValue;
                    target.LastKnownProcessId = topWindow.ProcessId;
                    target.LastKnownBounds = topWindow.Bounds;
                    message = "Window target '" + target.Name + "' appeared.";
                    return true;
                }

                if (timeout <= 0)
                {
                    break;
                }

                AutoWin.AW.Sleep(100);
            }
            while (DateTime.UtcNow < deadline);

            message = "Timed out waiting for window target '" + target.Name + "' to appear.";
            return false;
        }

        long hwnd = target.LastKnownTopWindowHandle;
        if (!WinWindow.IsWindowHandle(hwnd))
        {
            if (!RuntimeWindowResolver.TryFind(target, out RecordedWindowSnapshot currentWindow, out _))
            {
                message = "Window target '" + target.Name + "' is already absent.";
                return true;
            }

            hwnd = currentWindow.HandleValue;
            target.LastKnownTopWindowHandle = hwnd;
            target.LastKnownProcessId = currentWindow.ProcessId;
            target.LastKnownBounds = currentWindow.Bounds;
        }

        bool disappeared = WinWindow.WaitWindowDisappear(hwnd, timeout);
        message = disappeared
            ? "Window target '" + target.Name + "' disappeared."
            : "Timed out waiting for window target '" + target.Name + "' to disappear.";
        return disappeared;
    }

    private bool TryActivateStepTarget(RecordedStep step, out string message)
    {
        if (!TryResolveStepTargetWindow(step, out RecordedWindowSnapshot topWindow, out _, out message))
        {
            message = "Could not resolve target window to activate for " + step.Action + ". " + message;
            return false;
        }

        _ = WinWindow.RequestForeground(topWindow.HandleValue);
        message = "";
        return true;
    }

    private bool TryRunImageAction(RecordedStep step, out string message)
    {
        if (!TryResolveStepTargetWindow(step, out RecordedWindowSnapshot topWindow, out _, out message))
        {
            return false;
        }

        if (!step.Parameters.TryGetValue(ImageSetIdParameter, out string? idText)
            || !Guid.TryParse(idText, out Guid id)
            || this.Recording.FindImageSet(id) is not RecordedImageSet recordedSet)
        {
            message = "ImageAction needs an image set.";
            return false;
        }

        ImageSet imageSet = RecordedImageValueFactory.Create(this.Recording, recordedSet);
        object imageValue = SelectImageValue(step, imageSet);

        bool useSearchArea = GetBoolParameter(step, UseSearchAreaParameter, false);
        int startX = useSearchArea ? ParseIntParameter(step, SearchAreaXParameter, 0) : 0;
        int startY = useSearchArea ? ParseIntParameter(step, SearchAreaYParameter, 0) : 0;
        int width = useSearchArea ? ParseIntParameter(step, SearchAreaWidthParameter, 0) : 0;
        int height = useSearchArea ? ParseIntParameter(step, SearchAreaHeightParameter, 0) : 0;
        ImageActionMode mode = TryGetImageActionMode(step);
        int timeout = ParseIntParameter(
            step,
            TimeoutMillisecondsParameter,
            mode is ImageActionMode.WaitAppear or ImageActionMode.WaitDisappear ? 30000 : 0);
        if (mode == ImageActionMode.WaitDisappear)
        {
            bool disappeared = imageValue switch
            {
                ImageSet candidateSet => WinScreen.WaitForImageDisappear(topWindow.HandleValue, candidateSet, ImageSearchPriority.TopThenLeft, startX, startY, width, height, timeout),
                ImageValue image => WinScreen.WaitForImageDisappear(topWindow.HandleValue, image, ImageSearchPriority.TopThenLeft, startX, startY, width, height, timeout),
                _ => true
            };
            message = disappeared
                ? "ImageAction WaitDisappear completed for '" + recordedSet.Name + "'."
                : "ImageAction WaitDisappear timed out for '" + recordedSet.Name + "'.";
            return disappeared;
        }

        FindImageResult result = imageValue switch
        {
            ImageSet candidateSet => WinScreen.FindImage(topWindow.HandleValue, candidateSet, ImageSearchPriority.TopThenLeft, startX, startY, width, height, timeout),
            ImageValue image => WinScreen.FindImage(topWindow.HandleValue, image, ImageSearchPriority.TopThenLeft, startX, startY, width, height, timeout),
            _ => FindImageResult.NotFound
        };
        if (!result.Found)
        {
            message = "ImageAction could not find image set '" + recordedSet.Name + "'.";
            return false;
        }

        if (mode == ImageActionMode.WaitAppear)
        {
            message = "ImageAction WaitAppear matched '" + recordedSet.Name + "'.";
            return true;
        }

        int x = topWindow.Bounds.X + result.X + ParseIntParameter(step, ClickImageOffsetXParameter, 0);
        int y = topWindow.Bounds.Y + result.Y + ParseIntParameter(step, ClickImageOffsetYParameter, 0);
        switch (mode)
        {
            case ImageActionMode.RightClick:
                WinMouse.RightClick(x, y);
                break;
            case ImageActionMode.DoubleClick:
                WinMouse.DoubleClick(x, y);
                break;
            case ImageActionMode.Move:
                WinMouse.Move(x, y);
                break;
            case ImageActionMode.LeftDown:
                WinMouse.LeftDown(x, y);
                break;
            case ImageActionMode.LeftUp:
                WinMouse.LeftUp(x, y);
                break;
            default:
                WinMouse.LeftClick(x, y);
                break;
        }

        message = "ImageAction " + mode + " matched "
            + (string.IsNullOrWhiteSpace(result.MatchedVariantLabel) ? recordedSet.Name : result.MatchedVariantLabel)
            + " at " + result.X + ", " + result.Y + ".";
        return true;
    }

    private bool TryRunFindImage(RecordedStep step, out string message)
    {
        if (!TryResolveStepTargetWindow(step, out RecordedWindowSnapshot topWindow, out _, out message))
        {
            return false;
        }

        if (!step.Parameters.TryGetValue(ImageSetIdParameter, out string? idText)
            || !Guid.TryParse(idText, out Guid id)
            || this.Recording.FindImageSet(id) is not RecordedImageSet recordedSet)
        {
            message = "FindImage needs an image set.";
            return false;
        }

        ImageSet imageSet = RecordedImageValueFactory.Create(this.Recording, recordedSet);
        object imageValue = SelectImageValue(step, imageSet);

        bool useSearchArea = GetBoolParameter(step, UseSearchAreaParameter, false);
        int startX = useSearchArea ? ParseIntParameter(step, SearchAreaXParameter, 0) : 0;
        int startY = useSearchArea ? ParseIntParameter(step, SearchAreaYParameter, 0) : 0;
        int width = useSearchArea ? ParseIntParameter(step, SearchAreaWidthParameter, 0) : 0;
        int height = useSearchArea ? ParseIntParameter(step, SearchAreaHeightParameter, 0) : 0;
        int timeout = ParseIntParameter(step, TimeoutMillisecondsParameter, 30000);
        FindImageResult result = imageValue switch
        {
            ImageSet candidateSet => WinScreen.FindImage(topWindow.HandleValue, candidateSet, ImageSearchPriority.TopThenLeft, startX, startY, width, height, timeout),
            ImageValue image => WinScreen.FindImage(topWindow.HandleValue, image, ImageSearchPriority.TopThenLeft, startX, startY, width, height, timeout),
            _ => FindImageResult.NotFound
        };

        message = result.Found
            ? "FindImage matched '" + recordedSet.Name + "' at " + result.X + ", " + result.Y + "."
            : "FindImage could not find image set '" + recordedSet.Name + "'.";
        return result.Found;
    }

    private bool TryRunOcrReadText(RecordedStep step, out string message)
    {
        if (!TryReadOcrSource(step, out RecordedImageAsset? asset, out OcrResult? result, out string text, out message))
        {
            return false;
        }

        string diagnostic = BuildOcrDiagnostic(asset, result, text);
        step.Parameters[OcrReadTextParameter] = text;
        step.Parameters[OcrReadDiagnosticParameter] = diagnostic;

        step.Notes = string.IsNullOrWhiteSpace(text) ? diagnostic : text;
        message = diagnostic;
        return true;
    }

    private bool TryRunMouseAction(RecordedStep step, out string message)
    {
        if (!TryResolveMousePoint(step, GetPointForMode(step.Context, step.CoordinateMode), out AutomationPoint point, out message))
        {
            return false;
        }

        switch (step.Action)
        {
            case ManualRecordingAction.MouseMove:
                WinMouse.Move(point.X, point.Y);
                break;
            case ManualRecordingAction.MouseLeftClick:
                WinMouse.LeftClick(point.X, point.Y);
                break;
            case ManualRecordingAction.MouseRightClick:
                WinMouse.RightClick(point.X, point.Y);
                break;
            case ManualRecordingAction.MouseMiddleClick:
                WinMouse.MiddleClick(point.X, point.Y);
                break;
            case ManualRecordingAction.MouseDoubleClick:
                WinMouse.DoubleClick(point.X, point.Y);
                break;
            case ManualRecordingAction.MouseLeftDown:
                WinMouse.LeftDown(point.X, point.Y);
                break;
            case ManualRecordingAction.MouseLeftUp:
                WinMouse.LeftUp(point.X, point.Y);
                break;
            case ManualRecordingAction.MouseRightDown:
                WinMouse.RightDown(point.X, point.Y);
                break;
            case ManualRecordingAction.MouseRightUp:
                WinMouse.RightUp(point.X, point.Y);
                break;
            default:
                message = step.Action + " is not a mouse action.";
                return false;
        }

        message = step.Action + " at " + FormatPoint(point) + ".";
        return true;
    }

    private bool TryRunMouseDrag(RecordedStep step, out string message)
    {
        AutomationPoint recordedStart = new(
            ParseIntParameter(step, DragStartXParameter, GetPointForMode(step.Context, step.CoordinateMode).X),
            ParseIntParameter(step, DragStartYParameter, GetPointForMode(step.Context, step.CoordinateMode).Y));
        AutomationPoint recordedEnd = new(
            ParseIntParameter(step, DragEndXParameter, GetPointForMode(step.EndContext ?? step.Context, step.CoordinateMode).X),
            ParseIntParameter(step, DragEndYParameter, GetPointForMode(step.EndContext ?? step.Context, step.CoordinateMode).Y));
        if (!TryResolveMousePoint(step, recordedStart, out AutomationPoint start, out message)
            || !TryResolveMousePoint(step, recordedEnd, out AutomationPoint end, out message))
        {
            return false;
        }

        WinMouse.Drag(
            start.X,
            start.Y,
            end.X,
            end.Y,
            ParseIntParameter(step, DragSpeedParameter, DefaultDragSpeedPixelsPerSecond),
            CoordinateMode.Screen);
        message = "MouseDrag from " + FormatPoint(start) + " to " + FormatPoint(end) + ".";
        return true;
    }

    private bool TryResolveMousePoint(RecordedStep step, AutomationPoint recordedPoint, out AutomationPoint screenPoint, out string message)
    {
        if (step.CoordinateMode == CoordinateMode.Screen)
        {
            screenPoint = recordedPoint;
            message = "";
            return true;
        }

        if (!TryResolveStepTargetWindow(step, out RecordedWindowSnapshot topWindow, out RecordedWindowSnapshot? childWindow, out _))
        {
            screenPoint = recordedPoint;
            message = "Could not resolve target window for " + step.Action + ".";
            return false;
        }

        AutomationRect bounds = topWindow.Bounds;
        if (CoordinateModeGeometry.IsChildWindow(step.CoordinateMode))
        {
            RecordedWindowSnapshot? recordedChild = step.Context.ChildWindow;
            if (recordedChild is null)
            {
                screenPoint = recordedPoint;
                message = "No recorded child window is available for " + step.CoordinateMode + ".";
                return false;
            }

            bool childWasTopWindow = step.Context.TopWindow?.HandleValue == recordedChild.HandleValue;
            if (childWasTopWindow)
            {
                bounds = topWindow.Bounds;
            }
            else if (RuntimeWindowResolver.TryFindChild(topWindow.HandleValue, recordedChild, out RecordedWindowSnapshot liveChild))
            {
                bounds = liveChild.Bounds;
            }
            else
            {
                screenPoint = recordedPoint;
                message = "Could not resolve recorded child window '"
                    + (recordedChild.Title ?? recordedChild.ClassName ?? "child")
                    + "' for "
                    + step.Action
                    + ".";
                return false;
            }
        }

        screenPoint = CoordinateModeGeometry.ResolveToScreen(recordedPoint, bounds, step.CoordinateMode);
        message = "";
        return true;
    }

    private bool TryRunOcrAssertText(RecordedStep step, out string message)
    {
        if (!TryReadOcrSource(step, out RecordedImageAsset? asset, out OcrResult? result, out string text, out message))
        {
            return false;
        }

        string target = GetParameter(step, OcrTextParameter);
        if (string.IsNullOrWhiteSpace(target))
        {
            message = "OCR_AssertText needs Text.";
            return false;
        }

        bool matched = TextMatches(text, target, TryGetOcrMatchMode(step))
            || TryFindOcrTextBox(result, target, TryGetOcrMatchMode(step), out _);
        message = matched
            ? "OCR assertion passed for '" + target + "' in " + asset.Name + "."
            : "OCR assertion failed for '" + target + "'. Read: " + SummarizeText(text);
        step.Parameters[OcrReadTextParameter] = text;
        step.Parameters[OcrReadDiagnosticParameter] = message;
        return matched;
    }

    private bool TryRunOcrWaitText(RecordedStep step, bool shouldAppear, out string message)
    {
        string target = GetParameter(step, OcrTextParameter);
        if (string.IsNullOrWhiteSpace(target))
        {
            message = step.Action + " needs Text.";
            return false;
        }

        int timeout = ParseIntParameter(step, TimeoutMillisecondsParameter, 3000);
        DateTime deadline = DateTime.Now.AddMilliseconds(Math.Max(0, timeout));
        string lastText = "";
        do
        {
            if (!TryReadOcrSource(step, out _, out OcrResult? result, out string text, out message))
            {
                return false;
            }

            lastText = text;
            bool matched = TextMatches(text, target, TryGetOcrMatchMode(step))
                || TryFindOcrTextBox(result, target, TryGetOcrMatchMode(step), out _);
            if (matched == shouldAppear)
            {
                message = shouldAppear
                    ? "OCR text appeared: '" + target + "'."
                    : "OCR text disappeared: '" + target + "'.";
                step.Parameters[OcrReadTextParameter] = text;
                step.Parameters[OcrReadDiagnosticParameter] = message;
                return true;
            }

            Thread.Sleep(250);
        }
        while (DateTime.Now < deadline);

        message = shouldAppear
            ? "Timed out waiting for OCR text '" + target + "'. Last read: " + SummarizeText(lastText)
            : "Timed out waiting for OCR text to disappear '" + target + "'. Last read: " + SummarizeText(lastText);
        step.Parameters[OcrReadDiagnosticParameter] = message;
        return false;
    }

    private bool TryRunOcrClickText(RecordedStep step, out string message)
    {
        string target = GetParameter(step, OcrTextParameter);
        if (string.IsNullOrWhiteSpace(target))
        {
            message = "OCR_ClickText needs Text.";
            return false;
        }

        if (!TryReadOcrSource(step, out RecordedImageAsset? asset, out OcrResult? result, out string text, out message))
        {
            return false;
        }

        if (!TryFindOcrTextBox(result, target, TryGetOcrMatchMode(step), out OcrTextBox match))
        {
            message = "OCR_ClickText did not find '" + target + "'. Read: " + SummarizeText(text);
            step.Parameters[OcrReadTextParameter] = text;
            step.Parameters[OcrReadDiagnosticParameter] = message;
            return false;
        }

        AutomationPoint screenPoint = GetOcrClickScreenPoint(
            asset,
            match,
            TryGetOcrClickPoint(step),
            ParseIntParameter(step, OcrClickOffsetXParameter, 0),
            ParseIntParameter(step, OcrClickOffsetYParameter, 0));
        WinMouse.LeftClick(screenPoint.X, screenPoint.Y);
        message = "OCR clicked '" + match.Text + "' at " + FormatPoint(screenPoint) + ".";
        step.Parameters[OcrReadTextParameter] = text;
        step.Parameters[OcrReadDiagnosticParameter] = message;
        return true;
    }

    private static bool TryFindOcrTextBox(OcrResult result, string target, TextMatchMode mode, out OcrTextBox match)
    {
        foreach (OcrTextBox box in result.TextBoxes)
        {
            if (TextMatches(box.Text, target, mode))
            {
                match = box;
                return true;
            }
        }

        int maxWords = Math.Min(12, result.TextBoxes.Count);
        for (int start = 0; start < result.TextBoxes.Count; start++)
        {
            for (int count = 2; count <= maxWords && start + count <= result.TextBoxes.Count; count++)
            {
                List<OcrTextBox> boxes = result.TextBoxes.Skip(start).Take(count).ToList();
                string phrase = string.Join(" ", boxes.Select(box => box.Text));
                if (TextMatches(phrase, target, mode))
                {
                    match = UnionTextBoxes(phrase, boxes);
                    return true;
                }
            }
        }

        match = new OcrTextBox();
        return false;
    }

    private static OcrTextBox UnionTextBoxes(string text, List<OcrTextBox> boxes)
    {
        int left = boxes.Min(box => box.Bounds.Left);
        int top = boxes.Min(box => box.Bounds.Top);
        int right = boxes.Max(box => box.Bounds.Right);
        int bottom = boxes.Max(box => box.Bounds.Bottom);
        return new OcrTextBox
        {
            Text = text,
            Bounds = new AutomationRect(left, top, right - left, bottom - top),
            Confidence = boxes.Min(box => box.Confidence)
        };
    }

    private bool TryReadOcrSource(
        RecordedStep step,
        out RecordedImageAsset asset,
        out OcrResult result,
        out string text,
        out string message)
    {
        asset = GetLiveOcrImageAsset(step) ?? GetSelectedOcrImageAsset(step)!;
        if (asset is null)
        {
            result = new OcrResult();
            text = "";
            message = step.Action + " needs a captured OCR/image asset. Record OCR_CaptureRegion or ScreenCapture first, then attach/cycle the image.";
            return false;
        }

        result = WinOcr.Read(new OcrRequest
        {
            ImageBytes = asset.Bytes,
            LanguageTag = "en-US",
            RegionMode = OcrRegionMode.ImageAnchorRegion,
            Region = asset.SourceTopWindowRegion
        });
        text = result.Text.Trim();
        if (string.IsNullOrWhiteSpace(text) && result.TextBoxes.Count > 0)
        {
            text = string.Join(" ", result.TextBoxes.Select(box => box.Text)).Trim();
        }

        message = "";
        return true;
    }

    private RecordedImageAsset? GetLiveOcrImageAsset(RecordedStep step)
    {
        if (!TryGetOcrRegion(step, out AutomationRect topRegion))
        {
            return null;
        }

        if (!TryResolveStepTargetWindow(step, out RecordedWindowSnapshot topWindow, out _, out _))
        {
            return null;
        }

        AutomationRect screenRegion = new(
            topWindow.Bounds.X + topRegion.X,
            topWindow.Bounds.Y + topRegion.Y,
            topRegion.Width,
            topRegion.Height);
        if (screenRegion.Width <= 0 || screenRegion.Height <= 0)
        {
            return null;
        }

        byte[] bytes = ScreenCaptureService.CapturePng(screenRegion);
        return new RecordedImageAsset
        {
            Name = "LiveOCR_" + step.Number,
            Bytes = bytes,
            Width = screenRegion.Width,
            Height = screenRegion.Height,
            SourceStepId = step.Id,
            Role = "LiveOCR",
            SourceScreenRegion = screenRegion,
            SourceTopWindowRegion = topRegion
        };
    }

    private static bool TryGetOcrRegion(RecordedStep step, out AutomationRect region)
    {
        int x = ParseIntParameter(step, OcrRegionXParameter, 0);
        int y = ParseIntParameter(step, OcrRegionYParameter, 0);
        int width = ParseIntParameter(step, OcrRegionWidthParameter, 0);
        int height = ParseIntParameter(step, OcrRegionHeightParameter, 0);
        region = new AutomationRect(x, y, width, height);
        return width > 0 && height > 0;
    }

    private static AutomationPoint GetOcrClickScreenPoint(
        RecordedImageAsset asset,
        OcrTextBox box,
        OcrClickPoint clickPoint,
        int customOffsetX,
        int customOffsetY)
    {
        AutomationRect source = asset.SourceScreenRegion ?? asset.SourceTopWindowRegion ?? AutomationRect.Empty;
        int x = clickPoint switch
        {
            OcrClickPoint.Left => box.Bounds.Left + 2,
            OcrClickPoint.Right => box.Bounds.Right - 2,
            OcrClickPoint.CustomOffset => box.Bounds.Left + customOffsetX,
            _ => box.Bounds.Left + box.Bounds.Width / 2
        };
        int y = clickPoint == OcrClickPoint.CustomOffset
            ? box.Bounds.Top + customOffsetY
            : box.Bounds.Top + box.Bounds.Height / 2;
        return new AutomationPoint(source.X + x, source.Y + y);
    }

    private static bool TextMatches(string candidate, string pattern, TextMatchMode mode)
    {
        if (mode == TextMatchMode.Ignore)
        {
            return true;
        }

        if (string.IsNullOrWhiteSpace(candidate) || string.IsNullOrWhiteSpace(pattern))
        {
            return false;
        }

        return mode switch
        {
            TextMatchMode.Exact => string.Equals(candidate.Trim(), pattern.Trim(), StringComparison.OrdinalIgnoreCase),
            TextMatchMode.StartsWith => candidate.Trim().StartsWith(pattern.Trim(), StringComparison.OrdinalIgnoreCase),
            TextMatchMode.RegularExpression => System.Text.RegularExpressions.Regex.IsMatch(candidate, pattern, System.Text.RegularExpressions.RegexOptions.IgnoreCase),
            _ => candidate.Contains(pattern, StringComparison.OrdinalIgnoreCase)
        };
    }

    private static string BuildOcrDiagnostic(RecordedImageAsset asset, OcrResult result, string text)
    {
        if (!string.IsNullOrWhiteSpace(text))
        {
            return "OCR read "
                + result.TextBoxes.Count
                + " word(s) from "
                + asset.Name
                + " ("
                + asset.Width
                + "x"
                + asset.Height
                + "): "
                + SummarizeText(text);
        }

        return "OCR read no text from "
            + asset.Name
            + " ("
            + asset.Width
            + "x"
            + asset.Height
            + "). Words=0. Try capturing a larger region, prefer non-highlighted image, or zoom the source text.";
    }

    private RecordedImageAsset? GetSelectedOcrImageAsset(RecordedStep step)
    {
        RecordedImageSet? set = GetStepImageSet(step);
        if (set is null || set.Variants.Count == 0)
        {
            return null;
        }

        ImageAssetSelectionMode selection = TryGetImageSelection(step);
        string? selectedLabel = GetSelectedImageVariantLabel(step);
        RecordedImageVariant? variant = selection switch
        {
            ImageAssetSelectionMode.SpecificVariant => set.Variants.FirstOrDefault(candidate =>
                string.Equals(candidate.Label, selectedLabel, StringComparison.OrdinalIgnoreCase)),
            _ => set.Variants.FirstOrDefault(candidate =>
                    string.Equals(candidate.Label, set.PreferredLabel, StringComparison.OrdinalIgnoreCase))
                ?? set.Variants.FirstOrDefault()
        };
        return variant is null ? null : this.Recording.FindImageAsset(variant.AssetId);
    }

    private static object SelectImageValue(RecordedStep step, ImageSet imageSet)
    {
        ImageAssetSelectionMode selection = TryGetImageSelection(step);
        if (selection == ImageAssetSelectionMode.AllVariants)
        {
            return imageSet;
        }

        if (selection == ImageAssetSelectionMode.SpecificVariant)
        {
            string? label = GetSelectedImageVariantLabel(step);
            return imageSet.GetVariant(label ?? "")?.Image ?? imageSet.Preferred;
        }

        return imageSet.Preferred;
    }

    private static string SummarizeText(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return "(no text)";
        }

        string oneLine = text.ReplaceLineEndings(" ");
        return oneLine.Length <= 160 ? oneLine : oneLine[..160] + "...";
    }

    private bool TryRunWindowAction(RecordedStep step, out string message)
    {
        if (!TryResolveStepTargetWindow(step, out RecordedWindowSnapshot topWindow, out _, out message))
        {
            message = "Could not resolve target window for WindowAction. " + message;
            return false;
        }

        long hwnd = topWindow.HandleValue;
        WindowActionMode mode = TryGetWindowActionMode(step);
        bool requested;
        if (mode == WindowActionMode.Activate)
        {
            // Windows may return false even when the foreground request succeeds. A resolved
            // target plus the configured settling interval is sufficient for recorded runs.
            _ = WinWindow.RequestForeground(hwnd);
            requested = true;
        }
        else
        {
            requested = mode switch
            {
                WindowActionMode.TopMost => WinWindow.SetTopMost(hwnd, true),
                WindowActionMode.NotTopMost => WinWindow.SetTopMost(hwnd, false),
                WindowActionMode.Maximize => WinWindow.Maximize(hwnd),
                WindowActionMode.Minimize => WinWindow.Minimize(hwnd),
                WindowActionMode.Iconize => WinWindow.Iconize(hwnd),
                WindowActionMode.Restore => WinWindow.Restore(hwnd),
                WindowActionMode.Hide => WinWindow.Hide(hwnd),
                WindowActionMode.Show => WinWindow.Show(hwnd),
                WindowActionMode.Close => WinWindow.Close(hwnd),
                _ => false
            };
        }

        message = requested
            ? "Window " + mode + " requested."
            : "Window " + mode + " request failed.";
        return requested;
    }

    private bool TryRunWindowGeometry(RecordedStep step, bool resize, out string message)
    {
        if (!TryResolveStepTargetWindow(step, out RecordedWindowSnapshot topWindow, out _, out message))
        {
            message = "Could not resolve target window for " + step.Action + ". " + message;
            return false;
        }

        bool requested = resize
            ? WinWindow.Resize(
                topWindow.HandleValue,
                ParseIntParameter(step, WindowWidthParameter, topWindow.Bounds.Width),
                ParseIntParameter(step, WindowHeightParameter, topWindow.Bounds.Height))
            : WinWindow.Move(
                topWindow.HandleValue,
                ParseIntParameter(step, WindowXParameter, topWindow.Bounds.X),
                ParseIntParameter(step, WindowYParameter, topWindow.Bounds.Y));
        message = requested
            ? "Window " + (resize ? "resize" : "move") + " requested."
            : "Window " + (resize ? "resize" : "move") + " request failed.";
        return requested;
    }

    private void InsertSendKeyToken_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not System.Windows.Controls.Button button)
        {
            return;
        }

        string token = Convert.ToString(button.Tag) ?? "";
        int start = this.txtKeyboardInput.SelectionStart;
        this.txtKeyboardInput.Text = this.txtKeyboardInput.Text.Insert(start, token);
        this.txtKeyboardInput.SelectionStart = start + token.Length;
        this.txtKeyboardInput.Focus();
    }

    private static int ParseIntParameter(RecordedStep step, string name, int fallback)
    {
        return int.TryParse(GetParameter(step, name), out int value) ? value : fallback;
    }

    private static bool GetBoolParameter(RecordedStep step, string name, bool fallback)
    {
        return step.Parameters.TryGetValue(name, out string? value) && bool.TryParse(value, out bool parsed)
            ? parsed
            : fallback;
    }

    private void StopManualRecording(string status)
    {
        if (this.hotkeyHook is not null)
        {
            this.hotkeyHook.CaptureOrCommitRequested -= HotkeyHook_CaptureOrCommitRequested;
            this.hotkeyHook.NextActionRequested -= HotkeyHook_NextActionRequested;
            this.hotkeyHook.PreviousActionRequested -= HotkeyHook_PreviousActionRequested;
            this.hotkeyHook.Dispose();
            this.hotkeyHook = null;
        }

        if (this.mouseWheelHook is not null)
        {
            this.mouseWheelHook.WheelDownRequested -= MouseWheelHook_WheelDownRequested;
            this.mouseWheelHook.WheelUpRequested -= MouseWheelHook_WheelUpRequested;
            this.mouseWheelHook.Dispose();
            this.mouseWheelHook = null;
        }

        if (this.overlayWindow is not null)
        {
            this.overlayWindow.Close();
            this.overlayWindow = null;
        }

        this.manualRecorder = null;
        this.btnRecordToggle.Content = "Record";
        if (!string.IsNullOrWhiteSpace(status))
        {
            this.txtStatus.Text = status;
        }
    }

    private void StopAutomaticRecording()
    {
        this.automaticFlushTimer?.Stop();
        if (this.automaticFlushTimer is not null)
        {
            this.automaticFlushTimer.Tick -= AutomaticFlushTimer_Tick;
            this.automaticFlushTimer = null;
        }

        this.automaticRecorder?.Flush();
        this.automaticRecorder = null;
        if (this.automaticInputHook is not null)
        {
            this.automaticInputHook.MouseInput -= AutomaticInputHook_MouseInput;
            this.automaticInputHook.KeyboardInput -= AutomaticInputHook_KeyboardInput;
            this.automaticInputHook.Dispose();
            this.automaticInputHook = null;
        }
    }

    private void StopRecording(string status)
    {
        StopAutomaticRecording();
        StopManualRecording(status);
        this.btnRecordToggle.Content = "Record";
    }

    private sealed record StepImageDisplayItem(BitmapImage? Thumbnail, string Description);

    private sealed record ImageSelectionOption(
        string DisplayName,
        ImageAssetSelectionMode Mode,
        string? VariantLabel)
    {
        public override string ToString() => this.DisplayName;
    }
}

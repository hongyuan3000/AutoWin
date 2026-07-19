namespace WinAutomator.Recording;

using System.Globalization;
using System.Text.RegularExpressions;
using AutoWin.ReflectionScript;
using WinAutomator.Scripting;

public enum RecordingValidationSeverity
{
    Info,
    Warning,
    Error
}

public sealed record RecordingValidationIssue(
    RecordingValidationSeverity Severity,
    string Code,
    string Message,
    Guid? StepId = null,
    int? StepNumber = null)
{
    public override string ToString()
    {
        string location = this.StepNumber is int number ? "Step " + number + ": " : "";
        return this.Severity + " " + this.Code + " - " + location + this.Message;
    }
}

public sealed class RecordingValidationResult
{
    public List<RecordingValidationIssue> Issues { get; } = [];

    public bool IsValid => this.ErrorCount == 0;

    public int ErrorCount => this.Issues.Count(issue => issue.Severity == RecordingValidationSeverity.Error);

    public int WarningCount => this.Issues.Count(issue => issue.Severity == RecordingValidationSeverity.Warning);

    public string Summary => this.ErrorCount + " error(s), " + this.WarningCount + " warning(s)";
}

public static class RecordedAutomationValidator
{
    public static RecordingValidationResult Validate(RecordedAutomation recording, string? imagePropertyReceiver = null)
    {
        ArgumentNullException.ThrowIfNull(recording);
        RecordingValidationResult result = new();

        ValidateTargets(recording, result);
        ValidateImages(recording, result);
        ValidateSteps(recording, result);
        ValidateGeneratedScript(recording, imagePropertyReceiver, result);

        if (recording.Steps.Count == 0)
        {
            Add(result, RecordingValidationSeverity.Warning, "REC001", "The recording has no steps.");
        }

        return result;
    }

    private static void ValidateTargets(RecordedAutomation recording, RecordingValidationResult result)
    {
        foreach (IGrouping<string, RecordedWinTarget> duplicate in recording.WinTargets
                     .GroupBy(target => target.Name, StringComparer.Ordinal)
                     .Where(group => group.Count() > 1))
        {
            Add(result, RecordingValidationSeverity.Error, "TGT001", "Target name '" + duplicate.Key + "' is duplicated.");
        }

        foreach (RecordedWinTarget target in recording.WinTargets)
        {
            if (string.IsNullOrWhiteSpace(target.Name)
                || !string.Equals(target.Name, WinTargetNameSuggester.ToIdentifier(target.Name), StringComparison.Ordinal))
            {
                Add(result, RecordingValidationSeverity.Error, "TGT002", "Target name '" + target.Name + "' is not a valid script identifier.");
            }

            ValidateRegex(result, target.Selector.TopWindowTitle, target.Selector.TopWindowTitleMatchMode, "top-window title for " + target.Name);
            ValidateRegex(result, target.Selector.TopWindowClassName, target.Selector.TopWindowClassNameMatchMode, "top-window class for " + target.Name);

            if (target.Selector.TopWindowTitleMatchMode == TextMatchMode.Ignore
                && target.Selector.TopWindowClassNameMatchMode == TextMatchMode.Ignore)
            {
                Add(result, RecordingValidationSeverity.Warning, "TGT003", "Target '" + target.Name + "' has no top-window title or class matcher.");
            }
        }
    }

    private static void ValidateImages(RecordedAutomation recording, RecordingValidationResult result)
    {
        foreach (IGrouping<string, RecordedImageSet> duplicate in recording.ImageSets
                     .GroupBy(set => ImageAssetScriptReferenceBuilder.CreateSafeIdentifier(set.Name), StringComparer.Ordinal)
                     .Where(group => group.Count() > 1))
        {
            Add(result, RecordingValidationSeverity.Error, "IMG001", "Image EM name '" + duplicate.Key + "' is duplicated.");
        }

        foreach (RecordedImageAsset asset in recording.ImageAssets)
        {
            if (asset.Bytes.Length == 0 || asset.Width <= 0 || asset.Height <= 0)
            {
                Add(result, RecordingValidationSeverity.Error, "IMG002", "Image asset '" + asset.Name + "' has no usable bitmap data.");
            }
        }

        foreach (RecordedImageSet set in recording.ImageSets)
        {
            if (set.Variants.Count == 0)
            {
                Add(result, RecordingValidationSeverity.Error, "IMG003", "Image set '" + set.Name + "' has no variants.");
            }

            foreach (RecordedImageVariant variant in set.Variants)
            {
                if (recording.FindImageAsset(variant.AssetId) is null)
                {
                    Add(result, RecordingValidationSeverity.Error, "IMG004", "Image set '" + set.Name + "' refers to a missing " + variant.Label + " image.");
                }
            }

            foreach (IGrouping<string, RecordedImageVariant> duplicate in set.Variants
                         .GroupBy(variant => variant.Label, StringComparer.OrdinalIgnoreCase)
                         .Where(group => group.Count() > 1))
            {
                Add(result, RecordingValidationSeverity.Error, "IMG005", "Image set '" + set.Name + "' has duplicate variant label '" + duplicate.Key + "'.");
            }

            if (!string.IsNullOrWhiteSpace(set.PreferredLabel)
                && !set.Variants.Any(variant => string.Equals(variant.Label, set.PreferredLabel, StringComparison.OrdinalIgnoreCase)))
            {
                Add(result, RecordingValidationSeverity.Error, "IMG006", "Image set '" + set.Name + "' has no preferred variant named '" + set.PreferredLabel + "'.");
            }
        }
    }

    private static void ValidateSteps(RecordedAutomation recording, RecordingValidationResult result)
    {
        foreach (IGrouping<int, RecordedStep> duplicate in recording.Steps.GroupBy(step => step.Number).Where(group => group.Count() > 1))
        {
            Add(result, RecordingValidationSeverity.Error, "STEP001", "Step number " + duplicate.Key + " is duplicated.");
        }

        foreach (RecordedStep step in recording.Steps)
        {
            if (step.Number <= 0)
            {
                AddStep(result, step, RecordingValidationSeverity.Error, "STEP002", "Step number must be positive.");
            }

            if (RequiresTarget(step) && ResolveTarget(step, recording) is null)
            {
                AddStep(result, step, RecordingValidationSeverity.Error, "STEP003", "The action has no matching target definition.");
            }

            ValidateInteger(step, result, "TimeoutMilliseconds", minimum: 0);
            if (step.Action == ManualRecordingAction.WindowResize)
            {
                ValidateInteger(step, result, "WindowWidth", minimum: 1, required: true);
                ValidateInteger(step, result, "WindowHeight", minimum: 1, required: true);
            }
            if (step.Action == ManualRecordingAction.MouseDrag)
            {
                ValidateInteger(step, result, "DragSpeedPixelsPerSecond", minimum: 1, required: true);
            }
            if (step.Action == ManualRecordingAction.WindowMove)
            {
                ValidateInteger(step, result, "WindowX", int.MinValue, required: true);
                ValidateInteger(step, result, "WindowY", int.MinValue, required: true);
            }
            if (step.Action == ManualRecordingAction.WindowAction)
            {
                ValidateEnum<WindowActionMode>(step, result, "WindowActionMode");
            }
            if (UsesImage(step.Action))
            {
                if (!TryGetImageSet(step, recording, out RecordedImageSet? imageSet))
                {
                    AddStep(result, step, RecordingValidationSeverity.Error, "STEP004", "The action has no usable image set.");
                }
                ValidateOptionalSearchArea(step, result);
                ValidateEnum<ImageAssetSelectionMode>(step, result, "ImageSelection");
                if (Get(step, "ImageSelection") == nameof(ImageAssetSelectionMode.SpecificVariant))
                {
                    string label = Get(step, "ImageVariantLabel");
                    if (string.IsNullOrWhiteSpace(label)
                        || imageSet?.Variants.Any(variant => string.Equals(variant.Label, label, StringComparison.OrdinalIgnoreCase)) != true)
                    {
                        AddStep(result, step, RecordingValidationSeverity.Error, "STEP008", "The selected image variant was not found in the image set.");
                    }
                }
                if (step.Action == ManualRecordingAction.ImageAction)
                {
                    ValidateEnum<ImageActionMode>(step, result, "ImageActionMode");
                }
            }
            if (IsOcrAction(step.Action)
                && !string.IsNullOrWhiteSpace(Get(step, "ImageSetId"))
                && !TryGetImageSet(step, recording, out _))
            {
                AddStep(result, step, RecordingValidationSeverity.Error, "STEP007", "The OCR action refers to a missing image set.");
            }
            if (RequiresOcrText(step.Action) && string.IsNullOrWhiteSpace(Get(step, "OcrText")))
            {
                AddStep(result, step, RecordingValidationSeverity.Error, "STEP005", "OCR text is required for this action.");
            }
            if (Get(step, "OcrMatchMode") == nameof(TextMatchMode.RegularExpression))
            {
                ValidateRegex(result, Get(step, "OcrText"), TextMatchMode.RegularExpression, "OCR pattern at step " + step.Number, step);
            }
            if (IsOcrAction(step.Action))
            {
                ValidateEnum<TextMatchMode>(step, result, "OcrMatchMode");
            }
            if (step.Action == ManualRecordingAction.OCR_ClickText)
            {
                ValidateEnum<WinAutomator.Ocr.OcrClickPoint>(step, result, "OcrClickPoint");
            }
            if (step.Action == ManualRecordingAction.ScreenCapture && !GetStepImageAssets(step, recording).Any())
            {
                AddStep(result, step, RecordingValidationSeverity.Warning, "STEP008", "The capture step has no saved image assets.");
            }
        }
    }

    private static void ValidateGeneratedScript(RecordedAutomation recording, string? receiver, RecordingValidationResult result)
    {
        try
        {
            string script = RecordedAutomationScriptPreviewBuilder.Build(recording, receiver);
            ReflectionScriptAnalysisResult analysis = ReflectionScriptScriptAnalyzer.Default.Analyze(script);
            foreach (ReflectionScriptIssue issue in analysis.Issues)
            {
                RecordingValidationSeverity severity = issue.Severity switch
                {
                    ReflectionScriptIssueSeverity.Error => RecordingValidationSeverity.Error,
                    ReflectionScriptIssueSeverity.Warning => RecordingValidationSeverity.Warning,
                    _ => RecordingValidationSeverity.Info
                };
                Add(result, severity, issue.Code ?? "SCRIPT", issue.DisplayMessage);
            }
        }
        catch (Exception ex)
        {
            Add(result, RecordingValidationSeverity.Error, "SCRIPT001", "Script generation failed: " + ex.Message);
        }
    }

    private static bool RequiresTarget(RecordedStep step)
    {
        return step.Action is not (ManualRecordingAction.None
            or ManualRecordingAction.Cancel
            or ManualRecordingAction.Wait
            or ManualRecordingAction.ClipboardSetText
            or ManualRecordingAction.ScreenCapture)
            && !(step.Action is ManualRecordingAction.KeyboardSendKey or ManualRecordingAction.KeyboardSendText
                && !ShouldActivate(step));
    }

    private static bool UsesImage(ManualRecordingAction action) => action is ManualRecordingAction.FindImage or ManualRecordingAction.ImageAction;

    private static bool IsOcrAction(ManualRecordingAction action) => action.ToString().StartsWith("OCR_", StringComparison.Ordinal);

    private static bool RequiresOcrText(ManualRecordingAction action) => action is ManualRecordingAction.OCR_AssertText
        or ManualRecordingAction.OCR_WaitTextAppear
        or ManualRecordingAction.OCR_WaitTextDisappear
        or ManualRecordingAction.OCR_ClickText;

    private static bool ShouldActivate(RecordedStep step)
    {
        return step.Parameters.TryGetValue(StepActivationPolicy.ActivateTargetBeforeRunParameter, out string? value)
            && bool.TryParse(value, out bool parsed)
            && parsed;
    }

    private static RecordedWinTarget? ResolveTarget(RecordedStep step, RecordedAutomation recording)
    {
        return step.TargetId is Guid id
            ? recording.WinTargets.FirstOrDefault(target => target.Id == id)
            : recording.WinTargets.FirstOrDefault(target => string.Equals(target.Name, step.DisplayTargetName, StringComparison.Ordinal));
    }

    private static bool TryGetImageSet(RecordedStep step, RecordedAutomation recording, out RecordedImageSet? set)
    {
        set = null;
        return Guid.TryParse(Get(step, "ImageSetId"), out Guid id) && (set = recording.FindImageSet(id)) is not null;
    }

    private static void ValidateOptionalSearchArea(RecordedStep step, RecordingValidationResult result)
    {
        if (bool.TryParse(Get(step, "UseSearchArea"), out bool enabled) && enabled)
        {
            ValidateInteger(step, result, "SearchAreaWidth", 1, required: true);
            ValidateInteger(step, result, "SearchAreaHeight", 1, required: true);
        }
    }

    private static void ValidateInteger(RecordedStep step, RecordingValidationResult result, string name, int minimum, bool required = false)
    {
        string value = Get(step, name);
        if (string.IsNullOrWhiteSpace(value) && !required)
        {
            return;
        }
        if (!int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed) || parsed < minimum)
        {
            AddStep(result, step, RecordingValidationSeverity.Error, "STEP006", name + " must be an integer of at least " + minimum + ".");
        }
    }

    private static void ValidateEnum<TEnum>(RecordedStep step, RecordingValidationResult result, string name)
        where TEnum : struct, Enum
    {
        string value = Get(step, name);
        if (string.IsNullOrWhiteSpace(value) || !Enum.TryParse(value, ignoreCase: false, out TEnum _))
        {
            AddStep(result, step, RecordingValidationSeverity.Error, "STEP009", name + " is not a valid " + typeof(TEnum).Name + " value.");
        }
    }

    private static IEnumerable<RecordedImageAsset> GetStepImageAssets(RecordedStep step, RecordedAutomation recording)
    {
        if (!step.Parameters.TryGetValue("ImageAssetIds", out string? ids))
        {
            yield break;
        }

        foreach (string idText in ids.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (Guid.TryParse(idText, out Guid id) && recording.FindImageAsset(id) is RecordedImageAsset asset)
            {
                yield return asset;
            }
        }
    }

    private static void ValidateRegex(RecordingValidationResult result, string? pattern, TextMatchMode mode, string description, RecordedStep? step = null)
    {
        if (mode != TextMatchMode.RegularExpression || string.IsNullOrWhiteSpace(pattern))
        {
            return;
        }
        try
        {
            _ = new Regex(pattern, RegexOptions.None, TimeSpan.FromSeconds(1));
        }
        catch (ArgumentException ex)
        {
            if (step is null)
            {
                Add(result, RecordingValidationSeverity.Error, "REGEX001", "Invalid " + description + ": " + ex.Message);
            }
            else
            {
                AddStep(result, step, RecordingValidationSeverity.Error, "REGEX001", "Invalid " + description + ": " + ex.Message);
            }
        }
    }

    private static string Get(RecordedStep step, string name) => step.Parameters.TryGetValue(name, out string? value) ? value : "";

    private static void Add(RecordingValidationResult result, RecordingValidationSeverity severity, string code, string message)
        => result.Issues.Add(new RecordingValidationIssue(severity, code, message));

    private static void AddStep(RecordingValidationResult result, RecordedStep step, RecordingValidationSeverity severity, string code, string message)
        => result.Issues.Add(new RecordingValidationIssue(severity, code, message, step.Id, step.Number));
}

namespace WinAutomator.Scripting;

using System.Globalization;
using System.Text;
using AutoWin.Display;
using WinAutomator.Api;
using WinAutomator.Ocr;
using WinAutomator.Recording;

public static class RecordedAutomationScriptPreviewBuilder
{
    private static readonly string WinWindowType = TypeLiteral(typeof(WinWindow));
    private static readonly string WinKeyboardType = TypeLiteral(typeof(WinKeyboard));
    private static readonly string WinClipboardType = TypeLiteral(typeof(WinClipboard));
    private static readonly string WinScreenType = TypeLiteral(typeof(WinScreen));
    private static readonly string WinOcrType = TypeLiteral(typeof(WinOcr));
    private static readonly string CoordinateModeType = TypeLiteral(typeof(CoordinateMode));
    private static readonly string TextMatchModeType = TypeLiteral(typeof(TextMatchMode));
    private static readonly string ImageSearchPriorityType = TypeLiteral(typeof(ImageSearchPriority));
    private static readonly string OcrClickPointType = TypeLiteral(typeof(OcrClickPoint));

    public static string Build(RecordedAutomation recording, string? imagePropertyReceiver = null)
    {
        ArgumentNullException.ThrowIfNull(recording);

        StringBuilder builder = new();
        builder.AppendLine("// WinAutomator ReflectionScript");
        builder.AppendLine("// Converted from recording " + recording.Id.ToString("D"));
        builder.AppendLine("// Targets are acquired once, then reused by hwnd-backed WinTarget variables.");
        builder.AppendLine();

        if (string.IsNullOrWhiteSpace(imagePropertyReceiver))
        {
            AppendImageAssets(builder, recording);
        }
        AppendTargets(builder, recording);
        AppendSteps(builder, recording, imagePropertyReceiver);

        return builder.ToString().TrimEnd();
    }

    private static void AppendImageAssets(StringBuilder builder, RecordedAutomation recording)
    {
        foreach (RecordedImageSet set in recording.ImageSets)
        {
            string name = ImageAssetScriptReferenceBuilder.CreateSafeIdentifier(set.Name);
            builder.Append(name).Append(" = ").Append(WinScreenType).Append(".ImageSetFromBase64(")
                .Append(Quote(set.Name)).Append(", ").Append(Quote(set.PreferredLabel));
            foreach (RecordedImageVariant variant in set.Variants)
            {
                if (recording.FindImageAsset(variant.AssetId) is not RecordedImageAsset variantAsset)
                {
                    continue;
                }

                builder.Append(", ").Append(Quote(variant.Label))
                    .Append(", ").Append(Quote(variantAsset.ToBase64()))
                    .Append(", ").Append(Quote(variantAsset.Width.ToString(CultureInfo.InvariantCulture)))
                    .Append(", ").Append(Quote(variantAsset.Height.ToString(CultureInfo.InvariantCulture)));
            }
            builder.AppendLine(")");
        }

        if (recording.ImageSets.Count > 0)
        {
            builder.AppendLine();
        }
    }

    private static void AppendTargets(StringBuilder builder, RecordedAutomation recording)
    {
        foreach (RecordedWinTarget target in recording.WinTargets)
        {
            WindowSelector selector = target.Selector;
            builder.Append(target.Name)
                .Append(" = ")
                .Append(WinWindowType)
                .Append(".DefineWindow(")
                .Append(Quote(target.Name))
                .Append(", ")
                .Append(NullableQuote(selector.TopWindowTitle))
                .Append(", ")
                .Append(EnumValue(TextMatchModeType, selector.TopWindowTitleMatchMode))
                .Append(", ")
                .Append(NullableQuote(selector.TopWindowClassName))
                .Append(", ")
                .Append(EnumValue(TextMatchModeType, selector.TopWindowClassNameMatchMode))
                .Append(", 3000")
                .AppendLine(")");
        }

        if (recording.WinTargets.Count > 0)
        {
            builder.AppendLine();
        }
    }

    private static void AppendSteps(StringBuilder builder, RecordedAutomation recording, string? imagePropertyReceiver)
    {
        foreach (RecordedStep step in recording.Steps.OrderBy(step => step.Number))
        {
            string script = FormatStep(step, recording, imagePropertyReceiver);
            if (!string.IsNullOrWhiteSpace(script))
            {
                builder.AppendLine("// Step " + step.Number + ": " + step.Action);
                builder.AppendLine("try {");
                foreach (string line in script.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n'))
                {
                    builder.Append("    ").AppendLine(line);
                }
                builder.AppendLine("} catch stepError" + step.Number + " {");
                builder.Append("    throw ")
                    .Append(Quote("Recording " + recording.Id.ToString("D") + " step " + step.Number + " " + step.Action + " failed: "))
                    .Append(" + stepError").Append(step.Number).AppendLine(".Message");
                builder.AppendLine("}");
                builder.AppendLine();
            }
        }
    }

    private static string FormatStep(RecordedStep step, RecordedAutomation recording, string? imagePropertyReceiver)
    {
        string target = GetTargetName(step, recording);
        string action = step.Action switch
        {
            ManualRecordingAction.Wait => "sleep(" + Get(step, "TimeoutMilliseconds", "500") + ")",
            ManualRecordingAction.KeyboardSendKey => FormatKeyboard(step, target, sendText: false),
            ManualRecordingAction.KeyboardSendText => FormatKeyboard(step, target, sendText: true),
            ManualRecordingAction.ClipboardSetText => WinClipboardType + ".SetText(" + Quote(Get(step, "KeyboardInput", "")) + ")",
            ManualRecordingAction.WindowMove => target + ".Move(" + Get(step, "WindowX", "0") + ", " + Get(step, "WindowY", "0") + ")",
            ManualRecordingAction.WindowResize => target + ".Resize(" + Get(step, "WindowWidth", "0") + ", " + Get(step, "WindowHeight", "0") + ")",
            ManualRecordingAction.WindowAction => FormatWindowAction(step, target),
            ManualRecordingAction.MouseMove => FormatMouse(step, target, "MouseMove"),
            ManualRecordingAction.MouseLeftClick => FormatMouse(step, target, "LeftClick"),
            ManualRecordingAction.MouseRightClick => FormatMouse(step, target, "RightClick"),
            ManualRecordingAction.MouseMiddleClick => FormatMouse(step, target, "MiddleClick"),
            ManualRecordingAction.MouseDoubleClick => FormatMouse(step, target, "DoubleClick"),
            ManualRecordingAction.MouseLeftDown => FormatMouse(step, target, "LeftDown"),
            ManualRecordingAction.MouseLeftUp => FormatMouse(step, target, "LeftUp"),
            ManualRecordingAction.MouseRightDown => FormatMouse(step, target, "RightDown"),
            ManualRecordingAction.MouseRightUp => FormatMouse(step, target, "RightUp"),
            ManualRecordingAction.MouseDrag => FormatMouseDrag(step, target),
            ManualRecordingAction.ScreenCapture => "// Captured image(s): " + Get(step, "ImageAssetNames", ""),
            ManualRecordingAction.FindImage => FormatFindImage(step, recording, target, imagePropertyReceiver),
            ManualRecordingAction.ImageAction => FormatImageAction(step, recording, target, imagePropertyReceiver),
            ManualRecordingAction.OCR_ReadText => FormatOcrRead(step, recording, target, imagePropertyReceiver),
            ManualRecordingAction.OCR_CaptureRegion => FormatOcrRead(step, recording, target, imagePropertyReceiver),
            ManualRecordingAction.OCR_AssertText => FormatOcrAssert(step, recording, target, imagePropertyReceiver),
            ManualRecordingAction.OCR_WaitTextAppear => FormatOcrWait(step, recording, target, imagePropertyReceiver, shouldAppear: true),
            ManualRecordingAction.OCR_WaitTextDisappear => FormatOcrWait(step, recording, target, imagePropertyReceiver, shouldAppear: false),
            ManualRecordingAction.OCR_ClickText => FormatOcrClick(step, recording, target, imagePropertyReceiver),
            ManualRecordingAction.WaitWindowAppear => FormatWindowWait(step, target, shouldAppear: true),
            ManualRecordingAction.WaitWindowDisappear => FormatWindowWait(step, target, shouldAppear: false),
            ManualRecordingAction.None => "// No runtime action.",
            ManualRecordingAction.Cancel => "// Recording step was canceled; no runtime action.",
            _ => throw new NotSupportedException("Script generation is not implemented for " + step.Action + ".")
        };

        return ShouldActivate(step) && IsTargetedAction(step.Action)
            ? target + ".Activate()" + Environment.NewLine + action
            : action;
    }

    private static string FormatKeyboard(RecordedStep step, string target, bool sendText)
    {
        string method = sendText ? "SendText" : "SendKeys";
        string input = Quote(Get(step, "KeyboardInput", ""));
        return ShouldActivate(step)
            ? target + "." + method + "(" + input + ")"
            : (sendText ? WinKeyboardType + ".SendText(" : WinKeyboardType + ".SendKeys(") + input + ")";
    }

    private static string FormatWindowAction(RecordedStep step, string target)
    {
        string mode = Get(step, "WindowActionMode", WindowActionMode.Activate.ToString());
        return target + "." + mode + "()";
    }

    private static string FormatWindowWait(RecordedStep step, string target, bool shouldAppear)
    {
        string timeout = Get(step, "TimeoutMilliseconds", "30000");
        if (shouldAppear)
        {
            string result = "windowWait" + step.Number;
            return result + " = " + target + ".WaitForAppear(" + timeout + ")"
                + Environment.NewLine
                + "if !" + result + ".Succeeded {"
                + Environment.NewLine
                + "    throw \"Timed out waiting for window target " + target + " to appear.\""
                + Environment.NewLine
                + "}";
        }

        return "if !" + target + ".WaitForDisappear(" + timeout + ") {"
            + Environment.NewLine
            + "    throw \"Timed out waiting for window target " + target + " to disappear.\""
            + Environment.NewLine
            + "}";
    }

    private static string FormatMouse(RecordedStep step, string target, string method)
    {
        AutomationPoint point = GetPointForMode(step.Context, step.CoordinateMode);
        string coordinateTarget = GetCoordinateTarget(step, target);
        return coordinateTarget + "." + method + "("
            + point.X.ToString(CultureInfo.InvariantCulture)
            + ", "
            + point.Y.ToString(CultureInfo.InvariantCulture)
            + ", "
            + EnumValue(CoordinateModeType, step.CoordinateMode)
            + ")";
    }

    private static string FormatMouseDrag(RecordedStep step, string target)
    {
        AutomationPoint start = new(
            ParseInt(step, "DragStartX", GetPointForMode(step.Context, step.CoordinateMode).X),
            ParseInt(step, "DragStartY", GetPointForMode(step.Context, step.CoordinateMode).Y));
        AutomationPoint end = new(
            ParseInt(step, "DragEndX", GetPointForMode(step.EndContext ?? step.Context, step.CoordinateMode).X),
            ParseInt(step, "DragEndY", GetPointForMode(step.EndContext ?? step.Context, step.CoordinateMode).Y));

        return GetCoordinateTarget(step, target) + ".Drag("
            + start.X + ", "
            + start.Y + ", "
            + end.X + ", "
            + end.Y + ", "
            + Get(step, "DragSpeedPixelsPerSecond", "4000") + ", "
            + EnumValue(CoordinateModeType, step.CoordinateMode)
            + ")";
    }

    private static string FormatFindImage(RecordedStep step, RecordedAutomation recording, string target, string? imagePropertyReceiver)
    {
        string image = FirstImageExpression(step, recording, imagePropertyReceiver);
        return "findResult" + step.Number + " = " + WinScreenType + ".FindImage("
            + target + ".Hwnd, "
            + image + ", "
            + EnumValue(ImageSearchPriorityType, ImageSearchPriority.TopThenLeft)
            + ", "
            + GetSearchAreaArg(step, "SearchAreaX") + ", "
            + GetSearchAreaArg(step, "SearchAreaY") + ", "
            + GetSearchAreaArg(step, "SearchAreaWidth") + ", "
            + GetSearchAreaArg(step, "SearchAreaHeight") + ", "
            + Get(step, "TimeoutMilliseconds", "30000") + ")";
    }

    private static string FormatImageAction(RecordedStep step, RecordedAutomation recording, string target, string? imagePropertyReceiver)
    {
        string image = FirstImageExpression(step, recording, imagePropertyReceiver);
        string mode = Get(step, "ImageActionMode", ImageActionMode.LeftClick.ToString());
        string timeout = Get(
            step,
            "TimeoutMilliseconds",
            mode is nameof(ImageActionMode.WaitAppear) or nameof(ImageActionMode.WaitDisappear) ? "30000" : "0");
        string imageArguments = target + ".Hwnd, "
            + image + ", "
            + EnumValue(ImageSearchPriorityType, ImageSearchPriority.TopThenLeft) + ", "
            + GetSearchAreaArg(step, "SearchAreaX") + ", "
            + GetSearchAreaArg(step, "SearchAreaY") + ", "
            + GetSearchAreaArg(step, "SearchAreaWidth") + ", "
            + GetSearchAreaArg(step, "SearchAreaHeight") + ", "
            + timeout;
        if (mode == nameof(ImageActionMode.WaitDisappear))
        {
            string disappeared = "imageDisappeared" + step.Number;
            return disappeared + " = " + WinScreenType + ".WaitForImageDisappear(" + imageArguments + ")"
                + Environment.NewLine
                + "if !" + disappeared + " {"
                + Environment.NewLine
                + "    throw \"Timed out waiting for image to disappear.\""
                + Environment.NewLine
                + "}";
        }

        string resultName = "imageResult" + step.Number;
        string find = resultName + " = " + WinScreenType + ".FindImage(" + imageArguments + ")";
        string requireFound = "if !" + resultName + ".Found {"
            + Environment.NewLine
            + "    throw \"Timed out waiting for image.\""
            + Environment.NewLine
            + "}";
        if (mode == nameof(ImageActionMode.WaitAppear))
        {
            return find + Environment.NewLine + requireFound;
        }

        string offsetX = Get(step, "ClickImageOffsetX", "0");
        string offsetY = Get(step, "ClickImageOffsetY", "0");
        return find
            + Environment.NewLine
            + requireFound
            + Environment.NewLine
            + FormatImageMouseAction(mode, target, resultName, offsetX, offsetY);
    }

    private static string FormatOcrRead(
        RecordedStep step,
        RecordedAutomation recording,
        string target,
        string? imagePropertyReceiver)
    {
        return "ocrText" + step.Number + " = " + WinOcrType + ".ReadText("
            + FormatOcrSourceArguments(step, recording, target, imagePropertyReceiver)
            + ")";
    }

    private static string FormatOcrAssert(
        RecordedStep step,
        RecordedAutomation recording,
        string target,
        string? imagePropertyReceiver)
    {
        return "ocrText" + step.Number + " = " + WinOcrType + ".AssertText("
            + target + ".Hwnd, "
            + Quote(Get(step, "OcrText", "")) + ", "
            + OcrImageExpression(step, recording, imagePropertyReceiver) + ", "
            + OcrMatchModeExpression(step) + ", "
            + FormatOcrRegionArguments(step)
            + ")";
    }

    private static string FormatOcrWait(
        RecordedStep step,
        RecordedAutomation recording,
        string target,
        string? imagePropertyReceiver,
        bool shouldAppear)
    {
        string method = shouldAppear ? "WaitTextAppear" : "WaitTextDisappear";
        string call = WinOcrType + "." + method + "("
            + target + ".Hwnd, "
            + Quote(Get(step, "OcrText", "")) + ", "
            + OcrImageExpression(step, recording, imagePropertyReceiver) + ", "
            + OcrMatchModeExpression(step) + ", "
            + FormatOcrRegionArguments(step) + ", "
            + Get(step, "TimeoutMilliseconds", "30000")
            + ")";
        string resultName = "ocrWait" + step.Number;
        return resultName + " = " + call
            + Environment.NewLine
            + "if !" + resultName + " {"
            + Environment.NewLine
            + "    throw \"Timed out waiting for OCR text to " + (shouldAppear ? "appear" : "disappear") + ".\""
            + Environment.NewLine
            + "}";
    }

    private static string FormatOcrClick(
        RecordedStep step,
        RecordedAutomation recording,
        string target,
        string? imagePropertyReceiver)
    {
        string clickPoint = Enum.TryParse(Get(step, "OcrClickPoint", "Center"), out OcrClickPoint parsed)
            ? EnumValue(OcrClickPointType, parsed)
            : EnumValue(OcrClickPointType, OcrClickPoint.Center);
        string call = WinOcrType + ".ClickText("
            + target + ".Hwnd, "
            + Quote(Get(step, "OcrText", "")) + ", "
            + OcrImageExpression(step, recording, imagePropertyReceiver) + ", "
            + OcrMatchModeExpression(step) + ", "
            + clickPoint + ", "
            + Get(step, "OcrClickOffsetX", "0") + ", "
            + Get(step, "OcrClickOffsetY", "0") + ", "
            + FormatOcrRegionArguments(step)
            + ")";
        string resultName = "ocrClicked" + step.Number;
        return resultName + " = " + call
            + Environment.NewLine
            + "if !" + resultName + " {"
            + Environment.NewLine
            + "    throw \"OCR text was not found for clicking.\""
            + Environment.NewLine
            + "}";
    }

    private static string FormatOcrSourceArguments(
        RecordedStep step,
        RecordedAutomation recording,
        string target,
        string? imagePropertyReceiver)
    {
        return target + ".Hwnd, "
            + OcrImageExpression(step, recording, imagePropertyReceiver) + ", "
            + FormatOcrRegionArguments(step);
    }

    private static string FormatOcrRegionArguments(RecordedStep step)
    {
        return Get(step, "OcrRegionX", "0") + ", "
            + Get(step, "OcrRegionY", "0") + ", "
            + Get(step, "OcrRegionWidth", "0") + ", "
            + Get(step, "OcrRegionHeight", "0");
    }

    private static string OcrMatchModeExpression(RecordedStep step)
    {
        TextMatchMode mode = Enum.TryParse(Get(step, "OcrMatchMode", "Partial"), out TextMatchMode parsed)
            ? parsed
            : TextMatchMode.Partial;
        return EnumValue(TextMatchModeType, mode);
    }

    private static string OcrImageExpression(
        RecordedStep step,
        RecordedAutomation recording,
        string? imagePropertyReceiver)
    {
        return step.Parameters.TryGetValue("ImageSetId", out string? idText)
            && Guid.TryParse(idText, out Guid id)
            && recording.FindImageSet(id) is not null
                ? FirstImageExpression(step, recording, imagePropertyReceiver)
                : "null";
    }

    private static string FormatImageMouseAction(string mode, string target, string resultName, string offsetX, string offsetY)
    {
        string x = resultName + ".X + " + offsetX;
        string y = resultName + ".Y + " + offsetY;
        return mode switch
        {
            nameof(ImageActionMode.RightClick) => target + ".RightClick(" + x + ", " + y + ")",
            nameof(ImageActionMode.DoubleClick) => target + ".DoubleClick(" + x + ", " + y + ")",
            nameof(ImageActionMode.Move) => target + ".MouseMove(" + x + ", " + y + ")",
            nameof(ImageActionMode.LeftDown) => target + ".LeftDown(" + x + ", " + y + ")",
            nameof(ImageActionMode.LeftUp) => target + ".LeftUp(" + x + ", " + y + ")",
            _ => target + ".LeftClick(" + x + ", " + y + ")"
        };
    }

    private static bool IsTargetedAction(ManualRecordingAction action)
    {
        return action is ManualRecordingAction.MouseMove
            or ManualRecordingAction.MouseLeftClick
            or ManualRecordingAction.MouseRightClick
            or ManualRecordingAction.MouseMiddleClick
            or ManualRecordingAction.MouseDoubleClick
            or ManualRecordingAction.MouseLeftDown
            or ManualRecordingAction.MouseLeftUp
            or ManualRecordingAction.MouseRightDown
            or ManualRecordingAction.MouseRightUp
            or ManualRecordingAction.MouseDrag
            or ManualRecordingAction.ImageAction
            or ManualRecordingAction.OCR_ClickText;
    }

    private static bool ShouldActivate(RecordedStep step)
    {
        return step.Parameters.TryGetValue(StepActivationPolicy.ActivateTargetBeforeRunParameter, out string? value)
            && bool.TryParse(value, out bool parsed)
            && parsed;
    }

    private static string GetTargetName(RecordedStep step, RecordedAutomation recording)
    {
        if (!string.IsNullOrWhiteSpace(step.DisplayTargetName))
        {
            return step.DisplayTargetName;
        }

        if (step.TargetId is Guid targetId)
        {
            RecordedWinTarget? target = recording.WinTargets.FirstOrDefault(target => target.Id == targetId);
            if (target is not null)
            {
                return target.Name;
            }
        }

        return "target";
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

    private static string GetCoordinateTarget(RecordedStep step, string target)
    {
        if (!CoordinateModeGeometry.IsChildWindow(step.CoordinateMode)
            || step.Context.ChildWindow is not RecordedWindowSnapshot child
            || step.Context.TopWindow?.HandleValue == child.HandleValue)
        {
            return target;
        }

        RecorderCaptureRules.GetChildClassMatch(
            child.ClassName,
            out string? childClassName,
            out TextMatchMode classMode);
        TextMatchMode titleMode = string.IsNullOrWhiteSpace(child.Title)
            ? TextMatchMode.Ignore
            : TextMatchMode.Exact;
        return target
            + ".Child("
            + NullableQuote(childClassName)
            + ", "
            + NullableQuote(child.Title)
            + ", "
            + EnumValue(TextMatchModeType, classMode)
            + ", "
            + EnumValue(TextMatchModeType, titleMode)
            + ")";
    }

    private static string FirstImageExpression(RecordedStep step, RecordedAutomation recording, string? imagePropertyReceiver)
    {
        if (!step.Parameters.TryGetValue("ImageSetId", out string? idText)
            || !Guid.TryParse(idText, out Guid id)
            || recording.FindImageSet(id) is not RecordedImageSet set)
        {
            return "image";
        }

        string name = ImageAssetScriptReferenceBuilder.CreateSafeIdentifier(set.Name);
        string expression = string.IsNullOrWhiteSpace(imagePropertyReceiver)
            ? name
            : imagePropertyReceiver.Trim() + "." + name;
        ImageAssetSelectionMode selection = Enum.TryParse(Get(step, "ImageSelection", "AllVariants"), out ImageAssetSelectionMode parsed)
            ? parsed
            : ImageAssetSelectionMode.AllVariants;
        string variantLabel = Get(step, "ImageVariantLabel", "");
        return selection switch
        {
            ImageAssetSelectionMode.Preferred => expression + ".Preferred",
            ImageAssetSelectionMode.SpecificVariant when !string.IsNullOrWhiteSpace(variantLabel) => expression + ".Get(" + Quote(variantLabel) + ")",
            ImageAssetSelectionMode.Highlighted => expression + ".Get(\"Highlighted\")",
            ImageAssetSelectionMode.NonHighlighted => expression + ".Get(\"NonHighlighted\")",
            ImageAssetSelectionMode.Single => expression + ".Preferred",
            _ => expression
        };
    }

    private static IEnumerable<RecordedImageAsset> GetStepImageAssets(RecordedStep step, RecordedAutomation recording)
    {
        if (!step.Parameters.TryGetValue("ImageAssetIds", out string? idsText))
        {
            yield break;
        }

        foreach (string text in idsText.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (Guid.TryParse(text, out Guid id))
            {
                RecordedImageAsset? asset = recording.FindImageAsset(id);
                if (asset is not null)
                {
                    yield return asset;
                }
            }
        }
    }

    private static string Get(RecordedStep step, string name, string fallback)
    {
        return step.Parameters.TryGetValue(name, out string? value) && !string.IsNullOrWhiteSpace(value)
            ? value
            : fallback;
    }

    private static int ParseInt(RecordedStep step, string name, int fallback)
    {
        return int.TryParse(Get(step, name, ""), NumberStyles.Integer, CultureInfo.InvariantCulture, out int value)
            ? value
            : fallback;
    }

    private static string GetSearchAreaArg(RecordedStep step, string name)
    {
        bool enabled = step.Parameters.TryGetValue("UseSearchArea", out string? value)
            && bool.TryParse(value, out bool parsed)
            && parsed;
        return enabled ? Get(step, name, "0") : "0";
    }

    private static string NullableQuote(string? text)
    {
        return string.IsNullOrWhiteSpace(text) ? "null" : Quote(text);
    }

    private static string Quote(string text)
    {
        return "\"" + Escape(text) + "\"";
    }

    private static string Escape(string text)
    {
        return (text ?? "")
            .Replace("\"", "\"\"", StringComparison.Ordinal)
            .Replace("\r", "\\r", StringComparison.Ordinal)
            .Replace("\n", "\\n", StringComparison.Ordinal);
    }

    private static string EnumValue<T>(string typeLiteral, T value)
        where T : struct, Enum
    {
        return typeLiteral + "." + value;
    }

    private static string TypeLiteral(Type type)
    {
        IReadOnlyList<Type> matches = AutoWin.RuntimeAssemblyCatalog.FindTypesBySimpleName(type.Name);
        string typeName = matches.Count == 1
            ? type.Name
            : type.FullName ?? type.Name;
        return "{" + typeName + "}";
    }
}

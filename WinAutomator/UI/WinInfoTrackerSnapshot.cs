namespace WinAutomator.UI;

using System.Diagnostics;
using System.Text;
using System.Windows;
using WinAutomator.Native;
using WinAutomator.Recording;

[Serializable]
public sealed class WinInfoTrackerSnapshot
{
    public required AutomationPoint MouseScreenPoint { get; init; }

    public required DateTimeOffset CapturedAt { get; init; }

    public required List<WinInfoTrackerLevel> Levels { get; init; }

    public string Summary => $"Mouse: {this.MouseScreenPoint.X}, {this.MouseScreenPoint.Y}    Captured: {this.CapturedAt:HH:mm:ss.fff}";
}

public enum WinInfoTrackerCoordinateReference
{
    TopWindow,
    CurrentWindow,
    Screen
}

public enum WinInfoTrackerCoordinateAnchor
{
    TopLeft,
    TopRight,
    BottomLeft,
    BottomRight
}

[Serializable]
public sealed class WinInfoTrackerLevel
{
    [NonSerialized]
    private WinInfoTrackerCoordinateReference scriptCoordinateReference;

    [NonSerialized]
    private WinInfoTrackerCoordinateAnchor scriptCoordinateAnchor;

    public required int Index { get; init; }

    public required long Hwnd { get; init; }

    public required string Relationship { get; init; }

    public required string ProcessName { get; init; }

    public required string? ProcessPath { get; init; }

    public required int ProcessId { get; init; }

    public required uint ThreadId { get; init; }

    public required string ClassName { get; init; }

    public required string Title { get; init; }

    public required AutomationRect Bounds { get; init; }

    public required AutomationRect TopBounds { get; init; }

    public required AutomationRect ClientBounds { get; init; }

    public required AutomationRect ParentRelativeBounds { get; init; }

    public required AutomationRect TopRelativeBounds { get; init; }

    public required AutomationPoint MouseScreenPoint { get; init; }

    public required long OwnerHwnd { get; init; }

    public required long RootHwnd { get; init; }

    public required long RootOwnerHwnd { get; init; }

    public required bool IsVisible { get; init; }

    public required bool IsEnabled { get; init; }

    public required bool IsForeground { get; init; }

    public required string TargetCode { get; init; }

    public Thickness LevelMargin => new(Math.Min(this.Index * 18, 90), 0, 0, 10);

    public string Header => this.Index == 0 ? "Top window" : $"Level {this.Index}: {this.Relationship}";

    public string HandleText => $"0x{this.Hwnd:X}  ({this.Hwnd})";

    public string ProcessText => string.IsNullOrWhiteSpace(this.ProcessPath)
        ? $"{this.ProcessName}  PID {this.ProcessId}, thread {this.ThreadId}"
        : $"{this.ProcessName}  PID {this.ProcessId}, thread {this.ThreadId}\n{this.ProcessPath}";

    public string IdentityText => $"Class: {Display(this.ClassName)}\nText: {Display(this.Title)}";

    public string StateText => $"Visible: {this.IsVisible}    Enabled: {this.IsEnabled}    Foreground: {this.IsForeground}";

    public string BoundsText => $"Window: {Format(this.Bounds)}\nClient: {Format(this.ClientBounds)}";

    public string RelativeBoundsText => $"Parent: {Format(this.ParentRelativeBounds)}\nTop: {Format(this.TopRelativeBounds)}";

    public string MouseCornersText
    {
        get
        {
            string topWindow = "Top window: " + FormatMouseCorners(this.TopBounds, this.MouseScreenPoint);
            return this.Index == 0
                ? topWindow
                : topWindow + Environment.NewLine + "Current child: " + FormatMouseCorners(this.Bounds, this.MouseScreenPoint);
        }
    }

    public string RelationsText => $"Owner: {FormatHandle(this.OwnerHwnd)}    Root: {FormatHandle(this.RootHwnd)}    Root owner: {FormatHandle(this.RootOwnerHwnd)}";

    public bool IsChildLevel => this.Index > 0;

    public bool UseTopWindowCoordinates
    {
        get => this.scriptCoordinateReference == WinInfoTrackerCoordinateReference.TopWindow;
        set
        {
            if (value)
            {
                this.scriptCoordinateReference = WinInfoTrackerCoordinateReference.TopWindow;
            }
        }
    }

    public bool UseCurrentWindowCoordinates
    {
        get => this.scriptCoordinateReference == WinInfoTrackerCoordinateReference.CurrentWindow;
        set
        {
            if (value && this.IsChildLevel)
            {
                this.scriptCoordinateReference = WinInfoTrackerCoordinateReference.CurrentWindow;
            }
        }
    }

    public bool UseScreenCoordinates
    {
        get => this.scriptCoordinateReference == WinInfoTrackerCoordinateReference.Screen;
        set
        {
            if (value)
            {
                this.scriptCoordinateReference = WinInfoTrackerCoordinateReference.Screen;
            }
        }
    }

    public bool UseTopLeftAnchor
    {
        get => this.scriptCoordinateAnchor == WinInfoTrackerCoordinateAnchor.TopLeft;
        set
        {
            if (value)
            {
                this.scriptCoordinateAnchor = WinInfoTrackerCoordinateAnchor.TopLeft;
            }
        }
    }

    public bool UseTopRightAnchor
    {
        get => this.scriptCoordinateAnchor == WinInfoTrackerCoordinateAnchor.TopRight;
        set
        {
            if (value)
            {
                this.scriptCoordinateAnchor = WinInfoTrackerCoordinateAnchor.TopRight;
            }
        }
    }

    public bool UseBottomLeftAnchor
    {
        get => this.scriptCoordinateAnchor == WinInfoTrackerCoordinateAnchor.BottomLeft;
        set
        {
            if (value)
            {
                this.scriptCoordinateAnchor = WinInfoTrackerCoordinateAnchor.BottomLeft;
            }
        }
    }

    public bool UseBottomRightAnchor
    {
        get => this.scriptCoordinateAnchor == WinInfoTrackerCoordinateAnchor.BottomRight;
        set
        {
            if (value)
            {
                this.scriptCoordinateAnchor = WinInfoTrackerCoordinateAnchor.BottomRight;
            }
        }
    }

    internal WinInfoTrackerCoordinateReference ScriptCoordinateReference => this.scriptCoordinateReference;

    internal WinInfoTrackerCoordinateAnchor ScriptCoordinateAnchor => this.scriptCoordinateAnchor;

    private static string Format(AutomationRect rect) => $"{rect.X}, {rect.Y}, {rect.Width} x {rect.Height}";

    private static string FormatMouseCorners(AutomationRect bounds, AutomationPoint mouse)
    {
        int left = mouse.X - bounds.Left;
        int top = mouse.Y - bounds.Top;
        int right = bounds.Right - mouse.X;
        int bottom = bounds.Bottom - mouse.Y;
        return $"TL ({left}, {top})    TR ({right}, {top})    BL ({left}, {bottom})    BR ({right}, {bottom})";
    }

    private static string FormatHandle(long hwnd) => hwnd == 0 ? "none" : $"0x{hwnd:X}";

    private static string Display(string value) => string.IsNullOrEmpty(value) ? "(empty)" : value;
}

internal static class WinInfoTrackerSnapshotService
{
    public static WinInfoTrackerSnapshot? Capture(long ignoredRootHwnd)
    {
        if (!User32Native.GetCursorPos(out NativePoint nativePoint))
        {
            return null;
        }

        IntPtr leaf = User32Native.WindowFromPoint(nativePoint);
        if (leaf == IntPtr.Zero)
        {
            return null;
        }

        IntPtr nativeRoot = User32Native.GetAncestor(leaf, User32Native.GaRoot);
        if (ignoredRootHwnd != 0 && nativeRoot.ToInt64() == ignoredRootHwnd)
        {
            return null;
        }

        IntPtr top = ResolveTopWindow(nativeRoot);
        List<IntPtr> handles = BuildHierarchy(top, nativeRoot, leaf);
        if (handles.Count == 0)
        {
            return null;
        }

        AutomationPoint mouse = new(nativePoint.X, nativePoint.Y);
        AutomationRect topBounds = GetBounds(top);
        IntPtr foreground = User32Native.GetForegroundWindow();
        List<WinInfoTrackerLevel> levels = [];
        for (int index = 0; index < handles.Count; index++)
        {
            IntPtr hwnd = handles[index];
            AutomationRect bounds = GetBounds(hwnd);
            AutomationRect parentBounds = index == 0 ? bounds : GetBounds(handles[index - 1]);
            levels.Add(new WinInfoTrackerLevel
            {
                Index = index,
                Hwnd = hwnd.ToInt64(),
                Relationship = index == 0 ? "Top" : GetRelationship(handles[index - 1], hwnd),
                ProcessId = GetProcessId(hwnd, out uint threadId),
                ThreadId = threadId,
                ProcessName = GetProcessName(hwnd, out string? processPath),
                ProcessPath = processPath,
                ClassName = GetClassName(hwnd),
                Title = GetWindowText(hwnd),
                Bounds = bounds,
                TopBounds = topBounds,
                ClientBounds = GetClientBounds(hwnd),
                ParentRelativeBounds = ToRelative(bounds, parentBounds),
                TopRelativeBounds = ToRelative(bounds, topBounds),
                MouseScreenPoint = mouse,
                OwnerHwnd = User32Native.GetWindow(hwnd, User32Native.GwOwner).ToInt64(),
                RootHwnd = User32Native.GetAncestor(hwnd, User32Native.GaRoot).ToInt64(),
                RootOwnerHwnd = User32Native.GetAncestor(hwnd, User32Native.GaRootOwner).ToInt64(),
                IsVisible = User32Native.IsWindowVisible(hwnd),
                IsEnabled = User32Native.IsWindowEnabled(hwnd),
                IsForeground = IsForegroundOrRelated(hwnd, foreground),
                TargetCode = ""
            });
        }

        IReadOnlyList<string> code = WinInfoTrackerCodeBuilder.Build(levels);
        levels = levels.Select((level, index) => CloneWithCode(level, code[index])).ToList();
        return new WinInfoTrackerSnapshot
        {
            MouseScreenPoint = mouse,
            CapturedAt = DateTimeOffset.Now,
            Levels = levels
        };
    }

    private static WinInfoTrackerLevel CloneWithCode(WinInfoTrackerLevel level, string code)
        => new()
        {
            Index = level.Index,
            Hwnd = level.Hwnd,
            Relationship = level.Relationship,
            ProcessName = level.ProcessName,
            ProcessPath = level.ProcessPath,
            ProcessId = level.ProcessId,
            ThreadId = level.ThreadId,
            ClassName = level.ClassName,
            Title = level.Title,
            Bounds = level.Bounds,
            TopBounds = level.TopBounds,
            ClientBounds = level.ClientBounds,
            ParentRelativeBounds = level.ParentRelativeBounds,
            TopRelativeBounds = level.TopRelativeBounds,
            MouseScreenPoint = level.MouseScreenPoint,
            OwnerHwnd = level.OwnerHwnd,
            RootHwnd = level.RootHwnd,
            RootOwnerHwnd = level.RootOwnerHwnd,
            IsVisible = level.IsVisible,
            IsEnabled = level.IsEnabled,
            IsForeground = level.IsForeground,
            TargetCode = code
        };

    private static List<IntPtr> BuildHierarchy(IntPtr top, IntPtr nativeRoot, IntPtr leaf)
    {
        List<IntPtr> reverse = [];
        for (IntPtr current = leaf; current != IntPtr.Zero; current = User32Native.GetAncestor(current, User32Native.GaParent))
        {
            reverse.Add(current);
            if (current == nativeRoot || current == top)
            {
                break;
            }
        }
        reverse.Reverse();
        if (top != IntPtr.Zero && (reverse.Count == 0 || reverse[0] != top))
        {
            reverse.Insert(0, top);
        }
        return reverse.Distinct().ToList();
    }

    private static IntPtr ResolveTopWindow(IntPtr root)
    {
        if (!string.Equals(GetClassName(root), "#32768", StringComparison.Ordinal))
        {
            return root;
        }

        IntPtr owner = User32Native.GetWindow(root, User32Native.GwOwner);
        if (owner != IntPtr.Zero)
        {
            IntPtr ownerRoot = User32Native.GetAncestor(owner, User32Native.GaRoot);
            return ownerRoot == IntPtr.Zero ? owner : ownerRoot;
        }

        IntPtr rootOwner = User32Native.GetAncestor(root, User32Native.GaRootOwner);
        return rootOwner == IntPtr.Zero ? root : rootOwner;
    }

    private static string GetRelationship(IntPtr parent, IntPtr child)
        => User32Native.GetAncestor(child, User32Native.GaParent) == parent ? "Child" : "Owned popup";

    private static bool IsForegroundOrRelated(IntPtr hwnd, IntPtr foreground)
        => hwnd == foreground
            || User32Native.GetAncestor(hwnd, User32Native.GaRoot) == User32Native.GetAncestor(foreground, User32Native.GaRoot)
            || User32Native.GetAncestor(hwnd, User32Native.GaRootOwner) == User32Native.GetAncestor(foreground, User32Native.GaRootOwner);

    private static int GetProcessId(IntPtr hwnd, out uint threadId)
    {
        threadId = User32Native.GetWindowThreadProcessId(hwnd, out uint processId);
        return unchecked((int)processId);
    }

    private static string GetProcessName(IntPtr hwnd, out string? processPath)
    {
        _ = User32Native.GetWindowThreadProcessId(hwnd, out uint processId);
        processPath = null;
        if (processId == 0)
        {
            return "(unknown)";
        }

        try
        {
            using Process process = Process.GetProcessById(unchecked((int)processId));
            try
            {
                processPath = process.MainModule?.FileName;
            }
            catch
            {
            }
            return process.ProcessName;
        }
        catch
        {
            return "(unknown)";
        }
    }

    private static string GetClassName(IntPtr hwnd)
    {
        StringBuilder value = new(512);
        _ = User32Native.GetClassName(hwnd, value, value.Capacity);
        return value.ToString();
    }

    private static string GetWindowText(IntPtr hwnd)
    {
        int length = User32Native.GetWindowTextLength(hwnd);
        StringBuilder value = new(Math.Max(256, length + 1));
        _ = User32Native.GetWindowText(hwnd, value, value.Capacity);
        return value.ToString();
    }

    private static AutomationRect GetBounds(IntPtr hwnd)
        => User32Native.GetWindowRect(hwnd, out NativeRect rect)
            ? new AutomationRect(rect.Left, rect.Top, rect.Right - rect.Left, rect.Bottom - rect.Top)
            : AutomationRect.Empty;

    private static AutomationRect GetClientBounds(IntPtr hwnd)
    {
        if (!User32Native.GetClientRect(hwnd, out NativeRect rect))
        {
            return AutomationRect.Empty;
        }

        NativePoint origin = new(0, 0);
        return User32Native.ClientToScreen(hwnd, ref origin)
            ? new AutomationRect(origin.X, origin.Y, rect.Right - rect.Left, rect.Bottom - rect.Top)
            : AutomationRect.Empty;
    }

    private static AutomationRect ToRelative(AutomationRect value, AutomationRect origin)
        => new(value.X - origin.X, value.Y - origin.Y, value.Width, value.Height);
}

internal static class WinInfoTrackerCodeBuilder
{
    public static IReadOnlyList<string> Build(IReadOnlyList<WinInfoTrackerLevel> levels)
    {
        if (levels.Count == 0)
        {
            return [];
        }

        string variable = WinTargetNameSuggester.ToIdentifier(
            string.IsNullOrWhiteSpace(levels[0].Title) ? levels[0].ClassName : levels[0].Title);
        if (string.IsNullOrWhiteSpace(variable))
        {
            variable = "WindowTarget";
        }

        string definition = $"{{WinWindow}}.DefineWindow({Literal(levels[0].Title)}, {{TextMatchMode}}.Partial, {Literal(levels[0].ClassName)}, {{TextMatchMode}}.Exact, 3000)";
        List<string> result = [$"{variable} = {definition}"];
        string expression = variable;
        for (int index = 1; index < levels.Count; index++)
        {
            WinInfoTrackerLevel level = levels[index];
            expression += $".Child({LiteralOrNull(level.ClassName)}, {LiteralOrNull(level.Title)}, {{TextMatchMode}}.Exact, {{TextMatchMode}}.{(string.IsNullOrWhiteSpace(level.Title) ? "Ignore" : "Exact")}, 3000)";
            result.Add($"{variable}Child{index} = {expression}");
        }
        return result;
    }

    public static string BuildSimpleScript(
        IReadOnlyList<WinInfoTrackerLevel> levels,
        WinInfoTrackerLevel selectedLevel,
        string operation)
    {
        ArgumentNullException.ThrowIfNull(levels);
        ArgumentNullException.ThrowIfNull(selectedLevel);
        if (levels.Count == 0)
        {
            throw new InvalidOperationException("The snapshot does not contain a window target.");
        }
        if (operation is not ("Activate" or "MouseMove" or "LeftClick" or "DoubleClick" or "RightClick"))
        {
            throw new ArgumentOutOfRangeException(nameof(operation), operation, "Unsupported simple window operation.");
        }

        WinInfoTrackerLevel topLevel = levels[0];
        bool useCurrentWindow = selectedLevel.IsChildLevel
            && selectedLevel.ScriptCoordinateReference == WinInfoTrackerCoordinateReference.CurrentWindow;
        WinInfoTrackerLevel actionTarget = useCurrentWindow ? selectedLevel : topLevel;
        string variable = GetVariableName(actionTarget.TargetCode);
        List<string> lines = [topLevel.TargetCode];
        if (actionTarget.Index > 0)
        {
            lines.Add(actionTarget.TargetCode);
        }

        if (operation == "Activate")
        {
            lines.Add(variable + ".Activate()");
            return string.Join(Environment.NewLine, lines);
        }

        CoordinateMode mode;
        AutomationPoint point;
        if (selectedLevel.ScriptCoordinateReference == WinInfoTrackerCoordinateReference.Screen)
        {
            mode = CoordinateMode.Screen;
            point = selectedLevel.MouseScreenPoint;
        }
        else
        {
            AutomationRect bounds = useCurrentWindow ? selectedLevel.Bounds : topLevel.TopBounds;
            mode = GetCoordinateMode(useCurrentWindow, selectedLevel.ScriptCoordinateAnchor);
            AutomationPoint topLeftPoint = new(
                selectedLevel.MouseScreenPoint.X - bounds.Left,
                selectedLevel.MouseScreenPoint.Y - bounds.Top);
            point = CoordinateModeGeometry.EncodeFromTopLeft(topLeftPoint, bounds.Size, mode);
        }

        if (operation != "MouseMove")
        {
            lines.Add(variable + ".Activate()");
        }
        lines.Add($"{variable}.{operation}({point.X}, {point.Y}, {{CoordinateMode}}.{mode})");
        return string.Join(Environment.NewLine, lines);
    }

    private static CoordinateMode GetCoordinateMode(
        bool currentWindow,
        WinInfoTrackerCoordinateAnchor anchor)
        => (currentWindow, anchor) switch
        {
            (false, WinInfoTrackerCoordinateAnchor.TopRight) => CoordinateMode.TopWindowTopRight,
            (false, WinInfoTrackerCoordinateAnchor.BottomLeft) => CoordinateMode.TopWindowBottomLeft,
            (false, WinInfoTrackerCoordinateAnchor.BottomRight) => CoordinateMode.TopWindowBottomRight,
            (false, _) => CoordinateMode.TopWindowTopLeft,
            (true, WinInfoTrackerCoordinateAnchor.TopRight) => CoordinateMode.ChildWindowTopRight,
            (true, WinInfoTrackerCoordinateAnchor.BottomLeft) => CoordinateMode.ChildWindowBottomLeft,
            (true, WinInfoTrackerCoordinateAnchor.BottomRight) => CoordinateMode.ChildWindowBottomRight,
            (true, _) => CoordinateMode.ChildWindowTopLeft
        };

    private static string GetVariableName(string targetCode)
    {
        int assignment = targetCode.IndexOf('=');
        if (assignment <= 0)
        {
            throw new InvalidOperationException("The generated WinTarget does not contain an assignment.");
        }
        return targetCode[..assignment].Trim();
    }

    private static string LiteralOrNull(string value) => string.IsNullOrWhiteSpace(value) ? "null" : Literal(value);

    private static string Literal(string value)
        => "\"" + value
            .Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("\"", "\\\"", StringComparison.Ordinal)
            .Replace("\r", "\\r", StringComparison.Ordinal)
            .Replace("\n", "\\n", StringComparison.Ordinal) + "\"";
}

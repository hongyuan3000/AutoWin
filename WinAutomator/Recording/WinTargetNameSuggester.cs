using System.Text;
using System.Text.RegularExpressions;

namespace WinAutomator.Recording;

public static class WinTargetNameSuggester
{
    private static readonly Dictionary<string, string> FriendlyProcessNames = new(StringComparer.OrdinalIgnoreCase)
    {
        ["EXCEL"] = "Excel",
        ["WINWORD"] = "Word",
        ["POWERPNT"] = "PowerPoint",
        ["OUTLOOK"] = "Outlook",
        ["chrome"] = "Chrome",
        ["msedge"] = "Edge",
        ["firefox"] = "Firefox",
        ["explorer"] = "FileExplorer",
        ["notepad"] = "Notepad"
    };

    private static readonly Dictionary<string, string> ClassRoles = new(StringComparer.OrdinalIgnoreCase)
    {
        ["#32770"] = "Dialog",
        ["#7"] = "Dialog",
        ["CabinetWClass"] = "FileExplorer",
        ["XLMAIN"] = "Window",
        ["OpusApp"] = "Window",
        ["Chrome_WidgetWin_1"] = "Window"
    };

    public static string Suggest(RecordedStepContext context, IEnumerable<RecordedWinTarget> existingTargets)
    {
        return Suggest(context, existingTargets, includeChildClass: true);
    }

    public static string SuggestForTarget(RecordedStepContext context, IEnumerable<RecordedWinTarget> existingTargets)
    {
        return Suggest(context, existingTargets, includeChildClass: false);
    }

    private static string Suggest(
        RecordedStepContext context,
        IEnumerable<RecordedWinTarget> existingTargets,
        bool includeChildClass)
    {
        ArgumentNullException.ThrowIfNull(context);

        RecordedWindowSnapshot? top = context.TopWindow ?? context.ForegroundWindow ?? context.ChildWindow;
        string app = FriendlyProcessName(top?.ProcessName);
        string topClass = CleanClassName(top?.ClassName);
        string childClass = includeChildClass ? CleanClassName(context.ChildWindow?.ClassName) : "";
        if (string.Equals(topClass, childClass, StringComparison.OrdinalIgnoreCase))
        {
            childClass = "";
        }

        string title = CleanTitle(top?.Title, app);
        string role = InferRole(top?.ClassName, top?.Title);
        string raw = string.IsNullOrWhiteSpace(topClass + childClass)
            ? app + title + role
            : topClass + childClass;
        if (string.IsNullOrWhiteSpace(raw))
        {
            raw = "WindowTarget";
        }

        return MakeUnique(ToIdentifier(raw), existingTargets.Select(target => target.Name));
    }

    public static string ToIdentifier(string text)
    {
        StringBuilder builder = new();
        bool nextUpper = true;
        foreach (char c in text ?? "")
        {
            if (char.IsLetterOrDigit(c))
            {
                builder.Append(nextUpper ? char.ToUpperInvariant(c) : c);
                nextUpper = false;
            }
            else
            {
                nextUpper = true;
            }
        }

        string result = builder.ToString();
        if (string.IsNullOrWhiteSpace(result))
        {
            result = "WindowTarget";
        }

        if (char.IsDigit(result[0]))
        {
            result = "Target" + result;
        }

        return result;
    }

    private static string FriendlyProcessName(string? processName)
    {
        if (string.IsNullOrWhiteSpace(processName))
        {
            return "App";
        }

        return FriendlyProcessNames.TryGetValue(processName, out string? friendly)
            ? friendly
            : ToIdentifier(processName);
    }

    private static string CleanTitle(string? title, string app)
    {
        if (string.IsNullOrWhiteSpace(title))
        {
            return "";
        }

        string clean = title.Trim();
        clean = Regex.Replace(clean, @"\s+-\s+(Google Chrome|Microsoft Edge|Excel|Word|PowerPoint|Outlook)$", "", RegexOptions.IgnoreCase);
        clean = Regex.Replace(clean, @"\s+\[[^\]]+\]$", "");
        clean = clean.Replace(app, "", StringComparison.OrdinalIgnoreCase).Trim();
        clean = clean.Length > 40 ? clean[..40] : clean;
        return ToIdentifier(clean);
    }

    private static string InferRole(string? className, string? title)
    {
        if (!string.IsNullOrWhiteSpace(title) && title.Contains("save", StringComparison.OrdinalIgnoreCase))
        {
            return "SaveDialog";
        }

        if (!string.IsNullOrWhiteSpace(className) && ClassRoles.TryGetValue(className, out string? role))
        {
            return role;
        }

        return "Window";
    }

    private static string CleanClassName(string? className)
    {
        if (string.IsNullOrWhiteSpace(className) || IsGuidLike(className))
        {
            return "";
        }

        if (className.StartsWith("#", StringComparison.Ordinal))
        {
            return "Dialog";
        }

        if (ClassRoles.TryGetValue(className, out string? role) && role != "Window")
        {
            return role;
        }

        return ToIdentifier(className);
    }

    private static bool IsGuidLike(string text)
    {
        return Regex.IsMatch(text, @"[0-9a-f]{8}[-_][0-9a-f]{4}[-_][0-9a-f]{4}", RegexOptions.IgnoreCase)
            || Regex.IsMatch(text, @"HwndWrapper\[[^\]]+[0-9a-f]{6,}", RegexOptions.IgnoreCase);
    }

    private static string MakeUnique(string candidate, IEnumerable<string> existingNames)
    {
        HashSet<string> existing = existingNames.ToHashSet(StringComparer.Ordinal);
        string unique = candidate;
        int suffix = 2;
        while (existing.Contains(unique))
        {
            unique = candidate + suffix;
            suffix++;
        }

        return unique;
    }
}

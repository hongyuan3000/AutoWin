namespace WinAutomator;

using AutoWin.DynType;
using WinAutomator.Recording;

[Serializable]
[DisplayTypeDyn]
public sealed class WindowContextDefinition
{
    [DisplayMemberDyn(DisplayOrder = 0)]
    public string Name { get; set; } = "Window";

    [DisplayMemberDyn(DisplayOrder = 1)]
    public bool Enabled { get; set; } = true;

    [DisplayMemberDyn(DisplayOrder = 2)]
    public string? WindowText { get; set; }

    [DisplayMemberDyn(DisplayOrder = 3)]
    public TextMatchMode WindowTextMatchMode { get; set; } = TextMatchMode.Partial;

    [DisplayMemberDyn(DisplayOrder = 4)]
    public string? ClassName { get; set; }

    [DisplayMemberDyn(DisplayOrder = 5)]
    public TextMatchMode ClassNameMatchMode { get; set; } = TextMatchMode.Exact;

    [DisplayMemberDyn(DisplayOrder = 6)]
    public int Priority { get; set; }

    public bool Matches(RecordedWindowSnapshot? window)
    {
        if (!this.Enabled || window is null || (!HasWindowText() && !HasClassName()))
        {
            return false;
        }

        WindowSelector selector = new()
        {
            ProcessNameMatchMode = TextMatchMode.Ignore,
            ProcessPathMatchMode = TextMatchMode.Ignore,
            TopWindowTitle = this.WindowText,
            TopWindowTitleMatchMode = HasWindowText() ? this.WindowTextMatchMode : TextMatchMode.Ignore,
            TopWindowClassName = this.ClassName,
            TopWindowClassNameMatchMode = HasClassName() ? this.ClassNameMatchMode : TextMatchMode.Ignore,
            ChildWindowClassNameMatchMode = TextMatchMode.Ignore,
            ChildWindowTitleMatchMode = TextMatchMode.Ignore
        };
        return WindowSelectorMatcher.Matches(selector, window, null, out _);
    }

    public int Specificity =>
        MatchSpecificity(this.WindowText, this.WindowTextMatchMode)
        + MatchSpecificity(this.ClassName, this.ClassNameMatchMode);

    public override string ToString()
    {
        string text = HasWindowText() ? this.WindowTextMatchMode + " '" + this.WindowText + "'" : "any text";
        string className = HasClassName() ? this.ClassNameMatchMode + " '" + this.ClassName + "'" : "any class";
        string name = string.IsNullOrWhiteSpace(this.Name) ? "Window" : this.Name.Trim();
        return (this.Enabled ? "" : "[disabled] ") + name + ": " + text + " | " + className;
    }

    private bool HasWindowText()
    {
        return !string.IsNullOrWhiteSpace(this.WindowText) && this.WindowTextMatchMode != TextMatchMode.Ignore;
    }

    private bool HasClassName()
    {
        return !string.IsNullOrWhiteSpace(this.ClassName) && this.ClassNameMatchMode != TextMatchMode.Ignore;
    }

    private static int MatchSpecificity(string? value, TextMatchMode mode)
    {
        if (string.IsNullOrWhiteSpace(value) || mode == TextMatchMode.Ignore)
        {
            return 0;
        }

        return mode switch
        {
            TextMatchMode.Exact => 4,
            TextMatchMode.StartsWith => 3,
            TextMatchMode.Partial => 2,
            TextMatchMode.RegularExpression => 1,
            _ => 0
        };
    }
}

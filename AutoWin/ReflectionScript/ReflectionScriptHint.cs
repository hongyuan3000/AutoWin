namespace AutoWin.ReflectionScript;

public sealed class ReflectionScriptHint
{
    public ReflectionScriptHint(
        string insertText,
        string description,
        string displayText = null,
        int? caretOffset = null,
        string matchText = null,
        bool isDisabled = false,
        string disabledMarker = null,
        string sortText = null)
    {
        this.InsertText = insertText;
        this.Description = description;
        this.DisplayText = displayText ?? insertText;
        this.CaretOffset = caretOffset;
        this.MatchText = matchText ?? insertText;
        this.IsDisabled = isDisabled;
        this.DisabledMarker = disabledMarker;
        this.SortText = sortText ?? insertText;
    }

    public string InsertText { get; }

    public string Description { get; }

    public string DisplayText { get; }

    public int? CaretOffset { get; }

    public string MatchText { get; }

    public bool IsDisabled { get; }

    public string DisabledMarker { get; }

    public string SortText { get; }

    public override string ToString()
    {
        string prefix = this.IsDisabled
            ? string.IsNullOrWhiteSpace(this.DisabledMarker) ? "[denied] " : "[denied " + this.DisabledMarker + "] "
            : "";
        return prefix + this.DisplayText + " : " + this.Description;
    }
}

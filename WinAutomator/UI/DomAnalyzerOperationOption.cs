namespace WinAutomator.UI;

using WinAutomator.Api;

internal enum DomAnalyzerOperation
{
    DomClick,
    DomDoubleClick,
    DomSetValue,
    DomTypeText,
    DomSelectOption,
    DomCheck,
    DomFocus,
    DomReadText,
    DomReadValue,
    DomWaitAppear,
    DomWaitVisible,
    DomWaitEnabled,
    DomWaitValue,
    DomWaitCount,
    InputClick,
    InputDoubleClick,
    InputRightClick,
    InputHover,
    InputTypeText,
    InputPressKey,
    InputShortcut,
    InputScroll,
    InputDrag
}

internal sealed record DomAnalyzerOperationOption(
    DomAnalyzerOperation Id,
    string Name,
    string Description,
    string ValueLabel = "Value",
    string DefaultValue = "",
    bool UsesValue = false)
{
    public static IReadOnlyList<DomAnalyzerOperationOption> All { get; } =
    [
        new(DomAnalyzerOperation.DomClick, "DOM - Click", "Calls the element's JavaScript click method without using coordinates."),
        new(DomAnalyzerOperation.DomDoubleClick, "DOM - Double click", "Dispatches a JavaScript double-click event directly to the element."),
        new(DomAnalyzerOperation.DomSetValue, "DOM - Set value", "Replaces a value control's value and dispatches input and change events.", "Value", "", true),
        new(DomAnalyzerOperation.DomTypeText, "DOM - Append text", "Appends text to a value control and dispatches input and change events.", "Text", "", true),
        new(DomAnalyzerOperation.DomSelectOption, "DOM - Select option", "Selects an HTML option by its value.", "Option value", "", true),
        new(DomAnalyzerOperation.DomCheck, "DOM - Set checked", "Sets a checkbox, radio button, or switch state.", "Checked", "true", true),
        new(DomAnalyzerOperation.DomFocus, "DOM - Focus", "Gives keyboard focus to the element through JavaScript."),
        new(DomAnalyzerOperation.DomReadText, "DOM - Read text", "Reads the element's visible text or text content."),
        new(DomAnalyzerOperation.DomReadValue, "DOM - Read value", "Reads the current value of an input, textarea, or select control."),
        new(DomAnalyzerOperation.DomWaitAppear, "DOM - Wait for element", "Waits until the selected locator resolves to an element."),
        new(DomAnalyzerOperation.DomWaitVisible, "DOM - Wait until visible", "Waits until the element has visible, nonzero browser bounds."),
        new(DomAnalyzerOperation.DomWaitEnabled, "DOM - Wait until enabled", "Waits until the element exists and is not disabled."),
        new(DomAnalyzerOperation.DomWaitValue, "DOM - Wait for value", "Waits until a value control exactly matches the supplied value.", "Value", "", true),
        new(DomAnalyzerOperation.DomWaitCount, "DOM - Wait for count", "Waits until the locator resolves to the supplied number of elements.", "Expected count", "1", true),
        new(DomAnalyzerOperation.InputClick, "Input - Click", "Uses trusted CDP mouse events to click the center of the element's visible bounds."),
        new(DomAnalyzerOperation.InputDoubleClick, "Input - Double click", "Uses trusted CDP mouse events to double-click the center of the element."),
        new(DomAnalyzerOperation.InputRightClick, "Input - Right click", "Uses trusted CDP mouse events to open the context menu at the element's center."),
        new(DomAnalyzerOperation.InputHover, "Input - Hover", "Moves the trusted CDP pointer to the center of the element without clicking."),
        new(DomAnalyzerOperation.InputTypeText, "Input - Type text", "Clicks the element center and inserts text at the resulting caret position.", "Text", "", true),
        new(DomAnalyzerOperation.InputPressKey, "Input - Press key", "Focuses the element and sends one trusted browser key.", "Key", "Enter", true),
        new(DomAnalyzerOperation.InputShortcut, "Input - Shortcut", "Focuses the element and sends a trusted browser shortcut.", "Shortcut", "Ctrl+S", true),
        new(DomAnalyzerOperation.InputScroll, "Input - Scroll", "Sends a trusted mouse-wheel event at the center of the element.", "Delta X, Y", "0, 500", true),
        new(DomAnalyzerOperation.InputDrag, "Input - Drag to CSS selector", "Drags from this element's center to the destination element's center.", "Destination selector", "", true)
    ];

    public DomAnalyzerOperationChoice ForElement(ChromiumDomElementInfo? element)
    {
        (bool enabled, string reason) = GetCompatibility(element);
        return new DomAnalyzerOperationChoice(this, enabled, reason);
    }

    private (bool Enabled, string Reason) GetCompatibility(ChromiumDomElementInfo? element)
    {
        if (element is null)
        {
            return (false, "Select an element first.");
        }

        bool valueControl = IsValueControl(element);
        bool textEntry = IsTextEntry(element);
        bool selectable = IsSelect(element);
        bool checkable = IsCheckable(element);
        bool clickable = IsClickable(element);
        bool focusable = element.IsFocusable || clickable || textEntry || selectable;
        bool enabled = element.IsEnabled;
        bool visible = element.IsVisible;
        bool draggable = element.IsDraggable
            || string.Equals(element.Role, "slider", StringComparison.OrdinalIgnoreCase)
            || (string.Equals(element.TagName, "input", StringComparison.OrdinalIgnoreCase)
                && string.Equals(element.Type, "range", StringComparison.OrdinalIgnoreCase));

        return this.Id switch
        {
            DomAnalyzerOperation.DomSetValue or DomAnalyzerOperation.DomTypeText
                => Require(valueControl && enabled, "Only enabled input or textarea value controls support this operation."),
            DomAnalyzerOperation.DomSelectOption
                => Require(selectable && enabled, "Only an enabled select or combobox supports option selection."),
            DomAnalyzerOperation.DomCheck
                => Require(checkable && enabled, "Only an enabled checkbox, radio button, or switch has a checked state."),
            DomAnalyzerOperation.DomFocus
                => Require(focusable && enabled, "This element is not focusable."),
            DomAnalyzerOperation.DomReadValue
                => Require(valueControl || selectable, "This element does not expose a useful value. Use DOM - Read text instead."),
            DomAnalyzerOperation.DomReadText
                => Require(!valueControl && !selectable, "Value controls normally have no useful inner text. Use DOM - Read value instead."),
            DomAnalyzerOperation.DomWaitValue
                => Require(valueControl || selectable, "Waiting for a value requires an input, textarea, or select control."),
            DomAnalyzerOperation.DomClick or DomAnalyzerOperation.DomDoubleClick
                => Require(clickable && enabled, "This role is not normally activated by clicking the element itself."),
            DomAnalyzerOperation.InputClick or DomAnalyzerOperation.InputDoubleClick
                => Require((clickable || textEntry) && enabled && visible, "This element is not a visible, enabled click or text-entry target."),
            DomAnalyzerOperation.InputTypeText
                => Require(textEntry && enabled && visible, "Trusted text input requires a visible, enabled textbox or content-editable element."),
            DomAnalyzerOperation.InputPressKey or DomAnalyzerOperation.InputShortcut
                => Require(focusable && enabled && visible, "Trusted keyboard input requires a visible, enabled, focusable element."),
            DomAnalyzerOperation.InputDrag
                => Require(draggable && enabled && visible, "No draggable or slider semantics were detected for this element."),
            DomAnalyzerOperation.InputRightClick or DomAnalyzerOperation.InputHover or DomAnalyzerOperation.InputScroll
                => Require(visible, "Trusted pointer input requires a visible element."),
            _ => (true, "")
        };
    }

    private static (bool Enabled, string Reason) Require(bool condition, string reason)
        => condition ? (true, "") : (false, reason);

    internal static DomAnalyzerOperation RecommendedFor(ChromiumDomElementInfo? element)
    {
        if (element is null)
        {
            return DomAnalyzerOperation.DomWaitAppear;
        }
        if (IsCheckable(element))
        {
            return DomAnalyzerOperation.DomCheck;
        }
        if (IsSelect(element))
        {
            return DomAnalyzerOperation.DomSelectOption;
        }
        if (IsValueControl(element))
        {
            return DomAnalyzerOperation.DomSetValue;
        }
        return IsClickable(element) ? DomAnalyzerOperation.DomClick : DomAnalyzerOperation.DomWaitAppear;
    }

    private static bool IsValueControl(ChromiumDomElementInfo element)
    {
        if (string.Equals(element.TagName, "textarea", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }
        if (!string.Equals(element.TagName, "input", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return !new[] { "button", "checkbox", "file", "hidden", "image", "radio", "reset", "submit" }
            .Contains(element.Type ?? "", StringComparer.OrdinalIgnoreCase);
    }

    private static bool IsTextEntry(ChromiumDomElementInfo element)
        => IsValueControl(element) || element.IsContentEditable;

    private static bool IsSelect(ChromiumDomElementInfo element)
        => string.Equals(element.TagName, "select", StringComparison.OrdinalIgnoreCase)
            || string.Equals(element.Role, "combobox", StringComparison.OrdinalIgnoreCase)
            || string.Equals(element.Role, "listbox", StringComparison.OrdinalIgnoreCase);

    private static bool IsCheckable(ChromiumDomElementInfo element)
        => string.Equals(element.Role, "checkbox", StringComparison.OrdinalIgnoreCase)
            || string.Equals(element.Role, "radio", StringComparison.OrdinalIgnoreCase)
            || string.Equals(element.Role, "switch", StringComparison.OrdinalIgnoreCase)
            || (string.Equals(element.TagName, "input", StringComparison.OrdinalIgnoreCase)
                && new[] { "checkbox", "radio" }.Contains(element.Type ?? "", StringComparer.OrdinalIgnoreCase));

    private static bool IsClickable(ChromiumDomElementInfo element)
    {
        string role = element.Role ?? "";
        if (new[] { "button", "link", "menuitem", "option", "tab", "checkbox", "radio", "switch", "combobox" }
            .Contains(role, StringComparer.OrdinalIgnoreCase))
        {
            return true;
        }
        if (new[] { "button", "a", "summary", "label", "select", "option" }
            .Contains(element.TagName ?? "", StringComparer.OrdinalIgnoreCase))
        {
            return true;
        }
        return string.Equals(element.TagName, "input", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(element.Type, "hidden", StringComparison.OrdinalIgnoreCase);
    }

    public override string ToString() => this.Name;
}

internal sealed record DomAnalyzerOperationChoice(
    DomAnalyzerOperationOption Option,
    bool IsEnabled,
    string DisabledReason)
{
    public DomAnalyzerOperation Id => this.Option.Id;

    public string Name => this.Option.Name;

    public string Description => this.Option.Description;

    public string ValueLabel => this.Option.ValueLabel;

    public string DefaultValue => this.Option.DefaultValue;

    public bool UsesValue => this.Option.UsesValue;

    public string ToolTip => this.IsEnabled
        ? this.Description
        : this.DisabledReason + Environment.NewLine + this.Description;

    public override string ToString() => this.Name;
}

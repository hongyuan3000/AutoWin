using System;
using AutoWin.DynType;

namespace AutoWin.Display.Support.Demos;

[Serializable]
[DisplayTypeDyn]
public class HostMethodShortcutDemo
{
    public string Name { get; set; } = "Shortcut demo host";
    public string LastRun { get; set; } = "No shortcut has run.";
    public int RunCount { get; set; }

    public string Action01() => Record(nameof(Action01));
    public string Action02() => Record(nameof(Action02));
    public string Action03() => Record(nameof(Action03));
    public string Action04() => Record(nameof(Action04));
    public string Action05() => Record(nameof(Action05));
    public string Action06() => Record(nameof(Action06));
    public string Action07() => Record(nameof(Action07));
    public string Action08() => Record(nameof(Action08));
    public string Action09() => Record(nameof(Action09));
    public string Action10() => Record(nameof(Action10));
    public string Action11() => Record(nameof(Action11));
    public string Action12() => Record(nameof(Action12));

    public string NeedsArgument(string value)
    {
        return Record($"{nameof(NeedsArgument)}: {value}");
    }

    public string RepeatMessage(int count, string suffix)
    {
        return Record($"{nameof(RepeatMessage)}: {count} x {suffix}");
    }

    public string SetDemoMode(ShortcutDemoMode mode)
    {
        return Record($"{nameof(SetDemoMode)}: {mode}");
    }

    private string Record(string actionName)
    {
        this.RunCount++;
        this.LastRun = $"{this.Name}: {actionName} run #{this.RunCount}.";
        return this.LastRun;
    }
}

public enum ShortcutDemoMode
{
    Draft,
    Review,
    Final
}

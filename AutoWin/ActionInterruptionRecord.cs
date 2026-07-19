namespace AutoWin;

using System;

[Serializable]
public sealed class ActionInterruptionRecord
{
    public DateTimeOffset InterruptedAt { get; init; } = DateTimeOffset.Now;

    public string Reason { get; init; } = "";

    public string HostId { get; init; } = "";

    public string HostType { get; init; } = "";

    public string ExtensionMember { get; init; } = "";

    public string Location { get; init; } = "";

    public override string ToString()
    {
        string member = string.IsNullOrWhiteSpace(this.ExtensionMember)
            ? "script"
            : this.ExtensionMember;
        return string.IsNullOrWhiteSpace(this.Location)
            ? "Interrupted in " + member + "."
            : "Interrupted in " + member + " at " + this.Location + ".";
    }
}

using AutoWin.DynType;
using System;

namespace AutoWin.Display;

[Serializable]
public enum MethodRunnerIssueSeverity
{
    Info,
    Warning,
    Error
}

[Serializable]
public sealed class MethodRunnerIssue
{
    public MethodRunnerIssueSeverity Severity { get; set; }
    public string ArgName { get; set; }
    public string SourcePath { get; set; }
    public string Message { get; set; }

    [DisplayMemberDyn(NotDisplayed = true)]
    public Exception Exception { get; set; }

    public override string ToString()
    {
        return string.IsNullOrEmpty(this.ArgName)
            ? $"{this.Severity}: {this.Message}"
            : $"{this.Severity}: {this.ArgName} - {this.Message}";
    }
}

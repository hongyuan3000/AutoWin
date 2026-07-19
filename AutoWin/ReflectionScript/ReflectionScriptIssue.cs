namespace AutoWin.ReflectionScript;

public sealed record ReflectionScriptIssue(
    ReflectionScriptIssueSeverity Severity,
    string Message,
    string Location = null,
    string Code = null,
    string Kind = null,
    string MemberName = null)
{
    public string DisplayMessage => ReflectionScriptSourceLocation.FormatMessage(this.Location, this.Message);
}

public enum ReflectionScriptIssueSeverity
{
    Info,
    Warning,
    Error
}

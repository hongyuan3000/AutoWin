using AutoWin.DynType;

namespace AutoWin.ReflectionScript;

public sealed class ReflectionScriptResolveResult
{
    public bool Success => this.Kind is not ReflectionScriptResolveKind.Missing
        and not ReflectionScriptResolveKind.AccessDenied;

    public ReflectionScriptResolveKind Kind { get; init; }

    public DynHost Host { get; init; }

    public DynMember DynMember { get; init; }

    public object Value { get; init; }

    public string ErrorMessage { get; init; }

    public string ErrorKind { get; init; }

    public string ErrorCode { get; init; }

    public string ErrorMember { get; init; }

    public static ReflectionScriptResolveResult FromValue(
        ReflectionScriptResolveKind kind,
        object value,
        DynHost host = null,
        DynMember member = null)
    {
        return new ReflectionScriptResolveResult
        {
            Kind = kind,
            Value = value,
            Host = host,
            DynMember = member
        };
    }

    public static ReflectionScriptResolveResult Missing(string memberName)
    {
        return new ReflectionScriptResolveResult
        {
            Kind = ReflectionScriptResolveKind.Missing,
            ErrorMessage = "Member not found: " + memberName,
            ErrorKind = ReflectionScriptResult.KindMember,
            ErrorCode = ReflectionScriptResult.CodeMemberNotFound,
            ErrorMember = memberName
        };
    }

    public static ReflectionScriptResolveResult MissingOnNull(string memberName)
    {
        return new ReflectionScriptResolveResult
        {
            Kind = ReflectionScriptResolveKind.Missing,
            ErrorMessage = "Member not found: " + memberName + " (target value is null)",
            ErrorKind = ReflectionScriptResult.KindMember,
            ErrorCode = ReflectionScriptResult.CodeMemberNotFound,
            ErrorMember = memberName
        };
    }

    public static ReflectionScriptResolveResult AccessDenied(string memberName)
    {
        return new ReflectionScriptResolveResult
        {
            Kind = ReflectionScriptResolveKind.AccessDenied,
            ErrorMessage = "Access denied: " + memberName,
            ErrorKind = ReflectionScriptResult.KindPolicy,
            ErrorCode = ReflectionScriptResult.CodePolicyDenied,
            ErrorMember = memberName
        };
    }
}

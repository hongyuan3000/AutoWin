using AutoWin.DynType;

namespace AutoWin.ReflectionScript;

public sealed class ReflectionScriptExecutionRequest
{
    public DynHost Host { get; init; }

    public ReflectionScriptContext Context { get; init; }

    public ReflectionScriptAccessPolicy AccessPolicy { get; init; }

    public string MemberName { get; init; }

    public string Source { get; init; }

    public object[] Args { get; init; } = [];

    public ReflectionScriptExecutionBudget ExecutionBudget { get; init; } = ReflectionScriptExecutionBudget.Default;
}

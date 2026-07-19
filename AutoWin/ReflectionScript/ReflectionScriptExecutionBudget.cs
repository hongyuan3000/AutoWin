using System;

namespace AutoWin.ReflectionScript;

public sealed class ReflectionScriptExecutionBudget
{
    public static ReflectionScriptExecutionBudget Unlimited { get; } = new()
    {
        MaxRunTime = null,
        MaxInstructionCount = null,
        AllowUserPrompt = true
    };

    public static ReflectionScriptExecutionBudget ForeignDefault { get; } = new()
    {
        MaxRunTime = TimeSpan.FromSeconds(5),
        MaxInstructionCount = 10_000,
        AllowUserPrompt = false
    };

    public static ReflectionScriptExecutionBudget Default => Unlimited;

    public TimeSpan? MaxRunTime { get; init; }

    public int? MaxInstructionCount { get; init; }

    public bool AllowUserPrompt { get; init; }

    public bool CapsLockSuspension { get; init; }
}

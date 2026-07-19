using System;

namespace AutoWin.ReflectionScript;

public static class ReflectionScriptRuntime
{
    private static IReflectionScriptExecutor executor = new ReflectionScriptInterpreter();

    public static IReflectionScriptExecutor Executor
    {
        get => executor;
        set => executor = value ?? throw new ArgumentNullException(nameof(value));
    }

    public static ReflectionScriptResult Execute(ReflectionScriptExecutionRequest request)
    {
        return Executor.Execute(request);
    }

}

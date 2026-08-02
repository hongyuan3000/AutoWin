namespace WinAutomator.Scripting;

using AutoWin.DynType;
using AutoWin.ReflectionScript;

public static class WinAutomatorScriptRuntime
{
    public static ReflectionScriptResult RunScript(
        string script,
        AutomatorRegistry? registry = null,
        IReadOnlyDictionary<string, object>? variables = null,
        ReflectionScriptAccessPolicy? accessPolicy = null,
        ReflectionScriptExecutionBudget? executionBudget = null)
    {
        registry ??= App.Automators
            ?? throw new InvalidOperationException("The WinAutomator registry is not available.");
        return AutoWin.AW.RunScript(
            script,
            variables,
            CreateGlobalFunctions(registry),
            accessPolicy,
            executionBudget);
    }

    public static IReadOnlyList<ReflectionScriptGlobalFunction> CreateGlobalFunctions(AutomatorRegistry registry)
    {
        ArgumentNullException.ThrowIfNull(registry);
        return
        [
            new ReflectionScriptGlobalFunction(
                "GetAutomator",
                typeof(DynHost),
                [("name", typeof(string))],
                args => GetAutomator(registry, (string)args[0]),
                "Return an Automator host by name.")
        ];
    }

    private static DynHost GetAutomator(AutomatorRegistry registry, string name)
    {
        return registry.GetHost(name)
            ?? throw new InvalidOperationException("Automator not found: " + (name ?? ""));
    }
}

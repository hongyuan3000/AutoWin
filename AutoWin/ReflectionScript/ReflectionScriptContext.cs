using System;
using System.Collections.Generic;
using AutoWin.DynType;

namespace AutoWin.ReflectionScript;

public sealed class ReflectionScriptContext
{
    public ReflectionScriptContext(DynHost host = null, ReflectionScriptAccessPolicy accessPolicy = null)
    {
        if (host is null)
        {
            host = new DynHost(new object(), typeof(object));
            this.CreatedDefaultHost = true;
        }

        this.Host = host;
        this.AccessPolicy = accessPolicy ?? new ReflectionScriptAccessPolicy();
    }

    public DynHost Host { get; }

    public DynHost RootHost => this.Host.RootHost;

    public object This => this.Host.Data;

    public bool CreatedDefaultHost { get; }

    public ReflectionScriptAccessPolicy AccessPolicy { get; set; }

    public Dictionary<string, object> Variables { get; } = new(StringComparer.Ordinal);

    public Dictionary<string, ReflectionScriptGlobalFunction> GlobalFunctions { get; } = new(StringComparer.Ordinal);

    public void AddGlobalFunction(ReflectionScriptGlobalFunction function)
    {
        ArgumentNullException.ThrowIfNull(function);
        this.GlobalFunctions[function.Name] = function;
    }

    public List<ReflectionScriptIssue> Issues { get; } = new();

    public List<string> PrintOutput { get; } = new();

    public ReflectionScriptExecutionBudget ExecutionBudget { get; set; } = ReflectionScriptExecutionBudget.Default;
}

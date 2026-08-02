using System;
using System.Collections.Generic;
using System.Linq;
using AutoWin.DynType;

namespace AutoWin.ReflectionScript;

public enum ReflectionScriptExecutionProfile
{
    Local,
    Foreign
}

public static class ReflectionScriptExecutionRequestFactory
{
    public const string ContextVariablesAttachmentKey = "ReflectionScript.ContextVariables";
    public const string ContextGlobalFunctionsAttachmentKey = "ReflectionScript.ContextGlobalFunctions";

    public static ReflectionScriptExecutionRequest Create(
        DynHost host,
        string source,
        string memberName = null,
        object[] args = null,
        ReflectionScriptExecutionBudget executionBudget = null,
        ReflectionScriptContext context = null,
        ReflectionScriptAccessPolicy accessPolicy = null,
        ReflectionScriptExecutionProfile profile = ReflectionScriptExecutionProfile.Local)
    {
        host ??= new DynHost(new object(), typeof(object));
        accessPolicy = ResolveAccessPolicy(host, context, accessPolicy, profile);
        if (context is not null && !ReferenceEquals(context.AccessPolicy, accessPolicy))
        {
            throw new InvalidOperationException("ReflectionScript context access policy must match the execution request access policy.");
        }

        context ??= new ReflectionScriptContext(host, accessPolicy);
        AddAttachedContextVariables(host, context);
        AddAttachedContextGlobalFunctions(host, context);
        bool isForeign = ReflectionScriptAccessPolicy.IsForeignHost(host);

        return new ReflectionScriptExecutionRequest
        {
            Host = host,
            Context = context,
            AccessPolicy = accessPolicy,
            MemberName = memberName,
            Source = source ?? "",
            Args = args ?? [],
            ExecutionBudget = executionBudget ?? ResolveExecutionBudget(isForeign)
        };
    }

    public static ReflectionScriptExecutionRequest CreateForeign(
        DynHost host,
        string source,
        string memberName = null,
        object[] args = null,
        ReflectionScriptExecutionBudget executionBudget = null,
        ReflectionScriptContext context = null,
        ReflectionScriptAccessPolicy accessPolicy = null)
    {
        return Create(
            host,
            source,
            memberName,
            args,
            executionBudget,
            context,
            accessPolicy,
            ReflectionScriptExecutionProfile.Foreign);
    }

    public static ReflectionScriptAccessPolicy CreateForeignAccessPolicy()
    {
        ReflectionScriptAccessPolicy policy = new()
        {
            RequireExplicitClrAllowRulesForForeignHosts = true,
            RequireExplicitDynAllowRulesForForeignHosts = true,
            RequireApprovedAssemblyForForeignClrAccess = true,
            ForeignHelperAccess = ReflectionScriptForeignHelperAccess.Standard
        };
        policy.ApproveAssembly(typeof(ReflectionScriptError).Assembly);
        return policy;
    }

    public static ReflectionScriptAccessPolicy CreateForeignExtensionMemberExchangeAccessPolicy()
    {
        ReflectionScriptAccessPolicy policy = CreateForeignAccessPolicy();
        policy.RequireSafeReflectionScriptForForeignExtensionMembers = true;
        policy.ForeignHelperAccess = ReflectionScriptForeignHelperAccess.EmInspect
            | ReflectionScriptForeignHelperAccess.EmImport
            | ReflectionScriptForeignHelperAccess.ReceptorInspect
            | ReflectionScriptForeignHelperAccess.ReceptorReceive
            | ReflectionScriptForeignHelperAccess.ReceptorTrial
            | ReflectionScriptForeignHelperAccess.ReceptorAccept;
        return policy;
    }

    private static ReflectionScriptAccessPolicy ResolveAccessPolicy(
        DynHost host,
        ReflectionScriptContext context,
        ReflectionScriptAccessPolicy accessPolicy,
        ReflectionScriptExecutionProfile profile)
    {
        bool isForeign = profile == ReflectionScriptExecutionProfile.Foreign
            || ReflectionScriptAccessPolicy.IsForeignHost(host);
        if (isForeign)
        {
            ReflectionScriptAccessPolicy.SetForeignHost(host);
            if (accessPolicy is not null)
            {
                return accessPolicy;
            }

            if (ReflectionScriptAccessPolicy.TryGetHostAccessPolicy(host, out ReflectionScriptAccessPolicy hostPolicy))
            {
                return hostPolicy;
            }

            return CreateForeignAccessPolicy();
        }

        if (accessPolicy is not null)
        {
            return accessPolicy;
        }

        if (context?.AccessPolicy is not null)
        {
            return context.AccessPolicy;
        }

        return ReflectionScriptAccessPolicy.TryGetHostAccessPolicy(host, out ReflectionScriptAccessPolicy attachedPolicy)
            ? attachedPolicy
            : new ReflectionScriptAccessPolicy();
    }

    private static ReflectionScriptExecutionBudget ResolveExecutionBudget(bool isForeign)
    {
        return isForeign
            ? ReflectionScriptExecutionBudget.ForeignDefault
            : ReflectionScriptExecutionBudget.Unlimited;
    }

    private static void AddAttachedContextVariables(DynHost host, ReflectionScriptContext context)
    {
        if (!host.Attachments.TryGetValue(ContextVariablesAttachmentKey, out object attached)
            || attached is not IEnumerable<KeyValuePair<string, object>> variables)
        {
            return;
        }

        foreach (KeyValuePair<string, object> variable in variables)
        {
            if (!string.IsNullOrWhiteSpace(variable.Key)
                && !context.Variables.ContainsKey(variable.Key))
            {
                context.Variables[variable.Key] = variable.Value;
            }
        }
    }

    private static void AddAttachedContextGlobalFunctions(DynHost host, ReflectionScriptContext context)
    {
        if (!host.Attachments.TryGetValue(ContextGlobalFunctionsAttachmentKey, out object attached)
            || attached is not IEnumerable<ReflectionScriptGlobalFunction> functions)
        {
            return;
        }

        foreach (ReflectionScriptGlobalFunction function in functions.Where(function => function is not null))
        {
            if (!context.GlobalFunctions.ContainsKey(function.Name))
            {
                context.GlobalFunctions[function.Name] = function;
            }
        }
    }
}

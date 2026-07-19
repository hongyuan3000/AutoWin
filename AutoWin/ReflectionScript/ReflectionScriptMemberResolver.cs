using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using AutoWin.DynType;

namespace AutoWin.ReflectionScript;

public sealed class ReflectionScriptMemberResolver
{
    private readonly ReflectionScriptAccessPolicy accessPolicy;

    public ReflectionScriptMemberResolver(ReflectionScriptAccessPolicy accessPolicy = null)
    {
        this.accessPolicy = accessPolicy ?? new ReflectionScriptAccessPolicy();
    }

    public ReflectionScriptResolveResult ResolveSymbol(ReflectionScriptContext context, string symbol)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (symbol == "host")
        {
            return ReflectionScriptResolveResult.FromValue(ReflectionScriptResolveKind.Literal, context.Host, context.Host);
        }

        if (symbol == "this")
        {
            return ReflectionScriptResolveResult.FromValue(ReflectionScriptResolveKind.Literal, context.This, context.Host);
        }

        if (symbol == "root")
        {
            return ReflectionScriptResolveResult.FromValue(ReflectionScriptResolveKind.Literal, context.RootHost, context.RootHost);
        }

        if (symbol == "results")
        {
            if (!context.AccessPolicy.CanUseForeignHelper(context.Host, ReflectionScriptForeignHelperAccess.ResultsRead))
            {
                return ReflectionScriptResolveResult.AccessDenied("host.results");
            }

            return ReflectionScriptResolveResult.FromValue(
                ReflectionScriptResolveKind.Literal,
                new ReflectionScriptRunResultClipboard(context.Host, context.AccessPolicy));
        }

        if (symbol == "policy")
        {
            if (!ReflectionScriptInterpreter.CanResolvePolicyHelper(context.Host, context.AccessPolicy))
            {
                return ReflectionScriptResolveResult.AccessDenied("host.policy");
            }

            return ReflectionScriptResolveResult.FromValue(
                ReflectionScriptResolveKind.Literal,
                new ReflectionScriptPolicyHelper(context.Host, context));
        }

        if (context.Variables.TryGetValue(symbol, out object value))
        {
            return ReflectionScriptResolveResult.FromValue(ReflectionScriptResolveKind.Variable, value);
        }

        return ReflectionScriptResolveResult.Missing(symbol);
    }

    public ReflectionScriptResolveResult ResolveHostMember(DynHost host, string memberName)
    {
        return ResolveHostMember(host, memberName, this.accessPolicy);
    }

    public ReflectionScriptResolveResult ResolveHostMember(DynHost host, string memberName, ReflectionScriptAccessPolicy accessPolicy)
    {
        ArgumentNullException.ThrowIfNull(host);
        accessPolicy ??= this.accessPolicy;

        ReflectionScriptResolveResult extensionResult = ResolveCurrentHostExtensionMember(host, memberName, accessPolicy);
        if (extensionResult.Success || extensionResult.Kind == ReflectionScriptResolveKind.AccessDenied)
        {
            return extensionResult;
        }

        ReflectionScriptResolveResult attachedResult = ResolveAttachedMember(host, memberName, accessPolicy);
        if (attachedResult.Success || attachedResult.Kind == ReflectionScriptResolveKind.AccessDenied)
        {
            return attachedResult;
        }

        return ResolveDataMember(host, memberName, accessPolicy);
    }

    public ReflectionScriptResolveResult ResolveThisMember(ReflectionScriptContext context, string memberName)
    {
        ArgumentNullException.ThrowIfNull(context);
        return ResolveDataMember(context.Host, memberName, context.AccessPolicy);
    }

    public ReflectionScriptResult SetHostMember(DynHost host, string memberName, object value)
    {
        return SetHostMember(host, memberName, value, this.accessPolicy);
    }

    public ReflectionScriptResult SetHostMember(DynHost host, string memberName, object value, ReflectionScriptAccessPolicy accessPolicy)
    {
        ArgumentNullException.ThrowIfNull(host);
        accessPolicy ??= this.accessPolicy;

        ReflectionScriptResult extensionResult = SetCurrentHostExtensionMember(host, memberName, value, accessPolicy);
        if (!IsMemberNotFound(extensionResult))
        {
            return extensionResult;
        }

        if (extensionResult.Success)
        {
            return extensionResult;
        }

        ReflectionScriptResult attachedResult = SetAttachedMember(host, memberName, value, accessPolicy);
        if (!IsMemberNotFound(attachedResult))
        {
            return attachedResult;
        }

        if (attachedResult.Success)
        {
            return attachedResult;
        }

        return SetDataMember(host, memberName, value, accessPolicy);
    }

    public ReflectionScriptResult SetThisMember(ReflectionScriptContext context, string memberName, object value)
    {
        ArgumentNullException.ThrowIfNull(context);
        return SetDataMember(context.Host, memberName, value, context.AccessPolicy);
    }

    public ReflectionScriptResult InvokeHostMember(DynHost host, string memberName, object[] args)
    {
        return InvokeHostMember(host, memberName, args, this.accessPolicy);
    }

    public ReflectionScriptResult InvokeHostMember(DynHost host, string memberName, object[] args, ReflectionScriptAccessPolicy accessPolicy)
    {
        ArgumentNullException.ThrowIfNull(host);
        accessPolicy ??= this.accessPolicy;

        ReflectionScriptResult extensionResult = InvokeCurrentHostExtensionMember(host, memberName, args, accessPolicy);
        if (!IsMemberNotFound(extensionResult))
        {
            return extensionResult;
        }

        ReflectionScriptResult attachedResult = InvokeAttachedMember(host, memberName, args, accessPolicy);
        if (!IsMemberNotFound(attachedResult))
        {
            return attachedResult;
        }

        return InvokeDataMember(host, memberName, args, accessPolicy);
    }

    public ReflectionScriptResult InvokeThisMember(ReflectionScriptContext context, string memberName, object[] args)
    {
        ArgumentNullException.ThrowIfNull(context);
        return InvokeDataMember(context.Host, memberName, args, context.AccessPolicy);
    }

    public ReflectionScriptResolveResult ResolveDataMember(DynHost host, string memberName)
    {
        return ResolveDataMember(host, memberName, this.accessPolicy);
    }

    public ReflectionScriptResolveResult ResolveDataMember(DynHost host, string memberName, ReflectionScriptAccessPolicy accessPolicy)
    {
        ArgumentNullException.ThrowIfNull(host);
        accessPolicy ??= this.accessPolicy;

        DynProperty property = host.MyDataClass.Properties.FirstOrDefault(p => p.Name == memberName);
        if (property is not null)
        {
            if (!accessPolicy.CanAccess(host, property, ReflectionScriptAccessCapability.Read))
            {
                return ReflectionScriptResolveResult.AccessDenied(memberName);
            }

            return ReflectionScriptResolveResult.FromValue(
                ReflectionScriptResolveKind.DataDynMember,
                property.GetValue(host),
                host,
                property);
        }

        DynMethod method = host.MyDataClass.Methods.FirstOrDefault(m => m.Name == memberName);
        if (method is not null)
        {
            if (!accessPolicy.CanAccess(host, method, ReflectionScriptAccessCapability.Execute))
            {
                return ReflectionScriptResolveResult.AccessDenied(memberName);
            }

            return ReflectionScriptResolveResult.FromValue(
                ReflectionScriptResolveKind.DataDynMember,
                method,
                host,
                method);
        }

        return ReflectionScriptResolveResult.Missing(memberName);
    }

    private ReflectionScriptResult SetDataMember(DynHost host, string memberName, object value, ReflectionScriptAccessPolicy accessPolicy)
    {
        accessPolicy ??= this.accessPolicy;
        DynProperty property = host.MyDataClass.Properties.FirstOrDefault(p => p.Name == memberName);
        if (property is null)
        {
            return ReflectionScriptResult.MemberNotFound(memberName);
        }

        if (!accessPolicy.CanAccess(host, property, ReflectionScriptAccessCapability.Write))
        {
            return ReflectionScriptResult.AccessDenied(memberName);
        }

        if (!property.canWrite)
        {
            return ReflectionScriptResult.MemberNotWritable(memberName);
        }

        if (!ReflectionScriptInterpreter.TryCastValue(value, property.ReturnType, out object convertedValue, out string errorMessage))
        {
            return ReflectionScriptResult.ConversionError(errorMessage);
        }

        try
        {
            property.SetValue(host, convertedValue);
            return ReflectionScriptResult.FromValue(convertedValue);
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or NotSupportedException or TargetInvocationException)
        {
            return ReflectionScriptResult.MemberSetError(
                memberName,
                "Cannot set member " + memberName + ": " + GetInnermostMessage(ex));
        }
    }

    private ReflectionScriptResult InvokeDataMember(DynHost host, string memberName, object[] args, ReflectionScriptAccessPolicy accessPolicy)
    {
        accessPolicy ??= this.accessPolicy;
        args ??= [];
        DynMethod[] methods = host.MyDataClass.Methods
            .Where(m => m.Name == memberName)
            .ToArray();
        if (methods.Length == 0)
        {
            return ReflectionScriptResult.MemberNotFound(memberName);
        }

        if (!TryBindDynMethod(memberName, methods, args, out DynMethod method, out object[] convertedArgs, out string errorMessage))
        {
            return ReflectionScriptResult.ArgumentError(errorMessage);
        }

        if (!accessPolicy.CanAccess(host, method, ReflectionScriptAccessCapability.Execute))
        {
            return ReflectionScriptResult.AccessDenied(memberName);
        }

        try
        {
            return ReflectionScriptResult.FromValue(method.invoke(host, convertedArgs));
        }
        catch (Exception ex)
        {
            return FormatInvokeError(memberName, ex);
        }
    }

    private ReflectionScriptResolveResult ResolveCurrentHostExtensionMember(DynHost host, string memberName, ReflectionScriptAccessPolicy accessPolicy)
    {
        accessPolicy ??= this.accessPolicy;
        if (!TryResolveCurrentHostExtensionMember(host, memberName, out string resolvedName, out DynMember member))
        {
            return ReflectionScriptResolveResult.Missing(memberName);
        }

        ReflectionScriptAccessCapability capability = member is DynMethod
            ? ReflectionScriptAccessCapability.Execute
            : ReflectionScriptAccessCapability.Read;
        if (!accessPolicy.CanAccess(host, member, capability, isExtensionMember: true))
        {
            return ReflectionScriptResolveResult.AccessDenied(resolvedName);
        }

        object value = member is DynProperty property
            ? property.GetValue(host)
            : member;

        return ReflectionScriptResolveResult.FromValue(
            ReflectionScriptResolveKind.ExtensionMember,
            value,
            host,
            member);
    }

    private ReflectionScriptResult SetCurrentHostExtensionMember(DynHost host, string memberName, object value, ReflectionScriptAccessPolicy accessPolicy)
    {
        accessPolicy ??= this.accessPolicy;
        if (!TryResolveCurrentHostExtensionMember(host, memberName, out string resolvedName, out DynMember member))
        {
            return ReflectionScriptResult.MemberNotFound(memberName);
        }

        if (!accessPolicy.CanAccess(host, member, ReflectionScriptAccessCapability.Write, isExtensionMember: true))
        {
            return ReflectionScriptResult.AccessDenied(resolvedName);
        }

        if (member is not DynProperty property)
        {
            return ReflectionScriptResult.MemberNotWritable(
                memberName,
                errorMessage: "Member is not settable: " + memberName);
        }

        if (!property.canWrite)
        {
            return ReflectionScriptResult.MemberNotWritable(memberName);
        }

        if (!ReflectionScriptInterpreter.TryCastValue(value, property.ReturnType, out object convertedValue, out string errorMessage))
        {
            return ReflectionScriptResult.ConversionError(errorMessage);
        }

        try
        {
            property.SetValue(host, convertedValue);
            host.RebuildAttachedExtensionMembers();
            return ReflectionScriptResult.FromValue(convertedValue);
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or NotSupportedException or TargetInvocationException)
        {
            return ReflectionScriptResult.MemberSetError(
                memberName,
                "Cannot set member " + memberName + ": " + GetInnermostMessage(ex));
        }
    }

    private ReflectionScriptResult InvokeCurrentHostExtensionMember(DynHost host, string memberName, object[] args, ReflectionScriptAccessPolicy accessPolicy)
    {
        accessPolicy ??= this.accessPolicy;
        if (!TryResolveCurrentHostExtensionMember(host, memberName, out string resolvedName, out DynMember member))
        {
            return ReflectionScriptResult.MemberNotFound(memberName);
        }

        if (!accessPolicy.CanAccess(host, member, ReflectionScriptAccessCapability.Execute, isExtensionMember: true))
        {
            return ReflectionScriptResult.AccessDenied(resolvedName);
        }

        if (member is not DynMethod method)
        {
            return ReflectionScriptResult.MemberNotInvokable(memberName);
        }

        try
        {
            if (!TryBindDynMethod(resolvedName, [method], args ?? [], out DynMethod boundMethod, out object[] convertedArgs, out string errorMessage))
            {
                return ReflectionScriptResult.ArgumentError(errorMessage);
            }

            return ReflectionScriptResult.FromValue(boundMethod.invoke(host, convertedArgs));
        }
        catch (Exception ex)
        {
            return FormatInvokeError(memberName, ex);
        }
    }

    private ReflectionScriptResolveResult ResolveAttachedMember(DynHost host, string memberName, ReflectionScriptAccessPolicy accessPolicy)
    {
        accessPolicy ??= this.accessPolicy;
        DynProperty property = host.AttachedProperties.FirstOrDefault(p =>
            p.Name == memberName
            && p.Attributes?.Any(a => a is ProjectedExtensionMemberDynAttribute) != true);

        if (property is not null)
        {
            if (!accessPolicy.CanAccess(host, property, ReflectionScriptAccessCapability.Read))
            {
                return ReflectionScriptResolveResult.AccessDenied(memberName);
            }

            return ReflectionScriptResolveResult.FromValue(
                ReflectionScriptResolveKind.AttachedMember,
                property.GetValue(host),
                host,
                property);
        }

        DynMethod method = host.AttachedMethods.FirstOrDefault(m =>
            m.Name == memberName
            && m.Attributes?.Any(a => a is ProjectedExtensionMemberDynAttribute) != true);

        if (method is not null)
        {
            if (!accessPolicy.CanAccess(host, method, ReflectionScriptAccessCapability.Execute))
            {
                return ReflectionScriptResolveResult.AccessDenied(memberName);
            }

            return ReflectionScriptResolveResult.FromValue(
                ReflectionScriptResolveKind.AttachedMember,
                method,
                host,
                method);
        }

        return ReflectionScriptResolveResult.Missing(memberName);
    }

    private ReflectionScriptResult SetAttachedMember(DynHost host, string memberName, object value, ReflectionScriptAccessPolicy accessPolicy)
    {
        accessPolicy ??= this.accessPolicy;
        DynProperty property = host.AttachedProperties.FirstOrDefault(p =>
            p.Name == memberName
            && p.Attributes?.Any(a => a is ProjectedExtensionMemberDynAttribute) != true);

        if (property is null)
        {
            return ReflectionScriptResult.MemberNotFound(memberName);
        }

        if (!accessPolicy.CanAccess(host, property, ReflectionScriptAccessCapability.Write))
        {
            return ReflectionScriptResult.AccessDenied(memberName);
        }

        if (!property.canWrite)
        {
            return ReflectionScriptResult.MemberNotWritable(memberName);
        }

        if (!ReflectionScriptInterpreter.TryCastValue(value, property.ReturnType, out object convertedValue, out string errorMessage))
        {
            return ReflectionScriptResult.ConversionError(errorMessage);
        }

        try
        {
            property.SetValue(host, convertedValue);
            return ReflectionScriptResult.FromValue(convertedValue);
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or NotSupportedException or TargetInvocationException)
        {
            return ReflectionScriptResult.MemberSetError(
                memberName,
                "Cannot set member " + memberName + ": " + GetInnermostMessage(ex));
        }
    }

    private ReflectionScriptResult InvokeAttachedMember(DynHost host, string memberName, object[] args, ReflectionScriptAccessPolicy accessPolicy)
    {
        accessPolicy ??= this.accessPolicy;
        args ??= [];
        DynMethod[] methods = host.AttachedMethods.Where(m =>
            m.Name == memberName
            && m.Attributes?.Any(a => a is ProjectedExtensionMemberDynAttribute) != true)
            .ToArray();

        if (methods.Length == 0)
        {
            return ReflectionScriptResult.MemberNotFound(memberName);
        }

        if (!TryBindDynMethod(memberName, methods, args, out DynMethod method, out object[] convertedArgs, out string errorMessage))
        {
            return ReflectionScriptResult.ArgumentError(errorMessage);
        }

        if (!accessPolicy.CanAccess(host, method, ReflectionScriptAccessCapability.Execute))
        {
            return ReflectionScriptResult.AccessDenied(memberName);
        }

        try
        {
            return ReflectionScriptResult.FromValue(method.invoke(host, convertedArgs));
        }
        catch (Exception ex)
        {
            return FormatInvokeError(memberName, ex);
        }
    }

    private static bool TryResolveCurrentHostExtensionMember(
        DynHost host,
        string memberName,
        out string resolvedName,
        out DynMember member)
    {
        resolvedName = memberName ?? "";
        member = null;
        if (host?.ExtensionMembers is null || string.IsNullOrWhiteSpace(memberName))
        {
            return false;
        }

        if (host.ExtensionMembers.TryGetValue(memberName, out member))
        {
            return true;
        }

        string[] keys = host.ExtensionMembers.Keys
            .Where(DynHost.IsCurrentHostExtensionKey)
            .ToArray();
        if (!ReflectionScriptExtensionMemberIdentity.TryResolveSingle(
            keys,
            memberName,
            out resolvedName,
            out _))
        {
            return false;
        }

        return host.ExtensionMembers.TryGetValue(resolvedName, out member);
    }

    private static bool IsMemberNotFound(ReflectionScriptResult result)
    {
        return !result.Success
            && string.Equals(result.ErrorCode, ReflectionScriptResult.CodeMemberNotFound, StringComparison.Ordinal);
    }

    private static bool TryBindDynMethod(
        string memberName,
        IEnumerable<DynMethod> methods,
        object[] args,
        out DynMethod method,
        out object[] convertedArgs,
        out string errorMessage)
    {
        method = null;
        convertedArgs = [];
        errorMessage = null;
        args ??= [];
        DynMethod[] candidates = methods?.ToArray() ?? [];

        List<DynMethodBinding> bindings = [];
        string lastError = null;
        foreach (DynMethod candidate in candidates)
        {
            if (!TryBindDynMethodCandidate(candidate, args, out object[] candidateArgs, out int score, out string candidateError))
            {
                lastError = candidateError;
                continue;
            }

            bindings.Add(new DynMethodBinding(candidate, candidateArgs, score));
        }

        if (bindings.Count == 0)
        {
            errorMessage = ReflectionScriptDynMemberFormatter.FormatDynOverloadMismatch(
                memberName,
                candidates,
                args,
                FormatTypeName,
                lastError);
            return false;
        }

        int bestScore = bindings.Min(b => b.Score);
        List<DynMethodBinding> bestBindings = bindings.Where(b => b.Score == bestScore).ToList();
        if (bestBindings.Count > 1)
        {
            errorMessage = "Ambiguous member overload: " + memberName
                + ". Actual arguments: " + ReflectionScriptDynMemberFormatter.FormatActualArguments(args, FormatTypeName)
                + ". Candidate signatures: " + string.Join("; ", bestBindings
                    .Select(binding => ReflectionScriptDynMemberFormatter.FormatSignature(binding.Method, FormatTypeName))
                    .Distinct(StringComparer.Ordinal));
            return false;
        }

        method = bestBindings[0].Method;
        convertedArgs = bestBindings[0].Args;
        return true;
    }

    private static bool TryBindDynMethodCandidate(DynMethod method, object[] args, out object[] convertedArgs, out int score, out string errorMessage)
    {
        if (method is MethodWrapperDynMethod wrappedMethod)
        {
            return TryBindParameterInfos(method.Name, wrappedMethod.Method.GetParameters(), args, out convertedArgs, out score, out errorMessage);
        }

        return TryConvertDynMethodArgs(method, args, out convertedArgs, out score, out errorMessage);
    }

    private static bool TryConvertDynMethodArgs(DynMethod method, object[] args, out object[] convertedArgs, out int score, out string errorMessage)
    {
        args ??= [];
        convertedArgs = args;
        score = 0;
        errorMessage = null;
        (string ParamName, Type ParamType)[] parameters = method.Params ?? [];
        int requiredCount = ReflectionScriptDynMemberFormatter.GetRequiredArgumentCount(method);

        if (args.Length < requiredCount || args.Length > parameters.Length)
        {
            errorMessage = ReflectionScriptDynMemberFormatter.FormatArgumentCountMismatch(
                method.Name,
                requiredCount,
                parameters.Length,
                args.Length);
            return false;
        }

        convertedArgs = new object[parameters.Length];
        for (int i = 0; i < parameters.Length; i++)
        {
            if (i >= args.Length)
            {
                ReflectionScriptDynMemberFormatter.TryGetDefaultValue(method, i, out convertedArgs[i]);
                score += 3;
                continue;
            }

            if (!TryConvertDynMethodArg(args[i], parameters[i].ParamType, out convertedArgs[i], out int argScore, out errorMessage))
            {
                return false;
            }

            score += argScore;
        }

        return true;
    }

    private static bool TryBindParameterInfos(string memberName, ParameterInfo[] parameters, object[] args, out object[] convertedArgs, out int score, out string errorMessage)
    {
        args ??= [];
        convertedArgs = [];
        score = 0;
        errorMessage = null;
        bool hasParamsArray = parameters.Length > 0 && IsParamsParameter(parameters[^1]);
        int requiredCount = parameters.Count(parameter => !parameter.IsOptional && !IsParamsParameter(parameter));
        if (args.Length < requiredCount)
        {
            errorMessage = ReflectionScriptDynMemberFormatter.FormatArgumentCountMismatch(
                memberName,
                requiredCount,
                parameters.Length,
                args.Length,
                hasParamsArray);
            return false;
        }

        if (!hasParamsArray && args.Length > parameters.Length)
        {
            errorMessage = ReflectionScriptDynMemberFormatter.FormatArgumentCountMismatch(
                memberName,
                requiredCount,
                parameters.Length,
                args.Length);
            return false;
        }

        convertedArgs = new object[parameters.Length];
        int argIndex = 0;
        for (int i = 0; i < parameters.Length; i++)
        {
            ParameterInfo parameter = parameters[i];
            if (IsParamsParameter(parameter))
            {
                Type elementType = parameter.ParameterType.GetElementType();
                if (elementType is null)
                {
                    convertedArgs = [];
                    errorMessage = "Invalid params array parameter.";
                    return false;
                }

                if (args.Length == parameters.Length
                    && TryConvertDynMethodArg(args[argIndex], parameter.ParameterType, out object convertedParamsValue, out int paramsArgumentScore, out _))
                {
                    convertedArgs[i] = convertedParamsValue;
                    score += paramsArgumentScore;
                    argIndex++;
                    continue;
                }

                int remainingCount = args.Length - argIndex;
                Array paramsArray = Array.CreateInstance(elementType, remainingCount);
                for (int j = 0; j < remainingCount; j++)
                {
                    if (!TryConvertDynMethodArg(args[argIndex + j], elementType, out object convertedParamValue, out int paramScore, out errorMessage))
                    {
                        convertedArgs = [];
                        return false;
                    }

                    paramsArray.SetValue(convertedParamValue, j);
                    score += paramScore + 1;
                }

                convertedArgs[i] = paramsArray;
                argIndex = args.Length;
                continue;
            }

            if (argIndex < args.Length)
            {
                if (!TryConvertDynMethodArg(args[argIndex], parameter.ParameterType, out convertedArgs[i], out int argumentScore, out errorMessage))
                {
                    convertedArgs = [];
                    return false;
                }

                score += argumentScore;
                argIndex++;
                continue;
            }

            if (parameter.IsOptional)
            {
                convertedArgs[i] = GetOptionalDefaultValue(parameter);
                score += 3;
                continue;
            }

            convertedArgs = [];
            errorMessage = ReflectionScriptDynMemberFormatter.FormatArgumentCountMismatch(
                memberName,
                requiredCount,
                parameters.Length,
                args.Length,
                hasParamsArray);
            return false;
        }

        return argIndex == args.Length;
    }

    private static bool IsParamsParameter(ParameterInfo parameter)
    {
        return parameter.GetCustomAttributes(typeof(ParamArrayAttribute), inherit: false).Length > 0;
    }

    private static object GetOptionalDefaultValue(ParameterInfo parameter)
    {
        if (parameter.DefaultValue is not DBNull)
        {
            return parameter.DefaultValue;
        }

        Type parameterType = Nullable.GetUnderlyingType(parameter.ParameterType) ?? parameter.ParameterType;
        return parameterType.IsValueType ? Activator.CreateInstance(parameterType) : null;
    }

    private static bool TryConvertDynMethodArg(object value, Type targetType, out object convertedValue, out int score, out string errorMessage)
    {
        convertedValue = value;
        score = 0;
        errorMessage = null;
        if (targetType is null || targetType == typeof(object))
        {
            score = value is null ? 0 : 1;
            return true;
        }

        Type conversionType = Nullable.GetUnderlyingType(targetType) ?? targetType;
        if (value is null)
        {
            if (!targetType.IsValueType || Nullable.GetUnderlyingType(targetType) is not null)
            {
                score = 1;
                return true;
            }

            errorMessage = "Cannot cast null to " + targetType.Name + ".";
            return false;
        }

        Type valueType = value.GetType();
        if (valueType == conversionType || valueType == targetType)
        {
            convertedValue = value;
            return true;
        }

        if (targetType.IsAssignableFrom(valueType))
        {
            score = 1;
            convertedValue = value;
            return true;
        }

        if (ReflectionScriptInterpreter.TryCastValue(value, targetType, out convertedValue, out errorMessage))
        {
            score = 2;
            return true;
        }

        return false;
    }

    private sealed record DynMethodBinding(DynMethod Method, object[] Args, int Score);

    private static string FormatTypeName(Type type)
    {
        return type?.Name ?? "object";
    }

    private static string GetInnermostMessage(Exception exception)
    {
        while (exception.InnerException is not null)
        {
            exception = exception.InnerException;
        }

        return exception.Message;
    }

    private static ReflectionScriptResult FormatInvokeError(string memberName, Exception exception)
    {
        string message = GetInnermostMessage(exception);
        return IsStructuredReflectionScriptError(message)
            ? ReflectionScriptResult.FromError(message)
            : ReflectionScriptResult.InvocationError(
                memberName,
                "Cannot invoke member " + memberName + ": " + message);
    }

    private static bool IsStructuredReflectionScriptError(string message)
    {
        return message?.StartsWith("Access denied:", StringComparison.Ordinal) == true
            || message?.StartsWith("Thrown error:", StringComparison.Ordinal) == true
            || message?.StartsWith("Member not found:", StringComparison.Ordinal) == true
            || message?.StartsWith("Function not found:", StringComparison.Ordinal) == true
            || message?.StartsWith("Constructor not found:", StringComparison.Ordinal) == true
            || message?.StartsWith("Cannot construct ", StringComparison.Ordinal) == true
            || message?.StartsWith("Cannot set member ", StringComparison.Ordinal) == true
            || message?.StartsWith("Cannot set static member ", StringComparison.Ordinal) == true
            || message?.StartsWith("Cannot invoke member ", StringComparison.Ordinal) == true
            || message?.StartsWith("Cannot invoke static member ", StringComparison.Ordinal) == true
            || message?.StartsWith("Cannot cast ", StringComparison.Ordinal) == true
            || message?.StartsWith("cast ", StringComparison.Ordinal) == true
            || message?.StartsWith("Indexer ", StringComparison.Ordinal) == true
            || message?.StartsWith("Indexed target ", StringComparison.Ordinal) == true
            || message?.StartsWith("Cannot get indexer:", StringComparison.Ordinal) == true
            || message?.StartsWith("Cannot set indexer:", StringComparison.Ordinal) == true
            || message?.StartsWith("Ambiguous indexer.", StringComparison.Ordinal) == true
            || message?.StartsWith("Execution instruction budget exceeded:", StringComparison.Ordinal) == true
            || message?.StartsWith("Execution time budget exceeded:", StringComparison.Ordinal) == true
            || message?.StartsWith("Arithmetic operator requires numeric operands:", StringComparison.Ordinal) == true
            || message?.StartsWith("Arithmetic error:", StringComparison.Ordinal) == true
            || message?.StartsWith("Division by zero.", StringComparison.Ordinal) == true;
    }
}

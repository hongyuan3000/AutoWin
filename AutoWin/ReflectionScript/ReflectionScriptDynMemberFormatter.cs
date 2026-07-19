using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using AutoWin.DynType;

namespace AutoWin.ReflectionScript;

internal static class ReflectionScriptDynMemberFormatter
{
    public static string FormatParameterText(DynMember member, Func<Type, string> formatTypeName)
    {
        if (member is MethodWrapperDynMethod wrappedMethod)
        {
            return FormatParameterText(wrappedMethod.Method.GetParameters(), formatTypeName);
        }

        return string.Join(", ", (member.Params ?? [])
            .Select((_, index) => FormatParameter(member, index, formatTypeName)));
    }

    public static string FormatDefaultParameterText(DynMember member, Func<Type, string> formatTypeName)
    {
        if (member is MethodWrapperDynMethod wrappedMethod)
        {
            return FormatDefaultParameterText(wrappedMethod.Method.GetParameters(), formatTypeName);
        }

        return string.Join(", ", (member.Params ?? [])
            .Select((_, index) => index)
            .Where(index => TryGetDefaultValue(member, index, out object _))
            .Select(index => FormatParameter(member, index, formatTypeName)));
    }

    public static string FormatParameterText(ParameterInfo[] parameters, Func<Type, string> formatTypeName)
    {
        return string.Join(", ", (parameters ?? [])
            .Select(parameter => FormatParameter(parameter, formatTypeName)));
    }

    public static string FormatDefaultParameterText(ParameterInfo[] parameters, Func<Type, string> formatTypeName)
    {
        return string.Join(", ", (parameters ?? [])
            .Where(parameter => parameter.IsOptional)
            .Select(parameter => FormatParameter(parameter, formatTypeName)));
    }

    public static string FormatParameter(DynMember member, int index, Func<Type, string> formatTypeName)
    {
        (string ParamName, Type ParamType)[] parameters = member.Params ?? [];
        if (index < 0 || index >= parameters.Length)
        {
            return "";
        }

        string typeName = formatTypeName(parameters[index].ParamType);
        string text = parameters[index].ParamName + " : " + typeName;
        if (TryGetDefaultValue(member, index, out object defaultValue))
        {
            text = parameters[index].ParamName + "? : " + typeName + " = " + FormatDefaultValue(defaultValue);
        }

        return text;
    }

    public static string FormatParameter(ParameterInfo parameter, Func<Type, string> formatTypeName)
    {
        if (parameter is null)
        {
            return "";
        }

        Type parameterType = parameter.ParameterType;
        string prefix = IsParamsParameter(parameter) ? "params " : "";
        string text = prefix + parameter.Name + " : " + formatTypeName(parameterType);
        if (parameter.IsOptional)
        {
            text = prefix + parameter.Name + "? : " + formatTypeName(parameterType) + " = " + FormatDefaultValue(GetOptionalDefaultValue(parameter));
        }

        return text;
    }

    public static string FormatSignature(DynMember member, Func<Type, string> formatTypeName)
    {
        string returnType = formatTypeName(member?.ReturnType ?? typeof(object));
        if (member is DynMethod)
        {
            return member.Name + "(" + FormatParameterText(member, formatTypeName) + ") : " + returnType;
        }

        return member.Name + " : " + returnType;
    }

    public static string FormatSignature(MethodBase method, Func<Type, string> formatTypeName)
    {
        string name = method?.Name == ".ctor"
            ? method.DeclaringType?.Name ?? "constructor"
            : method?.Name ?? "member";
        string returnType = method is MethodInfo methodInfo
            ? formatTypeName(methodInfo.ReturnType)
            : formatTypeName(method?.DeclaringType ?? typeof(object));
        return name + "(" + FormatParameterText(method?.GetParameters(), formatTypeName) + ") : " + returnType;
    }

    public static string FormatActualArguments(object[] args, Func<Type, string> formatTypeName)
    {
        args ??= [];
        if (args.Length == 0)
        {
            return "(none)";
        }

        return string.Join(", ", args.Select(arg => arg is null ? "null" : formatTypeName(arg.GetType())));
    }

    public static string FormatDynOverloadMismatch(string memberName, IEnumerable<DynMethod> candidates, object[] args, Func<Type, string> formatTypeName, string detail = null)
    {
        return FormatOverloadMismatchCore(
            memberName,
            candidates?.Select(candidate => FormatSignature(candidate, formatTypeName)) ?? [],
            args,
            formatTypeName,
            detail);
    }

    public static string FormatClrOverloadMismatch(string memberName, IEnumerable<MethodBase> candidates, object[] args, Func<Type, string> formatTypeName, string detail = null)
    {
        return FormatOverloadMismatchCore(
            memberName,
            candidates?.Select(candidate => FormatSignature(candidate, formatTypeName)) ?? [],
            args,
            formatTypeName,
            detail);
    }

    public static bool TryGetDefaultValue(DynMember member, int index, out object defaultValue)
    {
        (string ParamName, Type ParamType)[] parameters = member.Params ?? [];
        return TryGetDefaultValue(parameters.Length, member.ArgDefaultValues, index, out defaultValue);
    }

    public static bool TryGetDefaultValue(int parameterCount, object[] argDefaultValues, int index, out object defaultValue)
    {
        defaultValue = null;
        int defaultCount = Math.Min(argDefaultValues?.Length ?? 0, parameterCount);
        int defaultStartIndex = GetRequiredArgumentCount(parameterCount, argDefaultValues);
        if (index < defaultStartIndex || index - defaultStartIndex >= defaultCount)
        {
            return false;
        }

        defaultValue = argDefaultValues[index - defaultStartIndex];
        return true;
    }

    public static int GetRequiredArgumentCount(DynMember member)
    {
        return GetRequiredArgumentCount(member.Params?.Length ?? 0, member.ArgDefaultValues);
    }

    public static int GetRequiredArgumentCount(int parameterCount, object[] argDefaultValues)
    {
        int defaultCount = Math.Min(argDefaultValues?.Length ?? 0, parameterCount);
        return parameterCount - defaultCount;
    }

    public static string FormatArgumentCountMismatch(string memberName, int requiredCount, int maximumCount, int actualCount)
    {
        return FormatArgumentCountMismatch(memberName, requiredCount, maximumCount, actualCount, hasUnboundedMaximum: false);
    }

    public static string FormatArgumentCountMismatch(string memberName, int requiredCount, int maximumCount, int actualCount, bool hasUnboundedMaximum)
    {
        string expected = hasUnboundedMaximum
            ? "at least " + FormatCount(requiredCount)
            : requiredCount == maximumCount
                ? FormatCount(requiredCount)
                : requiredCount + " to " + FormatCount(maximumCount);

        string prefix = string.IsNullOrWhiteSpace(memberName)
            ? "Argument count mismatch"
            : "Argument count mismatch for member " + memberName;
        return prefix + ": expected " + expected + ", actual " + actualCount + ".";
    }

    public static string FormatDefaultValue(object value)
    {
        return value switch
        {
            null => "null",
            string text => "\"" + text.Replace("\"", "\"\"") + "\"",
            bool flag => flag ? "true" : "false",
            IFormattable formattable => formattable.ToString(null, System.Globalization.CultureInfo.InvariantCulture),
            _ => Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture) ?? ""
        };
    }

    public static object GetOptionalDefaultValue(ParameterInfo parameter)
    {
        if (parameter?.DefaultValue is not DBNull)
        {
            return parameter?.DefaultValue;
        }

        Type parameterType = Nullable.GetUnderlyingType(parameter.ParameterType) ?? parameter.ParameterType;
        return parameterType.IsValueType ? Activator.CreateInstance(parameterType) : null;
    }

    public static bool IsParamsParameter(ParameterInfo parameter)
    {
        return parameter?.GetCustomAttributes(typeof(ParamArrayAttribute), inherit: false).Length > 0;
    }

    private static string FormatOverloadMismatchCore(
        string memberName,
        IEnumerable<string> candidateSignatures,
        object[] args,
        Func<Type, string> formatTypeName,
        string detail)
    {
        string message = "Argument types do not match member " + memberName + ". Actual arguments: " + FormatActualArguments(args, formatTypeName) + ".";
        string[] signatures = (candidateSignatures ?? [])
            .Where(signature => !string.IsNullOrWhiteSpace(signature))
            .Distinct(StringComparer.Ordinal)
            .Take(8)
            .ToArray();
        if (signatures.Length > 0)
        {
            message += " Candidate signatures: " + string.Join("; ", signatures) + ".";
        }

        if (!string.IsNullOrWhiteSpace(detail))
        {
            message += " Last error: " + detail;
        }

        return message;
    }

    private static string FormatCount(int count)
    {
        return count == 1
            ? "1 argument"
            : count + " arguments";
    }
}

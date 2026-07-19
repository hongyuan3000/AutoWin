using System;
using System.Linq;
using System.Reflection;
using AutoWin.DynType;

namespace AutoWin.ReflectionScript;

public sealed class ReflectionScriptPrototypeHotSwapOptions
{
    public object[] ConstructorArguments { get; set; } = [];

    public bool RequireKnownContainerOwner { get; set; } = true;

    public ReflectionScriptPrototypeStateCloneOptions StateCloneOptions { get; set; } = new();
}

public sealed class ReflectionScriptPrototypeHotSwapResult
{
    public bool Success { get; init; }

    public string Status { get; init; } = "";

    public string Message { get; init; } = "";

    public object SourceData { get; init; }

    public object ReplacementData { get; init; }

    public string SourceTypeName { get; init; } = "";

    public string ReplacementTypeName { get; init; } = "";

    public bool UsedParentContainer { get; init; }

    public string ConstructorSignature { get; init; } = "";

    public ReflectionScriptPrototypeConstructorArgument[] ConstructorArguments { get; init; } = [];

    public ReflectionScriptPrototypeStateCloneReport StateCloneReport { get; init; }

    public ReflectionScriptPrototypeHotSwapIssue[] Issues { get; init; } = [];
}

public sealed class ReflectionScriptPrototypeConstructorArgument
{
    public string ParameterName { get; init; } = "";

    public string ParameterTypeName { get; init; } = "";

    public string SourceMemberName { get; init; } = "";

    public bool UsedDefaultValue { get; init; }
}

public sealed class ReflectionScriptPrototypeHotSwapIssue
{
    public string Code { get; init; } = "";

    public string Message { get; init; } = "";
}

public sealed class ReflectionScriptPrototypeHotSwapService
{
    public ReflectionScriptPrototypeHotSwapResult PreviewHotSwap(
        DynHost host,
        Type replacementType,
        ReflectionScriptPrototypeHotSwapOptions options = null)
    {
        if (replacementType is null)
        {
            throw new ArgumentNullException(nameof(replacementType));
        }

        options ??= new ReflectionScriptPrototypeHotSwapOptions();
        ReflectionScriptPrototypeReplacementCreateResult createResult = CreateReplacementInstance(host, replacementType, options);
        if (!createResult.Success)
        {
            return Failure(
                host,
                null,
                createResult.Status,
                createResult.Message);
        }

        return PreviewHotSwap(host, createResult.ReplacementData, options, createResult);
    }

    public ReflectionScriptPrototypeHotSwapResult PreviewHotSwap(
        DynHost host,
        object replacementData,
        ReflectionScriptPrototypeHotSwapOptions options = null)
    {
        return PreviewHotSwap(host, replacementData, options, null);
    }

    private ReflectionScriptPrototypeHotSwapResult PreviewHotSwap(
        DynHost host,
        object replacementData,
        ReflectionScriptPrototypeHotSwapOptions options,
        ReflectionScriptPrototypeReplacementCreateResult createResult)
    {
        options ??= new ReflectionScriptPrototypeHotSwapOptions();
        ReflectionScriptPrototypeHotSwapIssue[] preflightIssues = ValidateHotSwap(host, replacementData, options);
        if (preflightIssues.Length > 0)
        {
            return Failure(host, replacementData, preflightIssues[0].Code, preflightIssues[0].Message, preflightIssues);
        }

        object sourceData = host.Data;
        try
        {
            ReflectionScriptPrototypeStateCloneReport cloneReport =
                ReflectionScriptPrototypeStateCloneUtility.CopyInstanceState(
                    sourceData,
                    replacementData,
                    options.StateCloneOptions ?? new ReflectionScriptPrototypeStateCloneOptions());
            bool success = cloneReport.Success;
            return new ReflectionScriptPrototypeHotSwapResult
            {
                Success = success,
                Status = success ? "Ready" : "ReadyWithCloneErrors",
                Message = success
                    ? "Prototype host can be promoted to the evolved instance."
                    : "Prototype host can be promoted, but state copy reported errors.",
                SourceData = sourceData,
                ReplacementData = replacementData,
                SourceTypeName = FormatTypeName(sourceData?.GetType()),
                ReplacementTypeName = FormatTypeName(replacementData.GetType()),
                UsedParentContainer = host.ParentHost is not null,
                ConstructorSignature = createResult?.ConstructorSignature ?? "",
                ConstructorArguments = createResult?.ConstructorArguments ?? [],
                StateCloneReport = cloneReport
            };
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or TargetInvocationException)
        {
            return Failure(host, replacementData, "RS_HOTSWAP_PREFLIGHT_FAILED", ex.Message);
        }
    }

    public ReflectionScriptPrototypeHotSwapResult HotSwap(
        DynHost host,
        Type replacementType,
        ReflectionScriptPrototypeHotSwapOptions options = null)
    {
        if (replacementType is null)
        {
            throw new ArgumentNullException(nameof(replacementType));
        }

        options ??= new ReflectionScriptPrototypeHotSwapOptions();
        ReflectionScriptPrototypeReplacementCreateResult createResult = CreateReplacementInstance(host, replacementType, options);
        if (!createResult.Success)
        {
            return Failure(
                host,
                null,
                createResult.Status,
                createResult.Message);
        }

        return this.HotSwap(host, createResult.ReplacementData, options, createResult);
    }

    public ReflectionScriptPrototypeHotSwapResult HotSwap(
        DynHost host,
        object replacementData,
        ReflectionScriptPrototypeHotSwapOptions options = null)
    {
        return HotSwap(host, replacementData, options, null);
    }

    private ReflectionScriptPrototypeHotSwapResult HotSwap(
        DynHost host,
        object replacementData,
        ReflectionScriptPrototypeHotSwapOptions options,
        ReflectionScriptPrototypeReplacementCreateResult createResult)
    {
        options ??= new ReflectionScriptPrototypeHotSwapOptions();
        ReflectionScriptPrototypeHotSwapIssue[] preflightIssues = ValidateHotSwap(host, replacementData, options);
        if (preflightIssues.Length > 0)
        {
            return Failure(host, replacementData, preflightIssues[0].Code, preflightIssues[0].Message, preflightIssues);
        }

        object sourceData = host.Data;
        try
        {
            ReflectionScriptPrototypeStateCloneReport cloneReport =
                ReflectionScriptPrototypeStateCloneUtility.ReplaceHostData(
                    host,
                    replacementData,
                    options.StateCloneOptions ?? new ReflectionScriptPrototypeStateCloneOptions());
            bool success = cloneReport.Success;
            return new ReflectionScriptPrototypeHotSwapResult
            {
                Success = success,
                Status = success ? "Swapped" : "SwappedWithCloneErrors",
                Message = success
                    ? "Prototype host data was replaced with the evolved instance."
                    : "Prototype host data was replaced, but state copy reported errors.",
                SourceData = sourceData,
                ReplacementData = replacementData,
                SourceTypeName = FormatTypeName(sourceData?.GetType()),
                ReplacementTypeName = FormatTypeName(replacementData.GetType()),
                UsedParentContainer = host.ParentHost is not null,
                ConstructorSignature = createResult?.ConstructorSignature ?? "",
                ConstructorArguments = createResult?.ConstructorArguments ?? [],
                StateCloneReport = cloneReport
            };
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or TargetInvocationException)
        {
            return Failure(host, replacementData, "RS_HOTSWAP_FAILED", ex.Message);
        }
    }

    public ReflectionScriptPrototypeHotSwapIssue[] ValidateHotSwap(
        DynHost host,
        object replacementData,
        ReflectionScriptPrototypeHotSwapOptions options = null)
    {
        options ??= new ReflectionScriptPrototypeHotSwapOptions();
        if (host is null)
        {
            return [CreateIssue("RS_HOTSWAP_HOST_REQUIRED", "A host is required.")];
        }

        if (host.Data is null)
        {
            return [CreateIssue("RS_HOTSWAP_SOURCE_REQUIRED", "The host has no current data instance to replace.")];
        }

        if (replacementData is null)
        {
            return [CreateIssue("RS_HOTSWAP_REPLACEMENT_REQUIRED", "A replacement data instance is required.")];
        }

        if (options.RequireKnownContainerOwner && host.ParentHost is not null)
        {
            if (host.DefDp is null)
            {
                return [CreateIssue("RS_HOTSWAP_CONTAINER_UNKNOWN", "The child host has no defining container property.")];
            }

            if (!host.DefDp.canWrite)
            {
                return [CreateIssue("RS_HOTSWAP_CONTAINER_READONLY", "The child host's defining container property is not writable.")];
            }
        }

        Type definitionType = host.DefType;
        Type replacementType = replacementData.GetType();
        if (definitionType is not null
            && definitionType != typeof(object)
            && !definitionType.IsAssignableFrom(replacementType))
        {
            return
            [
                CreateIssue(
                    "RS_HOTSWAP_INCOMPATIBLE_TYPE",
                    "Replacement type " + FormatTypeName(replacementType)
                        + " is not assignable to host definition type " + FormatTypeName(definitionType) + ".")
            ];
        }

        return [];
    }

    private static ReflectionScriptPrototypeReplacementCreateResult CreateReplacementInstance(
        DynHost host,
        Type replacementType,
        ReflectionScriptPrototypeHotSwapOptions options)
    {
        object[] explicitArguments = options.ConstructorArguments ?? [];
        if (explicitArguments.Length > 0 || HasPublicParameterlessConstructor(replacementType))
        {
            try
            {
                object replacementData = Activator.CreateInstance(replacementType, explicitArguments);
                return new ReflectionScriptPrototypeReplacementCreateResult
                {
                    Success = true,
                    ReplacementData = replacementData
                };
            }
            catch (Exception ex) when (ex is MissingMethodException or MemberAccessException or ArgumentException or TargetInvocationException)
            {
                return new ReflectionScriptPrototypeReplacementCreateResult
                {
                    Status = "RS_HOTSWAP_CREATE_FAILED",
                    Message = "Could not create replacement instance: " + ex.Message
                };
            }
        }

        return TryCreateReplacementFromSourceState(host?.Data, replacementType);
    }

    private static ReflectionScriptPrototypeReplacementCreateResult TryCreateReplacementFromSourceState(
        object sourceData,
        Type replacementType)
    {
        if (sourceData is null)
        {
            return new ReflectionScriptPrototypeReplacementCreateResult
            {
                Status = "RS_HOTSWAP_CREATE_FAILED",
                Message = "Could not create replacement instance because the source data is null and no constructor arguments were supplied."
            };
        }

        foreach (ConstructorInfo constructor in replacementType.GetConstructors(BindingFlags.Instance | BindingFlags.Public)
            .OrderByDescending(item => item.GetParameters().Length))
        {
            ParameterInfo[] parameters = constructor.GetParameters();
            if (parameters.Length == 0)
            {
                continue;
            }

            object[] arguments = new object[parameters.Length];
            ReflectionScriptPrototypeConstructorArgument[] argumentReport =
                new ReflectionScriptPrototypeConstructorArgument[parameters.Length];
            bool matched = true;
            for (int i = 0; i < parameters.Length; i++)
            {
                ParameterInfo parameter = parameters[i];
                if (TryResolveConstructorArgument(sourceData, parameter, out object value, out string sourceMemberName))
                {
                    arguments[i] = value;
                    argumentReport[i] = CreateConstructorArgumentReport(parameter, sourceMemberName, usedDefaultValue: false);
                    continue;
                }

                if (parameter.HasDefaultValue)
                {
                    arguments[i] = parameter.DefaultValue;
                    argumentReport[i] = CreateConstructorArgumentReport(parameter, "", usedDefaultValue: true);
                    continue;
                }

                matched = false;
                break;
            }

            if (!matched)
            {
                continue;
            }

            try
            {
                return new ReflectionScriptPrototypeReplacementCreateResult
                {
                    Success = true,
                    ReplacementData = constructor.Invoke(arguments),
                    ConstructorSignature = FormatConstructorSignature(constructor),
                    ConstructorArguments = argumentReport
                };
            }
            catch (Exception ex) when (ex is TargetInvocationException or MemberAccessException or ArgumentException)
            {
                return new ReflectionScriptPrototypeReplacementCreateResult
                {
                    Status = "RS_HOTSWAP_CREATE_FAILED",
                    Message = "Could not create replacement instance from source state: " + ex.Message
                };
            }
        }

        return new ReflectionScriptPrototypeReplacementCreateResult
        {
            Status = "RS_HOTSWAP_CREATE_FAILED",
            Message = "Could not create replacement instance. Supply constructor arguments or expose source members matching the generated constructor parameter names."
        };
    }

    private static bool TryResolveConstructorArgument(
        object sourceData,
        ParameterInfo parameter,
        out object value,
        out string sourceMemberName)
    {
        value = null;
        sourceMemberName = "";
        string normalizedParameterName = NormalizeConstructorName(parameter.Name);
        BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        foreach (PropertyInfo property in sourceData.GetType().GetProperties(flags)
            .Where(item => item.GetIndexParameters().Length == 0)
            .OrderBy(item => item.Name, StringComparer.Ordinal))
        {
            if (!string.Equals(NormalizeConstructorName(property.Name), normalizedParameterName, StringComparison.Ordinal))
            {
                continue;
            }

            if (property.GetMethod is null)
            {
                continue;
            }

            object candidate = property.GetValue(sourceData);
            if (TryConvertConstructorValue(candidate, parameter.ParameterType, out value))
            {
                sourceMemberName = property.Name;
                return true;
            }
        }

        foreach (FieldInfo field in sourceData.GetType().GetFields(flags)
            .Where(item => !item.IsStatic)
            .OrderBy(item => item.Name, StringComparer.Ordinal))
        {
            if (!string.Equals(NormalizeConstructorName(field.Name), normalizedParameterName, StringComparison.Ordinal))
            {
                continue;
            }

            object candidate = field.GetValue(sourceData);
            if (TryConvertConstructorValue(candidate, parameter.ParameterType, out value))
            {
                sourceMemberName = field.Name;
                return true;
            }
        }

        return false;
    }

    private static bool TryConvertConstructorValue(object candidate, Type parameterType, out object value)
    {
        value = candidate;
        Type targetType = parameterType.IsByRef
            ? parameterType.GetElementType() ?? parameterType
            : parameterType;
        if (candidate is null)
        {
            return !targetType.IsValueType || Nullable.GetUnderlyingType(targetType) is not null;
        }

        Type candidateType = candidate.GetType();
        if (targetType.IsAssignableFrom(candidateType))
        {
            return true;
        }

        Type conversionType = Nullable.GetUnderlyingType(targetType) ?? targetType;
        if (candidate is IConvertible && typeof(IConvertible).IsAssignableFrom(conversionType))
        {
            try
            {
                value = Convert.ChangeType(candidate, conversionType, System.Globalization.CultureInfo.InvariantCulture);
                return true;
            }
            catch (Exception ex) when (ex is InvalidCastException or FormatException or OverflowException)
            {
                value = null;
            }
        }

        return false;
    }

    private static ReflectionScriptPrototypeHotSwapResult Failure(
        DynHost host,
        object replacementData,
        string code,
        string message,
        ReflectionScriptPrototypeHotSwapIssue[] issues = null)
    {
        issues ??= [CreateIssue(code, message)];
        object sourceData = host?.Data;
        return new ReflectionScriptPrototypeHotSwapResult
        {
            Success = false,
            Status = code,
            Message = message ?? "",
            SourceData = sourceData,
            ReplacementData = replacementData,
            SourceTypeName = FormatTypeName(sourceData?.GetType()),
            ReplacementTypeName = FormatTypeName(replacementData?.GetType()),
            UsedParentContainer = host?.ParentHost is not null,
            Issues = issues
        };
    }

    private static ReflectionScriptPrototypeHotSwapIssue CreateIssue(string code, string message)
    {
        return new ReflectionScriptPrototypeHotSwapIssue
        {
            Code = code ?? "",
            Message = message ?? ""
        };
    }

    private static string FormatTypeName(Type type)
    {
        return type?.FullName ?? type?.Name ?? "";
    }

    private static bool HasPublicParameterlessConstructor(Type type)
    {
        return type.GetConstructor(Type.EmptyTypes) is not null;
    }

    private static ReflectionScriptPrototypeConstructorArgument CreateConstructorArgumentReport(
        ParameterInfo parameter,
        string sourceMemberName,
        bool usedDefaultValue)
    {
        return new ReflectionScriptPrototypeConstructorArgument
        {
            ParameterName = parameter.Name ?? "",
            ParameterTypeName = FormatTypeName(parameter.ParameterType),
            SourceMemberName = sourceMemberName ?? "",
            UsedDefaultValue = usedDefaultValue
        };
    }

    private static string FormatConstructorSignature(ConstructorInfo constructor)
    {
        string parameters = string.Join(", ", constructor.GetParameters()
            .Select(parameter => FormatTypeName(parameter.ParameterType) + " " + parameter.Name));
        return FormatTypeName(constructor.DeclaringType) + "(" + parameters + ")";
    }

    private static string NormalizeConstructorName(string name)
    {
        return new string((name ?? "")
            .Where(char.IsLetterOrDigit)
            .Select(char.ToUpperInvariant)
            .ToArray());
    }

    private sealed class ReflectionScriptPrototypeReplacementCreateResult
    {
        public bool Success { get; init; }

        public string Status { get; init; } = "";

        public string Message { get; init; } = "";

        public object ReplacementData { get; init; }

        public string ConstructorSignature { get; init; } = "";

        public ReflectionScriptPrototypeConstructorArgument[] ConstructorArguments { get; init; } = [];
    }
}

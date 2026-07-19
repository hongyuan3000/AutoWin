namespace AutoWin.Display;

using AutoWin.DynType;
using System;
using System.Collections.Generic;
using System.Linq;

internal sealed class HostMethodResultBindingPlan
{
    public HostMethodResultBindingPlan(IReadOnlyDictionary<int, RunResult> resultBindings)
    {
        this.ResultBindings = resultBindings;
    }

    public IReadOnlyDictionary<int, RunResult> ResultBindings { get; }
}

internal static class HostMethodResultBindingService
{
    public static List<HostMethodShortcut> BuildCompatibleExtensionShortcuts(
        DynHost host,
        IReadOnlyList<RunResult> selectedResults,
        Type excludedBaseType = null,
        IEnumerable<string> excludedMethodNames = null)
    {
        if (host is null || selectedResults is null || selectedResults.Count == 0)
        {
            return [];
        }

        HashSet<string> excludedNames = HostMethodShortcutService.GetExcludedMethodNames(
            excludedBaseType,
            excludedMethodNames);
        List<DynMethod> methods = host.GetDataMethods()
            .Where(method => method is not null)
            .Where(method => HostMethodShortcutService.GetSourceKind(method) == HostMethodShortcutSourceKind.ExtensionMember)
            .Where(method => !method.IsNotDisplayed())
            .Where(method => !excludedNames.Contains(method.Name))
            .Where(method => TryCreatePlan(host, method, selectedResults, out _))
            .OrderBy(method => method.Params.Length)
            .ThenBy(HostMethodShortcutService.GetDisplayOrder)
            .ThenBy(HostMethodShortcutService.GetDisplayName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(method => method.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(method => method.signature, StringComparer.OrdinalIgnoreCase)
            .ToList();
        int digits = HostMethodShortcutService.GetShortcutDigitCount(methods.Count);
        return methods.Select((method, index) => new HostMethodShortcut
        {
            Host = host,
            Method = method,
            Number = index + 1,
            Shortcut = (index + 1).ToString("D" + digits)
        }).ToList();
    }

    public static bool TryCreatePlan(
        DynHost host,
        DynMethod method,
        IReadOnlyList<RunResult> selectedResults,
        out HostMethodResultBindingPlan plan)
    {
        plan = null;
        if (host is null || method is null || selectedResults is null || selectedResults.Count == 0)
        {
            return false;
        }

        Dictionary<int, RunResult> bindings = [];
        if (!TryAssignResults(method, selectedResults, bindings))
        {
            return false;
        }

        ParamSourceResolver sources = new(
            host,
            method,
            method.Params.Select(parameter => parameter.ParamName).ToArray(),
            new object[method.Params.Length]);
        for (int index = 0; index < method.Params.Length; index++)
        {
            if (bindings.ContainsKey(index)
                || HostMethodShortcutService.IsSupportedPromptParameter(method.Params[index].ParamType)
                || HasNonNullDefault(method, index)
                || HasUsableParameterSource(sources, method.Params[index].ParamName))
            {
                continue;
            }
            return false;
        }

        plan = new HostMethodResultBindingPlan(bindings);
        return true;
    }

    public static bool TryBuildArguments(
        HostMethodShortcut shortcut,
        HostMethodResultBindingPlan plan,
        IHostMethodShortcutArgumentPrompt argumentPrompt,
        out object[] arguments,
        out string errorMessage)
    {
        arguments = new object[shortcut.ParameterCount];
        errorMessage = null;
        string[] names = shortcut.Method.Params.Select(parameter => parameter.ParamName).ToArray();
        ParamSourceResolver sources = new(shortcut.Host, shortcut.Method, names, arguments);
        for (int index = 0; index < arguments.Length; index++)
        {
            string name = names[index];
            Type type = shortcut.Method.Params[index].ParamType;
            try
            {
                if (plan.ResultBindings.TryGetValue(index, out RunResult result))
                {
                    arguments[index] = ConvertValue(result.Result, type, name, "selected result");
                    continue;
                }

                ParamSourceCandidate autoSource = sources.GetAutoSetCandidate(name);
                if (autoSource is not null)
                {
                    if (!TryResolveSource(sources, autoSource, out object value))
                    {
                        errorMessage = "Could not resolve automatic parameter source '" + autoSource.SourcePath + "' for " + name + ".";
                        return false;
                    }
                    arguments[index] = ConvertValue(value, type, name, autoSource.SourcePath);
                    continue;
                }

                if (HasNonNullDefault(shortcut.Method, index))
                {
                    arguments[index] = ConvertValue(shortcut.Method.ArgDefaultValues[index], type, name, "default value");
                    continue;
                }

                if (HostMethodShortcutService.IsSupportedPromptParameter(type))
                {
                    if (!argumentPrompt.TryGetArgument(shortcut, index, out arguments[index]))
                    {
                        errorMessage = "Run canceled while collecting argument '" + name + "'.";
                        return false;
                    }
                    continue;
                }

                List<ParamSourceCandidate> candidates = sources.GetActionCandidates(name)
                    .Where(candidate => !candidate.HideAction && candidate.ActionName is not null)
                    .ToList();
                ParamSourceCandidate selected = SelectSource(shortcut, name, candidates);
                if (selected is null || !TryResolveSource(sources, selected, out object sourceValue))
                {
                    errorMessage = selected is null
                        ? "Run canceled while selecting a parameter source for '" + name + "'."
                        : "Could not resolve parameter source '" + selected.SourcePath + "' for " + name + ".";
                    return false;
                }
                arguments[index] = ConvertValue(sourceValue, type, name, selected.SourcePath);
            }
            catch (Exception ex)
            {
                errorMessage = ex.Message;
                return false;
            }
        }
        return true;
    }

    private static bool TryAssignResults(
        DynMethod method,
        IReadOnlyList<RunResult> results,
        Dictionary<int, RunResult> bindings)
    {
        Dictionary<int, RunResult> current = [];
        HashSet<int> used = [];
        Dictionary<int, RunResult> best = null;
        int bestScore = int.MinValue;

        void Search(int resultIndex, int score)
        {
            if (resultIndex >= results.Count)
            {
                if (score > bestScore)
                {
                    bestScore = score;
                    best = new Dictionary<int, RunResult>(current);
                }
                return;
            }

            RunResult result = results[resultIndex];
            for (int parameterIndex = 0; parameterIndex < method.Params.Length; parameterIndex++)
            {
                if (used.Contains(parameterIndex)
                    || !TryGetCompatibilityScore(result.Result, method.Params[parameterIndex].ParamType, out int compatibilityScore))
                {
                    continue;
                }
                used.Add(parameterIndex);
                current[parameterIndex] = result;
                Search(resultIndex + 1, score + compatibilityScore);
                current.Remove(parameterIndex);
                used.Remove(parameterIndex);
            }
        }

        Search(0, 0);
        if (best is null)
        {
            return false;
        }
        foreach (KeyValuePair<int, RunResult> binding in best)
        {
            bindings[binding.Key] = binding.Value;
        }
        return true;
    }

    private static bool TryGetCompatibilityScore(object value, Type targetType, out int score)
    {
        score = 0;
        Type nullable = Nullable.GetUnderlyingType(targetType);
        if (value is null)
        {
            if (!targetType.IsValueType || nullable is not null)
            {
                score = 100;
                return true;
            }
            return false;
        }

        Type valueType = value.GetType();
        Type effectiveTarget = nullable ?? targetType;
        if (effectiveTarget == valueType)
        {
            score = 1000;
            return true;
        }
        if (effectiveTarget.IsAssignableFrom(valueType))
        {
            score = effectiveTarget == typeof(object) ? 200 : 700;
            return true;
        }
        try
        {
            _ = Convert.ChangeType(value, effectiveTarget);
            score = 300;
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static object ConvertValue(object value, Type targetType, string name, string source)
    {
        Type nullable = Nullable.GetUnderlyingType(targetType);
        Type effectiveTarget = nullable ?? targetType;
        if (value is null)
        {
            if (targetType.IsValueType && nullable is null)
            {
                throw new InvalidOperationException("Cannot assign null from " + source + " to '" + name + "'.");
            }
            return null;
        }
        if (effectiveTarget.IsInstanceOfType(value))
        {
            return value;
        }
        return Convert.ChangeType(value, effectiveTarget);
    }

    private static bool HasNonNullDefault(DynMethod method, int index)
        => method.ArgDefaultValues is not null
            && index < method.ArgDefaultValues.Length
            && method.ArgDefaultValues[index] is not null;

    private static bool HasUsableParameterSource(ParamSourceResolver sources, string name)
        => IsUsableSource(sources, sources.GetAutoSetCandidate(name))
            || sources.GetActionCandidates(name).Any(candidate =>
                !candidate.HideAction
                && candidate.ActionName is not null
                && IsUsableSource(sources, candidate));

    private static bool IsUsableSource(ParamSourceResolver sources, ParamSourceCandidate candidate)
        => candidate is not null
            && (candidate.IsConstant || sources.HasSource(candidate.SourcePath));

    private static bool TryResolveSource(ParamSourceResolver resolver, ParamSourceCandidate candidate, out object value)
    {
        if (candidate.IsConstant)
        {
            value = candidate.Constant;
            return true;
        }
        return resolver.TryGetValue(candidate.SourcePath, out value);
    }

    private static ParamSourceCandidate SelectSource(
        HostMethodShortcut shortcut,
        string parameterName,
        List<ParamSourceCandidate> candidates)
    {
        if (candidates.Count == 0)
        {
            return null;
        }
        if (candidates.Count == 1)
        {
            return candidates[0];
        }
        List<ParameterSourceChoice> choices = candidates.Select(candidate => new ParameterSourceChoice(candidate)).ToList();
        return AutoWin.AW.SelectOne<ParameterSourceChoice>(
            "Select source for " + parameterName + " in " + shortcut.DisplayNameWithSource,
            choices)?.Candidate;
    }

    private sealed class ParameterSourceChoice
    {
        public ParameterSourceChoice(ParamSourceCandidate candidate) => this.Candidate = candidate;
        public ParamSourceCandidate Candidate { get; }
        public override string ToString() => this.Candidate.ActionName ?? this.Candidate.SourcePath;
    }
}

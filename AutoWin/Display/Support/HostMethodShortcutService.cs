using AutoWin.ReflectionScript;
using AutoWin.DynType;
using System;
using System.Collections.Generic;
using System.Collections;
using System.Linq;
using System.Reflection;

namespace AutoWin.Display;

public enum HostMethodShortcutSourceKind
{
    Data,
    ExtensionMember,
    Skin
}

public sealed class HostMethodShortcut
{
    public DynHost Host { get; init; }
    public DynMethod Method { get; init; }
    public int Number { get; init; }
    public string Shortcut { get; init; }
    public string DisplayName => HostMethodShortcutService.GetDisplayName(this.Method);
    public HostMethodShortcutSourceKind SourceKind => HostMethodShortcutService.GetSourceKind(this.Method);
    public string SourceLabel => this.SourceKind switch
    {
        HostMethodShortcutSourceKind.ExtensionMember => "EM",
        HostMethodShortcutSourceKind.Skin => "Skin",
        _ => "Data"
    };
    public string SourceSuffix => this.SourceKind == HostMethodShortcutSourceKind.Data ? "" : $" [{this.SourceLabel}]";
    public string DisplayNameWithSource => this.DisplayName + this.SourceSuffix;
    public string ButtonText => $"{this.Shortcut}  {this.DisplayName}{this.ParameterSuffix}{this.SourceSuffix}";
    public int ParameterCount => this.Method?.Params?.Length ?? 0;
    public string ParameterSuffix => this.ParameterCount == 0 ? "" : $" ${this.ParameterCount}";
    public string Signature => this.Method?.signature ?? "";
    public string ToolTip => this.SourceKind == HostMethodShortcutSourceKind.Data
        ? this.Signature
        : this.Signature + Environment.NewLine + "Source: " + GetSourceDescription();

    private string GetSourceDescription()
    {
        if (this.SourceKind == HostMethodShortcutSourceKind.Skin)
        {
            string skinTypeName = this.Method?.Attributes?
                .OfType<ProjectedSkinMemberDynAttribute>()
                .Select(attribute => attribute.SkinTypeName)
                .FirstOrDefault(name => !string.IsNullOrWhiteSpace(name));
            return string.IsNullOrWhiteSpace(skinTypeName) ? "Skin" : "Skin - " + skinTypeName;
        }

        return this.SourceKind == HostMethodShortcutSourceKind.ExtensionMember
            ? "Extension member"
            : "Data";
    }
}

public static class HostMethodShortcutService
{
    public static List<DynMethod> GetRunnableMethods(
        DynHost host,
        Type excludedBaseType = null,
        IEnumerable<string> excludedMethodNames = null)
    {
        if (host is null)
        {
            return [];
        }

        HashSet<string> excludedNames = GetExcludedMethodNames(
            excludedBaseType ?? typeof(object),
            excludedMethodNames);
        return host.GetDataMethods()
            .Where(method => method is not null)
            .Where(IsSupportedShortcutMethod)
            .Where(method => !method.IsNotDisplayed())
            .Where(method => !excludedNames.Contains(method.Name))
            .OrderBy(method => method.Params.Length)
            .ThenBy(GetDisplayOrder)
            .ThenBy(GetDisplayName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(method => method.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(method => method.signature, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public static List<HostMethodShortcut> BuildShortcuts(
        DynHost host,
        Type excludedBaseType = null,
        IEnumerable<string> excludedMethodNames = null)
    {
        List<DynMethod> methods = GetRunnableMethods(host, excludedBaseType, excludedMethodNames);
        int digitCount = GetShortcutDigitCount(methods.Count);
        List<HostMethodShortcut> shortcuts = new(methods.Count);
        for (int i = 0; i < methods.Count; i++)
        {
            int number = i + 1;
            shortcuts.Add(new HostMethodShortcut
            {
                Host = host,
                Method = methods[i],
                Number = number,
                Shortcut = number.ToString("D" + digitCount)
            });
        }

        return shortcuts;
    }

    public static int GetShortcutDigitCount(int methodCount)
    {
        return methodCount <= 9 ? 1 : methodCount.ToString().Length;
    }

    public static HostMethodShortcutSourceKind GetSourceKind(DynMethod method)
    {
        if (method?.Attributes?.Any(attribute => attribute is ProjectedSkinMemberDynAttribute) == true)
        {
            return HostMethodShortcutSourceKind.Skin;
        }

        if (method is ReflectionScriptDynMethod
            || method?.Attributes?.Any(attribute =>
                attribute is ReflectionScriptSourceDynAttribute
                || attribute is ProjectedExtensionMemberDynAttribute) == true)
        {
            return HostMethodShortcutSourceKind.ExtensionMember;
        }

        return HostMethodShortcutSourceKind.Data;
    }

    public static string GetDisplayName(DynMethod method)
    {
        DisplayMemberDynAttribute display = method?.Attributes?
            .OfType<DisplayMemberDynAttribute>()
            .FirstOrDefault();
        return string.IsNullOrWhiteSpace(display?.DisplayName)
            ? method?.Name ?? ""
            : display.DisplayName.Trim();
    }

    internal static double GetDisplayOrder(DynMethod method)
    {
        double order = method?.Attributes?
            .OfType<DisplayMemberDynAttribute>()
            .FirstOrDefault()?.DisplayOrder ?? double.NaN;
        return double.IsNaN(order) ? double.MaxValue : order;
    }

    internal static HashSet<string> GetExcludedMethodNames(
        Type excludedBaseType,
        IEnumerable<string> excludedMethodNames = null)
    {
        HashSet<string> names = excludedBaseType is null
            ? new HashSet<string>(StringComparer.Ordinal)
            : excludedBaseType
                .GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static)
                .Select(method => method.Name)
                .ToHashSet(StringComparer.Ordinal);
        if (excludedMethodNames is null)
        {
            return names;
        }

        names.UnionWith(excludedMethodNames.Where(name => !string.IsNullOrWhiteSpace(name)));
        return names;
    }

    private static bool IsSupportedShortcutMethod(DynMethod method)
    {
        return method.Params.All(parameter => IsSupportedPromptParameter(parameter.ParamType));
    }

    public static bool IsSupportedPromptParameter(Type type)
    {
        Type effectiveType = Nullable.GetUnderlyingType(type) ?? type;
        return effectiveType == typeof(string)
            || effectiveType.IsEnum
            || IsNumericType(effectiveType);
    }

    public static bool TryConvertPromptInput(string input, Type targetType, out object value, out string error)
    {
        value = null;
        error = null;

        Type nullableType = Nullable.GetUnderlyingType(targetType);
        Type effectiveType = nullableType ?? targetType;
        if (nullableType is not null && string.IsNullOrWhiteSpace(input))
        {
            return true;
        }

        if (effectiveType == typeof(string))
        {
            value = input;
            return true;
        }

        if (effectiveType.IsEnum)
        {
            try
            {
                value = Enum.Parse(effectiveType, input, ignoreCase: true);
                return true;
            }
            catch (Exception ex)
            {
                error = $"'{input}' is not a valid {effectiveType.Name}: {ex.Message}";
                return false;
            }
        }

        if (AW.TryParseAny(effectiveType, input, out value))
        {
            return true;
        }

        try
        {
            value = Convert.ChangeType(input, effectiveType);
            return true;
        }
        catch (Exception ex)
        {
            error = $"'{input}' is not a valid {effectiveType.Name}: {ex.Message}";
            return false;
        }
    }

    private static bool IsNumericType(Type type)
    {
        return type == typeof(byte)
            || type == typeof(sbyte)
            || type == typeof(short)
            || type == typeof(ushort)
            || type == typeof(int)
            || type == typeof(uint)
            || type == typeof(long)
            || type == typeof(ulong)
            || type == typeof(float)
            || type == typeof(double)
            || type == typeof(decimal);
    }
}

internal interface IHostMethodShortcutArgumentPrompt
{
    bool TryGetArgument(HostMethodShortcut shortcut, int parameterIndex, out object value);
}

internal sealed class DefaultHostMethodShortcutArgumentPrompt : IHostMethodShortcutArgumentPrompt
{
    public bool TryGetArgument(HostMethodShortcut shortcut, int parameterIndex, out object value)
    {
        value = null;
        (string ParamName, Type ParamType) parameter = shortcut.Method.Params[parameterIndex];
        Type effectiveType = Nullable.GetUnderlyingType(parameter.ParamType) ?? parameter.ParamType;
        if (effectiveType.IsEnum)
        {
            IList values = GetEnumValues(effectiveType, shortcut, parameterIndex);
            object selected = AW.SelectOne($"Select {parameter.ParamName} for {shortcut.DisplayNameWithSource}", values);
            if (selected is null)
            {
                return false;
            }

            value = selected;
            HostMethodShortcutParameterMemory.Remember(shortcut, parameterIndex, value);
            return true;
        }

        string defaultInput = GetDefaultInput(shortcut, parameterIndex);
        while (true)
        {
            string input = AW.PromptText(
                $"Enter {parameter.ParamName} ({effectiveType.Name}) for {shortcut.DisplayNameWithSource}",
                defaultInput,
                shortcut.Signature,
                multipleLine: false);
            if (input is null)
            {
                return false;
            }

            if (HostMethodShortcutService.TryConvertPromptInput(input, parameter.ParamType, out value, out string error))
            {
                HostMethodShortcutParameterMemory.Remember(shortcut, parameterIndex, value);
                return true;
            }

            AW.PromptChoice(error);
            defaultInput = input;
        }
    }

    private static string GetDefaultInput(HostMethodShortcut shortcut, int parameterIndex)
    {
        if (HostMethodShortcutParameterMemory.TryGet(shortcut, parameterIndex, out object remembered))
        {
            return Convert.ToString(remembered);
        }

        object[] defaults = shortcut.Method.ArgDefaultValues;
        if (defaults is null || parameterIndex >= defaults.Length || defaults[parameterIndex] is null)
        {
            return "";
        }

        return Convert.ToString(defaults[parameterIndex]);
    }

    private static IList GetEnumValues(Type enumType, HostMethodShortcut shortcut, int parameterIndex)
    {
        Array values = Enum.GetValues(enumType);
        if (!HostMethodShortcutParameterMemory.TryGet(shortcut, parameterIndex, out object remembered))
        {
            return values;
        }

        ArrayList ordered = new();
        foreach (object value in values)
        {
            if (Equals(value, remembered))
            {
                ordered.Add(value);
                break;
            }
        }

        foreach (object value in values)
        {
            if (!Equals(value, remembered))
            {
                ordered.Add(value);
            }
        }

        return ordered;
    }
}

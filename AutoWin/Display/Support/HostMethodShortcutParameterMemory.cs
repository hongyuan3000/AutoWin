using AutoWin.DynType;
using System;
using System.Collections.Generic;

namespace AutoWin.Display;

internal static class HostMethodShortcutParameterMemory
{
    private static readonly Dictionary<string, object> Values = new(StringComparer.Ordinal);

    public static int Count => Values.Count;

    public static void Clear()
    {
        Values.Clear();
    }

    public static void Remember(HostMethodShortcut shortcut, int parameterIndex, object value)
    {
        Values[CreateKey(shortcut, parameterIndex)] = value;
    }

    public static bool TryGet(HostMethodShortcut shortcut, int parameterIndex, out object value)
    {
        return Values.TryGetValue(CreateKey(shortcut, parameterIndex), out value);
    }

    private static string CreateKey(HostMethodShortcut shortcut, int parameterIndex)
    {
        DynHost host = shortcut.Host;
        Type hostType = host?.Data?.GetType()
            ?? host?.DataType
            ?? host?.DefType
            ?? shortcut.Method?.MyClass?.UnderlyingType
            ?? typeof(object);
        (string ParamName, Type ParamType) parameter = shortcut.Method.Params[parameterIndex];
        return string.Join(
            "|",
            hostType.FullName,
            shortcut.Method.SignatureKey(),
            parameter.ParamName,
            parameter.ParamType.FullName);
    }

    private static string SignatureKey(this DynMethod method)
    {
        return method?.signature ?? "";
    }
}

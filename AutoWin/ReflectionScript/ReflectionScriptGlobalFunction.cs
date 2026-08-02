using System;
using System.Collections.Generic;
using System.Linq;

namespace AutoWin.ReflectionScript;

public sealed class ReflectionScriptGlobalFunction
{
    private readonly Func<object[], object> handler;

    public ReflectionScriptGlobalFunction(
        string name,
        Type returnType,
        IEnumerable<(string Name, Type Type)> parameters,
        Func<object[], object> handler,
        string description = null)
    {
        if (!IsValidIdentifier(name))
        {
            throw new ArgumentException("Global function name must be a valid ReflectionScript identifier.", nameof(name));
        }

        this.Name = name;
        this.ReturnType = returnType ?? typeof(object);
        this.Parameters = (parameters ?? [])
            .Select(parameter => new ReflectionScriptGlobalFunctionParameter(parameter.Name, parameter.Type))
            .ToArray();
        this.handler = handler ?? throw new ArgumentNullException(nameof(handler));
        this.Description = description ?? "";
    }

    public string Name { get; }

    public Type ReturnType { get; }

    public IReadOnlyList<ReflectionScriptGlobalFunctionParameter> Parameters { get; }

    public string Description { get; }

    public object Invoke(params object[] args)
    {
        return this.handler(args ?? []);
    }

    private static bool IsValidIdentifier(string value)
    {
        if (string.IsNullOrWhiteSpace(value)
            || !(char.IsLetter(value[0]) || value[0] == '_'))
        {
            return false;
        }

        return value.Skip(1).All(character => char.IsLetterOrDigit(character) || character == '_');
    }
}

public sealed class ReflectionScriptGlobalFunctionParameter
{
    public ReflectionScriptGlobalFunctionParameter(string name, Type type)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("Global function parameter name is required.", nameof(name));
        }

        this.Name = name.Trim();
        this.Type = type ?? typeof(object);
    }

    public string Name { get; }

    public Type Type { get; }
}

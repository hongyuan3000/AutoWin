using AutoWin.DynType;
using AutoWin.ReflectionScript;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace AutoWin.Display;

[Serializable]
internal sealed class ParamSourceCandidate
{
    public string ActionName { get; init; }
    public string SourcePath { get; init; }
    public bool IsConstant { get; init; }
    public object Constant { get; init; }
    public bool IsStatic { get; init; }
    public bool HideAction { get; init; }
    public string Hint { get; init; }
}

[Serializable]
internal sealed class ParamSourceResolver
{
    private static readonly BindingFlags InstanceSourceFlags =
        BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static;

    private static readonly BindingFlags StaticSourceFlags =
        BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;

    private readonly DynHost host;
    private readonly DynMethod targetMethod;
    private readonly string[] argNames;
    private readonly object[] args;
    private readonly Type hostType;

    public ParamSourceResolver(DynHost host, DynMethod targetMethod, string[] argNames, object[] args)
    {
        this.host = host;
        this.targetMethod = targetMethod;
        this.argNames = argNames;
        this.args = args;
        this.hostType = host?.Data?.GetType() ?? targetMethod?.MyClass?.UnderlyingType ?? host?.DefType ?? typeof(object);
    }

    public string DefaultSourceName(string argName)
    {
        return "ParamSource_" + this.targetMethod.Name + "_" + argName;
    }

    public string SourceName(ParamSourceDynAttribute attr, string argName)
    {
        string template = attr?.SourcePath;
        return string.IsNullOrEmpty(template)
            ? this.DefaultSourceName(argName)
            : template.Replace("$MethodName", this.targetMethod.Name).Replace("$ParameterName", argName);
    }

    public ParamSourceCandidate GetAutoSetCandidate(string argName)
    {
        return this.GetParamSourceAttributes(argName)
            .Where(attr => attr.AutoSet)
            .Select(attr => this.CreateCandidate(attr, argName))
            .FirstOrDefault();
    }

    public List<ParamSourceCandidate> GetActionCandidates(string argName)
    {
        List<ParamSourceCandidate> candidates = this.GetParamSourceAttributes(argName)
            .Select(attr => this.CreateCandidate(attr, argName))
            .ToList();

        bool hasVisibleCandidate = candidates.Any(c => !c.HideAction && c.ActionName is not null);
        if (!hasVisibleCandidate)
        {
            string defaultSourceName = this.DefaultSourceName(argName);
            if (this.HasSource(defaultSourceName))
            {
                candidates.Add(new ParamSourceCandidate()
                {
                    ActionName = "Select",
                    SourcePath = defaultSourceName,
                    IsStatic = this.IsStaticSource(defaultSourceName)
                });
            }
        }

        return candidates;
    }

    public bool TryGetValue(string sourceName, out object value)
    {
        if (this.TryGetDynMemberValue(sourceName, out value))
        {
            return true;
        }

        return this.TryGetReflectionValue(sourceName, out value);
    }

    public bool HasSource(string sourceName)
    {
        if (string.IsNullOrEmpty(sourceName))
        {
            return false;
        }

        if (!sourceName.Contains("."))
        {
            if (this.host?.GetDataMethods().Any(m => m.Name == sourceName) == true)
            {
                return true;
            }

            if (this.host?.GetDataProperties().Any(p => p.Name == sourceName && p.canRead) == true)
            {
                return true;
            }
        }

        return this.TryFindReflectionSource(sourceName, out _, out _, out _, out _);
    }

    public bool IsStaticSource(string sourceName)
    {
        if (string.IsNullOrEmpty(sourceName))
        {
            return false;
        }

        if (sourceName.Contains("."))
        {
            return true;
        }

        if (this.host?.GetDataMethods().FirstOrDefault(m => m.Name == sourceName) is DynMethod dynMethod)
        {
            return dynMethod.IsStatic;
        }

        if (this.host?.GetDataProperties().FirstOrDefault(p => p.Name == sourceName && p.canRead) is DynProperty dynProperty)
        {
            return dynProperty.IsStatic;
        }

        return this.TryFindReflectionSource(sourceName, out MethodInfo method, out FieldInfo field, out PropertyInfo property, out _)
            && IsStatic(method, field, property);
    }

    private bool TryGetDynMemberValue(string sourceName, out object value)
    {
        value = null;
        if (this.host is null || string.IsNullOrEmpty(sourceName) || sourceName.Contains("."))
        {
            return false;
        }

        DynMethod sourceMethod = this.host.GetDataMethods().FirstOrDefault(m => m.Name == sourceName);
        if (sourceMethod is not null)
        {
            value = sourceMethod.invoke(this.host, this.GetSourceArgs(sourceMethod.Params));
            return true;
        }

        DynProperty sourceProperty = this.host.GetDataProperties().FirstOrDefault(p => p.Name == sourceName && p.canRead);
        if (sourceProperty is not null)
        {
            value = sourceProperty.GetValue(this.host, this.GetSourceArgs(sourceProperty.Params));
            return true;
        }

        return false;
    }

    private IEnumerable<ParamSourceDynAttribute> GetParamSourceAttributes(string argName)
    {
        if (this.targetMethod.ParamAttributes.TryGetValue(argName, out List<DynAttribute> attrs))
        {
            return attrs.OfType<ParamSourceDynAttribute>();
        }

        return Enumerable.Empty<ParamSourceDynAttribute>();
    }

    private ParamSourceCandidate CreateCandidate(ParamSourceDynAttribute attr, string argName)
    {
        string sourceName = this.SourceName(attr, argName);
        return new ParamSourceCandidate()
        {
            ActionName = attr.ActionName,
            SourcePath = sourceName,
            IsConstant = attr.HasConstant,
            Constant = attr.Constant,
            IsStatic = attr.HasConstant ? false : this.IsStaticSource(sourceName),
            HideAction = attr.HideAction,
            Hint = attr.Hint
        };
    }

    private bool TryGetReflectionValue(string sourceName, out object value)
    {
        value = null;
        if (!this.TryFindReflectionSource(sourceName, out MethodInfo method, out FieldInfo field, out PropertyInfo property, out bool isQualifiedStatic))
        {
            return false;
        }

        object target = isQualifiedStatic ? null : this.host?.Data;
        if (method is not null)
        {
            value = method.Invoke(target, this.GetSourceArgs(method.GetParameters()));
            return true;
        }

        if (property is not null)
        {
            value = property.GetValue(target, this.GetSourceArgs(property.GetIndexParameters()));
            return true;
        }

        value = field.GetValue(target);
        return true;
    }

    private bool TryFindReflectionSource(
        string sourceName,
        out MethodInfo method,
        out FieldInfo field,
        out PropertyInfo property,
        out bool isQualifiedStatic)
    {
        method = null;
        field = null;
        property = null;
        isQualifiedStatic = false;

        if (string.IsNullOrEmpty(sourceName))
        {
            return false;
        }

        Type sourceHostType = this.hostType;
        string memberName = sourceName;
        int dotIndex = sourceName.LastIndexOf(".");
        BindingFlags flags = InstanceSourceFlags;
        if (dotIndex >= 0)
        {
            string className = sourceName.Substring(0, dotIndex);
            if (!ReflectionScriptTypeCatalog.TryResolveTypeName(className, out sourceHostType))
            {
                return false;
            }

            memberName = sourceName.Substring(dotIndex + 1);
            flags = StaticSourceFlags;
            isQualifiedStatic = true;
        }

        method = sourceHostType.GetMethod(memberName, flags);
        if (method is not null)
        {
            return true;
        }

        property = sourceHostType.GetProperty(memberName, flags);
        if (property is not null)
        {
            return true;
        }

        field = sourceHostType.GetField(memberName, flags);
        return field is not null;
    }

    private object[] GetSourceArgs(ParameterInfo[] parameters)
    {
        if (parameters is null || parameters.Length == 0)
        {
            return Array.Empty<object>();
        }

        return this.GetSourceArgs(Array.ConvertAll(parameters, p => (p.Name, p.ParameterType)));
    }

    private object[] GetSourceArgs((string ParamName, Type ParamType)[] sourceParams)
    {
        if (sourceParams is null || sourceParams.Length == 0)
        {
            return Array.Empty<object>();
        }

        object[] sourceArgs = new object[sourceParams.Length];
        for (int i = 0; i < sourceParams.Length; i++)
        {
            int index = Array.IndexOf(this.argNames, sourceParams[i].ParamName);
            if (index < 0)
            {
                throw new InvalidOperationException($"ParamSource requires argument '{sourceParams[i].ParamName}', but the target method does not have that parameter.");
            }

            sourceArgs[i] = this.args[index];
        }

        return sourceArgs;
    }

    private static bool IsStatic(MethodInfo method, FieldInfo field, PropertyInfo property)
    {
        if (method is not null)
        {
            return method.IsStatic;
        }

        if (field is not null)
        {
            return field.IsStatic;
        }

        if (property is not null)
        {
            return (property.GetGetMethod(true) ?? property.GetSetMethod(true))?.IsStatic == true;
        }

        return false;
    }
}

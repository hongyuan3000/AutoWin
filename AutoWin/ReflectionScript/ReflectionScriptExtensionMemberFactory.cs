using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using AutoWin.DynType;

namespace AutoWin.ReflectionScript;

public sealed class ReflectionScriptExtensionMemberOptions
{
    public string Summary { get; init; }

    public string Usage { get; init; }

    public string Notes { get; init; }

    public string SourceVersion { get; init; }

    public IEnumerable<string> Dependencies { get; init; } = [];

    public IEnumerable<DynAttribute> AdditionalAttributes { get; init; } = [];

    public IEnumerable<object> ArgDefaultValues { get; init; } = [];
}

[Serializable]
[PeerAccessibleDyn]
public sealed class ReflectionScriptExtensionMemberDefinitionOptions
{
    public const int NoDisplayOrder = int.MinValue;

    [PeerAccessibleDyn]
    public string Summary { get; set; }

    [PeerAccessibleDyn]
    public string Usage { get; set; }

    [PeerAccessibleDyn]
    public string Notes { get; set; }

    [PeerAccessibleDyn]
    public string SourceVersion { get; set; }

    [PeerAccessibleDyn]
    public object Dependencies { get; set; }

    [PeerAccessibleDyn]
    public object ArgDefaultValues { get; set; }

    [PeerAccessibleDyn]
    public bool PeerShare { get; set; }

    [PeerAccessibleDyn]
    public string DisplayName { get; set; }

    [PeerAccessibleDyn]
    public string Tooltip { get; set; }

    [PeerAccessibleDyn]
    public int DisplayOrder { get; set; } = NoDisplayOrder;

    internal ReflectionScriptExtensionMemberOptions ToExtensionMemberOptions()
    {
        List<DynAttribute> additionalAttributes = new();
        if (this.PeerShare)
        {
            additionalAttributes.Add(new PeerAccessibleDynAttribute());
        }

        if (HasDisplayAttribute())
        {
            DisplayMemberDynAttribute displayAttribute = new()
            {
                DisplayName = this.DisplayName,
                Tooltip = this.Tooltip
            };
            if (this.DisplayOrder != NoDisplayOrder)
            {
                displayAttribute.DisplayOrder = this.DisplayOrder;
            }

            additionalAttributes.Add(displayAttribute);
        }

        return new ReflectionScriptExtensionMemberOptions
        {
            Summary = this.Summary,
            Usage = this.Usage,
            Notes = this.Notes,
            SourceVersion = this.SourceVersion,
            Dependencies = EnumerateDependencies().ToArray(),
            ArgDefaultValues = EnumerateArgDefaultValues().ToArray(),
            AdditionalAttributes = additionalAttributes
        };
    }

    private bool HasDisplayAttribute()
    {
        return !string.IsNullOrWhiteSpace(this.DisplayName)
            || !string.IsNullOrWhiteSpace(this.Tooltip)
            || this.DisplayOrder != NoDisplayOrder;
    }

    private IEnumerable<string> EnumerateDependencies()
    {
        if (this.Dependencies is null)
        {
            yield break;
        }

        if (this.Dependencies is string singleDependency)
        {
            if (!string.IsNullOrWhiteSpace(singleDependency))
            {
                yield return singleDependency.Trim();
            }

            yield break;
        }

        if (this.Dependencies is IEnumerable dependencies)
        {
            foreach (object dependency in dependencies)
            {
                string dependencyName = Convert.ToString(dependency, System.Globalization.CultureInfo.InvariantCulture);
                if (!string.IsNullOrWhiteSpace(dependencyName))
                {
                    yield return dependencyName.Trim();
                }
            }

            yield break;
        }

        string text = Convert.ToString(this.Dependencies, System.Globalization.CultureInfo.InvariantCulture);
        if (!string.IsNullOrWhiteSpace(text))
        {
            yield return text.Trim();
        }
    }

    private IEnumerable<object> EnumerateArgDefaultValues()
    {
        if (this.ArgDefaultValues is null)
        {
            yield break;
        }

        if (this.ArgDefaultValues is string text)
        {
            yield return text;
            yield break;
        }

        if (this.ArgDefaultValues is IEnumerable values)
        {
            foreach (object value in values)
            {
                yield return value;
            }

            yield break;
        }

        yield return this.ArgDefaultValues;
    }
}

public static class ReflectionScriptExtensionMemberFactory
{
    public static ReflectionScriptDynProperty CreateProperty(
        string name,
        Type objectType,
        Type returnType,
        string source,
        ReflectionScriptExtensionMemberOptions options = null)
    {
        return new ReflectionScriptDynProperty(
            name,
            objectType ?? typeof(object),
            returnType ?? typeof(object),
            source,
            BuildAttributes(source, options));
    }

    public static ReflectionScriptDynProperty CreateStoredProperty(
        string name,
        Type objectType,
        Type returnType,
        object value,
        ReflectionScriptExtensionMemberOptions options = null)
    {
        return ReflectionScriptDynProperty.CreateStored(
            name,
            objectType ?? typeof(object),
            returnType ?? typeof(object),
            value,
            BuildAttributes("", options));
    }

    public static ReflectionScriptDynMethod CreateMethod(
        string name,
        Type objectType,
        Type returnType,
        (string, Type)[] parameters,
        string source,
        ReflectionScriptExtensionMemberOptions options = null)
    {
        options ??= new ReflectionScriptExtensionMemberOptions();
        ReflectionScriptDynMethod method = new(
            name,
            objectType ?? typeof(object),
            returnType ?? typeof(object),
            parameters ?? [],
            source,
            BuildAttributes(source, options));
        object[] defaultValues = options.ArgDefaultValues?.ToArray();
        if (defaultValues?.Length > 0)
        {
            method.ArgDefaultValues = defaultValues;
        }

        return method;
    }

    public static ReflectionScriptDynProperty AddProperty(
        DynHost host,
        string hostPath,
        string name,
        Type returnType,
        string source,
        ReflectionScriptExtensionMemberOptions options = null)
    {
        ArgumentNullException.ThrowIfNull(host);
        ReflectionScriptDynProperty property = CreateProperty(
            name,
            host.DataType ?? typeof(object),
            returnType ?? typeof(object),
            source,
            options);
        host.AddExtensionMember(hostPath, property);
        return (ReflectionScriptDynProperty)host.ExtensionMembers[DynHost.BuildExtensionMemberKey(hostPath, name)];
    }

    public static ReflectionScriptDynProperty AddStoredProperty(
        DynHost host,
        string hostPath,
        string name,
        Type returnType,
        object value,
        ReflectionScriptExtensionMemberOptions options = null)
    {
        ArgumentNullException.ThrowIfNull(host);
        ReflectionScriptDynProperty property = CreateStoredProperty(
            name,
            host.DataType ?? typeof(object),
            returnType ?? typeof(object),
            value,
            options);
        host.AddExtensionMember(hostPath, property);
        return (ReflectionScriptDynProperty)host.ExtensionMembers[DynHost.BuildExtensionMemberKey(hostPath, name)];
    }

    public static ReflectionScriptDynMethod AddMethod(
        DynHost host,
        string hostPath,
        string name,
        Type returnType,
        (string, Type)[] parameters,
        string source,
        ReflectionScriptExtensionMemberOptions options = null)
    {
        ArgumentNullException.ThrowIfNull(host);
        ReflectionScriptDynMethod method = CreateMethod(
            name,
            host.DataType ?? typeof(object),
            returnType ?? typeof(object),
            parameters ?? [],
            source,
            options);
        host.AddExtensionMember(hostPath, method);
        return (ReflectionScriptDynMethod)host.ExtensionMembers[DynHost.BuildExtensionMemberKey(hostPath, name)];
    }

    private static DynAttribute[] BuildAttributes(string source, ReflectionScriptExtensionMemberOptions options)
    {
        options ??= new ReflectionScriptExtensionMemberOptions();
        RecSiteDynAttribute recSite = ReflectionScriptRecSite.CreateNewAttribute();
        List<DynAttribute> attributes = new()
        {
            new ReflectionScriptSourceDynAttribute(source ?? "", options.SourceVersion),
            ReflectionScriptFingerprint.Create(source),
            recSite,
            ReflectionScriptRecSite.AppendHistory([], recSite)
        };

        if (!string.IsNullOrWhiteSpace(options.Summary)
            || !string.IsNullOrWhiteSpace(options.Usage)
            || !string.IsNullOrWhiteSpace(options.Notes))
        {
            attributes.Add(new ReflectionScriptDocumentationDynAttribute(options.Summary, options.Usage)
            {
                Notes = options.Notes
            });
        }

        foreach (string dependency in options.Dependencies ?? [])
        {
            if (!string.IsNullOrWhiteSpace(dependency))
            {
                attributes.Add(new ReflectionScriptDependencyDynAttribute(dependency.Trim()));
            }
        }

        attributes.AddRange((options.AdditionalAttributes ?? []).Where(attribute => attribute is not null));
        return attributes.ToArray();
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using AutoWin.DynType;

namespace AutoWin.ReflectionScript;

public sealed class ReflectionScriptPrototypeStateCloneOptions
{
    public bool IncludeFields { get; set; } = true;

    public bool IncludeProperties { get; set; }

    public bool IncludeNonPublic { get; set; } = true;

    public bool IncludeReadonlyFields { get; set; } = true;

    public bool DryRun { get; set; }

    public bool ThrowOnError { get; set; }
}

public sealed class ReflectionScriptPrototypeStateCloneReport
{
    public string SourceTypeName { get; init; } = "";

    public string TargetTypeName { get; init; } = "";

    public bool HostDataReplaced { get; init; }

    public ReflectionScriptPrototypeStateCloneEntry[] Entries { get; init; } = [];

    public int CopiedCount => this.Entries.Count(entry => entry.Status == ReflectionScriptPrototypeStateCloneStatus.Copied);

    public int SkippedCount => this.Entries.Count(entry => entry.Status == ReflectionScriptPrototypeStateCloneStatus.Skipped);

    public int ErrorCount => this.Entries.Count(entry => entry.Status == ReflectionScriptPrototypeStateCloneStatus.Error);

    public bool Success => this.ErrorCount == 0;
}

public sealed class ReflectionScriptPrototypeStateCloneEntry
{
    public ReflectionScriptPrototypeStateCloneStatus Status { get; init; }

    public string MemberKind { get; init; } = "";

    public string MemberName { get; init; } = "";

    public string DeclaringTypeName { get; init; } = "";

    public string SourceMemberName { get; init; } = "";

    public string Message { get; init; } = "";
}

public enum ReflectionScriptPrototypeStateCloneStatus
{
    Copied,
    Skipped,
    Error
}

public static class ReflectionScriptPrototypeStateCloneUtility
{
    public static ReflectionScriptPrototypeStateCloneReport CopyInstanceState(
        object source,
        object target,
        ReflectionScriptPrototypeStateCloneOptions options = null)
    {
        if (source is null)
        {
            throw new ArgumentNullException(nameof(source));
        }

        if (target is null)
        {
            throw new ArgumentNullException(nameof(target));
        }

        options ??= new ReflectionScriptPrototypeStateCloneOptions();
        List<ReflectionScriptPrototypeStateCloneEntry> entries = [];
        if (options.IncludeFields)
        {
            CopyFields(source, target, options, entries);
        }

        if (options.IncludeProperties)
        {
            CopyProperties(source, target, options, entries);
        }

        return new ReflectionScriptPrototypeStateCloneReport
        {
            SourceTypeName = FormatTypeName(source.GetType()),
            TargetTypeName = FormatTypeName(target.GetType()),
            Entries = entries.ToArray()
        };
    }

    public static ReflectionScriptPrototypeStateCloneReport ReplaceHostData(
        DynHost host,
        object replacementData,
        ReflectionScriptPrototypeStateCloneOptions options = null)
    {
        if (host is null)
        {
            throw new ArgumentNullException(nameof(host));
        }

        if (host.Data is null)
        {
            throw new InvalidOperationException("The host has no current data instance to copy from.");
        }

        options ??= new ReflectionScriptPrototypeStateCloneOptions();
        ReflectionScriptPrototypeStateCloneOptions copyOptions = new()
        {
            IncludeFields = options.IncludeFields,
            IncludeProperties = options.IncludeProperties,
            IncludeNonPublic = options.IncludeNonPublic,
            IncludeReadonlyFields = options.IncludeReadonlyFields,
            ThrowOnError = options.ThrowOnError
        };
        ReflectionScriptPrototypeStateCloneReport copyReport = CopyInstanceState(host.Data, replacementData, copyOptions);
        host.Data = replacementData;
        if (host.ParentHost is null && replacementData is not null)
        {
            host.MyDefClass = DynClass.GetClass(replacementData.GetType());
        }

        return new ReflectionScriptPrototypeStateCloneReport
        {
            SourceTypeName = copyReport.SourceTypeName,
            TargetTypeName = copyReport.TargetTypeName,
            HostDataReplaced = true,
            Entries = copyReport.Entries
        };
    }

    private static void CopyFields(
        object source,
        object target,
        ReflectionScriptPrototypeStateCloneOptions options,
        List<ReflectionScriptPrototypeStateCloneEntry> entries)
    {
        FieldInfo[] sourceFields = GetInstanceFields(source.GetType(), options.IncludeNonPublic).ToArray();
        foreach (FieldInfo targetField in GetInstanceFields(target.GetType(), options.IncludeNonPublic))
        {
            if (targetField.IsInitOnly && !options.IncludeReadonlyFields)
            {
                AddSkipped(entries, "field", targetField, "", "Readonly field skipped by options.");
                continue;
            }

            if (!TryFindSourceField(sourceFields, targetField, out FieldInfo sourceField, out string message))
            {
                AddSkipped(entries, "field", targetField, "", message);
                continue;
            }

            TryCopyValue(
                source,
                target,
                sourceField,
                targetField,
                "field",
                sourceField.Name,
                entries,
                options);
        }
    }

    private static void CopyProperties(
        object source,
        object target,
        ReflectionScriptPrototypeStateCloneOptions options,
        List<ReflectionScriptPrototypeStateCloneEntry> entries)
    {
        PropertyInfo[] sourceProperties = GetInstanceProperties(source.GetType(), options.IncludeNonPublic).ToArray();
        foreach (PropertyInfo targetProperty in GetInstanceProperties(target.GetType(), options.IncludeNonPublic))
        {
            if (targetProperty.GetIndexParameters().Length > 0)
            {
                AddSkipped(entries, "property", targetProperty, "", "Indexer properties are not copied.");
                continue;
            }

            MethodInfo setter = targetProperty.SetMethod;
            if (setter is null || (!options.IncludeNonPublic && !setter.IsPublic))
            {
                AddSkipped(entries, "property", targetProperty, "", "Property has no writable setter under the current options.");
                continue;
            }

            PropertyInfo[] matches = sourceProperties
                .Where(property => property.Name == targetProperty.Name)
                .Where(property => property.GetIndexParameters().Length == 0)
                .Where(property => property.GetMethod is not null && (options.IncludeNonPublic || property.GetMethod.IsPublic))
                .ToArray();
            if (matches.Length == 0)
            {
                AddSkipped(entries, "property", targetProperty, "", "No matching source property was found.");
                continue;
            }

            if (matches.Length > 1)
            {
                AddSkipped(entries, "property", targetProperty, "", "More than one matching source property was found.");
                continue;
            }

            PropertyInfo sourceProperty = matches[0];
            TryCopyValue(
                source,
                target,
                sourceProperty,
                targetProperty,
                "property",
                sourceProperty.Name,
                entries,
                options);
        }
    }

    private static void TryCopyValue(
        object source,
        object target,
        MemberInfo sourceMember,
        MemberInfo targetMember,
        string memberKind,
        string sourceMemberName,
        List<ReflectionScriptPrototypeStateCloneEntry> entries,
        ReflectionScriptPrototypeStateCloneOptions options)
    {
        try
        {
            object value = GetValue(sourceMember, source);
            Type targetType = GetMemberValueType(targetMember);
            if (!CanAssignValue(targetType, value))
            {
                AddSkipped(entries, memberKind, targetMember, sourceMemberName, "Source value is not assignable to the target member type.");
                return;
            }

            if (!options.DryRun)
            {
                SetValue(targetMember, target, value);
            }

            entries.Add(new ReflectionScriptPrototypeStateCloneEntry
            {
                Status = ReflectionScriptPrototypeStateCloneStatus.Copied,
                MemberKind = memberKind,
                MemberName = targetMember.Name,
                DeclaringTypeName = FormatTypeName(targetMember.DeclaringType),
                SourceMemberName = sourceMemberName,
                Message = options.DryRun ? "Would copy shallow member value." : "Copied shallow member value."
            });
        }
        catch (Exception ex) when (ex is TargetInvocationException or ArgumentException or FieldAccessException or MethodAccessException or InvalidOperationException)
        {
            if (options.ThrowOnError)
            {
                throw;
            }

            entries.Add(new ReflectionScriptPrototypeStateCloneEntry
            {
                Status = ReflectionScriptPrototypeStateCloneStatus.Error,
                MemberKind = memberKind,
                MemberName = targetMember.Name,
                DeclaringTypeName = FormatTypeName(targetMember.DeclaringType),
                SourceMemberName = sourceMemberName,
                Message = ex.Message
            });
        }
    }

    private static bool TryFindSourceField(
        FieldInfo[] sourceFields,
        FieldInfo targetField,
        out FieldInfo sourceField,
        out string message)
    {
        sourceField = sourceFields
            .FirstOrDefault(field => field.DeclaringType == targetField.DeclaringType && field.Name == targetField.Name);
        if (sourceField is not null)
        {
            message = "";
            return true;
        }

        FieldInfo[] matches = sourceFields
            .Where(field => field.Name == targetField.Name)
            .ToArray();
        if (matches.Length == 0)
        {
            message = "No matching source field was found.";
            return false;
        }

        if (matches.Length > 1)
        {
            message = "More than one matching source field was found.";
            return false;
        }

        sourceField = matches[0];
        message = "";
        return true;
    }

    private static IEnumerable<FieldInfo> GetInstanceFields(Type type, bool includeNonPublic)
    {
        BindingFlags visibility = includeNonPublic
            ? BindingFlags.Public | BindingFlags.NonPublic
            : BindingFlags.Public;
        for (Type current = type; current is not null; current = current.BaseType)
        {
            foreach (FieldInfo field in current.GetFields(BindingFlags.Instance | BindingFlags.DeclaredOnly | visibility))
            {
                if (!field.IsStatic)
                {
                    yield return field;
                }
            }
        }
    }

    private static IEnumerable<PropertyInfo> GetInstanceProperties(Type type, bool includeNonPublic)
    {
        BindingFlags visibility = includeNonPublic
            ? BindingFlags.Public | BindingFlags.NonPublic
            : BindingFlags.Public;
        for (Type current = type; current is not null; current = current.BaseType)
        {
            foreach (PropertyInfo property in current.GetProperties(BindingFlags.Instance | BindingFlags.DeclaredOnly | visibility))
            {
                yield return property;
            }
        }
    }

    private static object GetValue(MemberInfo member, object instance)
    {
        return member switch
        {
            FieldInfo field => field.GetValue(instance),
            PropertyInfo property => property.GetValue(instance),
            _ => throw new InvalidOperationException("Unsupported source member kind: " + member.MemberType)
        };
    }

    private static void SetValue(MemberInfo member, object instance, object value)
    {
        switch (member)
        {
            case FieldInfo field:
                field.SetValue(instance, value);
                break;
            case PropertyInfo property:
                property.SetValue(instance, value);
                break;
            default:
                throw new InvalidOperationException("Unsupported target member kind: " + member.MemberType);
        }
    }

    private static Type GetMemberValueType(MemberInfo member)
    {
        return member switch
        {
            FieldInfo field => field.FieldType,
            PropertyInfo property => property.PropertyType,
            _ => typeof(object)
        };
    }

    private static bool CanAssignValue(Type targetType, object value)
    {
        if (value is null)
        {
            return !targetType.IsValueType || Nullable.GetUnderlyingType(targetType) is not null;
        }

        return targetType.IsAssignableFrom(value.GetType());
    }

    private static void AddSkipped(
        List<ReflectionScriptPrototypeStateCloneEntry> entries,
        string memberKind,
        MemberInfo targetMember,
        string sourceMemberName,
        string message)
    {
        entries.Add(new ReflectionScriptPrototypeStateCloneEntry
        {
            Status = ReflectionScriptPrototypeStateCloneStatus.Skipped,
            MemberKind = memberKind,
            MemberName = targetMember.Name,
            DeclaringTypeName = FormatTypeName(targetMember.DeclaringType),
            SourceMemberName = sourceMemberName,
            Message = message
        });
    }

    private static string FormatTypeName(Type type)
    {
        return type?.FullName ?? type?.Name ?? "";
    }
}

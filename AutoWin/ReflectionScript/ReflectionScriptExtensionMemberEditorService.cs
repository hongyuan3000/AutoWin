using System;
using System.Collections.ObjectModel;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Globalization;
using AutoWin.DynType;

namespace AutoWin.ReflectionScript;

public enum ReflectionScriptEditableMemberKind
{
    Property,
    Method
}

public sealed class ReflectionScriptEditableMember
{
    public string ExtensionMemberKey { get; init; }

    public ReflectionScriptEditableMemberKind Kind { get; init; }

    public string Name { get; init; }

    public Type ObjectType { get; init; } = typeof(object);

    public Type ReturnType { get; init; } = typeof(object);

    public (string, Type)[] Parameters { get; init; } = [];

    public string Source { get; init; } = "";

    public bool IsStoredProperty { get; init; }

    public object StoredValue { get; init; }

    public bool IsStatic { get; init; }

    public DynAttribute[] Attributes { get; init; } = [];

    public object[] ArgDefaultValues { get; init; }

    public SortedList<string, List<DynAttribute>> ParamAttributes { get; init; } = new();
}

public sealed class ReflectionScriptParameterEditModel
{
    public string Name { get; set; } = "";

    public string TypeName { get; set; } = "object";

    public bool HasDefaultValue { get; set; }

    public string DefaultValueText { get; set; } = "";
}

public sealed class ReflectionScriptDependencyEditModel
{
    public string Name { get; set; } = "";

    public string StoredName { get; set; } = "";

    public bool IsSelected { get; set; }

    public bool IsDetected { get; set; }

    public bool IsMissing { get; set; }

    public string DisplayName
    {
        get
        {
            List<string> markers = new();
            if (this.IsDetected)
            {
                markers.Add("detected");
            }

            if (this.IsMissing)
            {
                markers.Add("missing");
            }

            return markers.Count == 0
                ? FormatName()
                : FormatName() + " (" + string.Join(", ", markers) + ")";

            string FormatName()
            {
                return string.IsNullOrWhiteSpace(this.StoredName) || string.Equals(this.StoredName, this.Name, StringComparison.Ordinal)
                    ? this.Name
                    : this.Name + " [" + this.StoredName + "]";
            }
        }
    }
}

public sealed class ReflectionScriptMemberMetadataEditModel
{
    public string ExistingKey { get; set; }

    public string Name { get; set; } = "";

    public string IdentityRootName { get; set; } = "";

    public string IdentityForkName { get; set; } = "";

    public bool IdentityIsMainFork { get; set; } = true;

    public string IdentityDisplayText { get; set; } = "Root: (new) | Fork: main";

    public ReflectionScriptEditableMemberKind Kind { get; set; }

    public string ReturnTypeName { get; set; } = "object";

    public ObservableCollection<ReflectionScriptParameterEditModel> Parameters { get; } = new();

    public string Summary { get; set; } = "";

    public string Usage { get; set; } = "";

    public string Notes { get; set; } = "";

    public string SourceVersion { get; set; } = "";

    public string RecSite { get; set; } = "";

    public string RecSiteShort { get; set; } = "";

    public string ParentRecSite { get; set; } = "";

    public string ParentRecSiteShort { get; set; } = "";

    public double ChangeRatio { get; set; }

    public string ChangeRatioText { get; set; } = "0%";

    public string ChangeKind { get; set; } = "";

    public string RecSiteDisplayText { get; set; } = "RecSite: none";

    public string RecSiteHistoryDisplayText { get; set; } = "history: none";

    public string AdditionalAttributesText { get; set; } = "";

    public bool IsStoredProperty { get; set; }

    public string StoredValueText { get; set; } = "";

    public ObservableCollection<ReflectionScriptDependencyEditModel> Dependencies { get; } = new();

    public string DependencySuggestionMessage { get; set; } = "";
}

public sealed class ReflectionScriptExtensionMemberEditorService
{
    private static readonly JsonSerializerOptions AttributeJsonOptions = new()
    {
        AllowTrailingCommas = true,
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        WriteIndented = true
    };

    public IReadOnlyList<ReflectionScriptEditableMember> ListScriptMembers(DynHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        return host.ExtensionMembers
            .Where(item => item.Value is ReflectionScriptDynProperty or ReflectionScriptDynMethod)
            .OrderBy(item => CreateIdentitySortText(item.Key), StringComparer.OrdinalIgnoreCase)
            .ThenBy(item => item.Key, StringComparer.OrdinalIgnoreCase)
            .Select(item => CreateEditableMember(item.Key, item.Value))
            .ToList();
    }

    public string CreateIdentityReport(DynHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        KeyValuePair<string, DynMember>[] members = host.ExtensionMembers
            .Where(item => DynHost.IsCurrentHostExtensionKey(item.Key))
            .OrderBy(item => CreateIdentitySortText(item.Key), StringComparer.OrdinalIgnoreCase)
            .ThenBy(item => item.Key, StringComparer.OrdinalIgnoreCase)
            .ToArray();
        StringBuilder text = new();
        text.AppendLine("ReflectionScript EM Identity Report");
        text.AppendLine("Host: " + (host.DataType?.FullName ?? "object"));
        text.AppendLine("Current-host EMs: " + members.Length);

        KeyValuePair<string, string>[] malformed = members
            .Select(item => new KeyValuePair<string, string>(
                item.Key,
                ReflectionScriptExtensionMemberIdentity.TryValidateMemberName(item.Key, out string error) ? "" : error))
            .Where(item => !string.IsNullOrWhiteSpace(item.Value))
            .ToArray();
        KeyValuePair<string, DynMember>[] validMembers = members
            .Where(item => ReflectionScriptExtensionMemberIdentity.TryValidateMemberName(item.Key, out _))
            .ToArray();
        ReflectionScriptExtensionMemberMainForkAmbiguity[] ambiguities =
            ReflectionScriptExtensionMemberIdentity.FindAmbiguousMainForks(validMembers.Select(item => item.Key));

        text.AppendLine();
        text.AppendLine("Ambiguous main forks: " + ambiguities.Length);
        foreach (ReflectionScriptExtensionMemberMainForkAmbiguity ambiguity in ambiguities)
        {
            text.AppendLine("- " + ambiguity.RootName + ": " + string.Join(", ", ambiguity.Matches));
            HashSet<string> usedForks = new(validMembers
                .Select(item => ReflectionScriptExtensionMemberIdentity.Parse(item.Key))
                .Where(identity => string.Equals(identity.RootName, ambiguity.RootName, StringComparison.Ordinal) && identity.HasMinorPart)
                .Select(identity => identity.Minor),
                StringComparer.Ordinal);
            foreach (string match in ambiguity.Matches.Skip(1))
            {
                string forkName = CreateNextForkName(usedForks);
                usedForks.Add(forkName);
                if (ReflectionScriptExtensionMemberIdentity.TryCreateForkName(match, forkName, out string suggestedName, out _))
                {
                    text.AppendLine("  suggestion: " + match + " -> " + suggestedName);
                }
            }
        }

        text.AppendLine();
        text.AppendLine("Malformed names: " + malformed.Length);
        foreach (KeyValuePair<string, string> item in malformed)
        {
            text.AppendLine("- " + item.Key + ": " + item.Value);
        }

        text.AppendLine();
        text.AppendLine("Roots:");
        foreach (IGrouping<string, KeyValuePair<string, DynMember>> group in validMembers.GroupBy(
            item => ReflectionScriptExtensionMemberIdentity.Parse(item.Key).RootName,
            StringComparer.OrdinalIgnoreCase)
            .OrderBy(group => group.Key, StringComparer.OrdinalIgnoreCase))
        {
            text.AppendLine("- " + (string.IsNullOrWhiteSpace(group.Key) ? "(none)" : group.Key));
            foreach (KeyValuePair<string, DynMember> item in group)
            {
                ReflectionScriptExtensionMemberIdentity identity = ReflectionScriptExtensionMemberIdentity.Parse(item.Key);
                string fork = identity.IsMainFork ? "main" : identity.Minor;
                string kind = item.Value is DynMethod ? "method" : "property";
                text.AppendLine("  " + item.Key + " | " + kind + " | fork=" + fork);
            }
        }

        return text.ToString().TrimEnd();
    }

    private static string CreateNextForkName(HashSet<string> usedForks)
    {
        for (int i = 1; i < 1000; i++)
        {
            string candidate = "f" + i;
            if (usedForks?.Contains(candidate) != true)
            {
                return candidate;
            }
        }

        return "fork";
    }

    public bool TryLoad(DynHost host, string extensionMemberKey, out ReflectionScriptEditableMember member, out string errorMessage)
    {
        ArgumentNullException.ThrowIfNull(host);
        member = null;
        errorMessage = null;
        if (string.IsNullOrWhiteSpace(extensionMemberKey))
        {
            errorMessage = "Extension member key is required.";
            return false;
        }

        if (!host.ExtensionMembers.TryGetValue(extensionMemberKey, out DynMember dynMember))
        {
            errorMessage = "Extension member not found: " + extensionMemberKey;
            return false;
        }

        if (dynMember is not ReflectionScriptDynProperty and not ReflectionScriptDynMethod)
        {
            errorMessage = "Extension member is not a ReflectionScript member: " + extensionMemberKey;
            return false;
        }

        member = CreateEditableMember(extensionMemberKey, dynMember);
        return true;
    }

    public ReflectionScriptEditableMember SaveSource(DynHost host, string extensionMemberKey, string source)
    {
        if (!TryLoad(host, extensionMemberKey, out ReflectionScriptEditableMember member, out string errorMessage))
        {
            throw new InvalidOperationException(errorMessage);
        }

        ReflectionScriptEditableMember updated = CloneWithSource(member, source);
        return SaveAs(host, DynHost.GetExtensionMemberHostPath(extensionMemberKey), updated);
    }

    public ReflectionScriptEditableMember SaveAs(DynHost host, string hostPath, ReflectionScriptEditableMember member)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(member);
        DynMember dynMember = CreateDynMember(member);
        host.AddExtensionMember(hostPath, dynMember);
        string key = DynHost.BuildExtensionMemberKey(hostPath, dynMember.Name);
        return CreateEditableMember(key, host.ExtensionMembers[key]);
    }

    public ReflectionScriptEditableMember SaveAsDerivedFrom(
        DynHost host,
        string hostPath,
        ReflectionScriptEditableMember member,
        string sourceExtensionMemberKey,
        string changeKind = "ScriptDerivative")
    {
        ReflectionScriptEditableMember derivative = CreateDerivativeMember(
            host,
            member,
            sourceExtensionMemberKey,
            changeKind);
        return SaveAs(host, hostPath, derivative);
    }

    public ReflectionScriptEditableMember CreateDerivativeMember(
        DynHost host,
        ReflectionScriptEditableMember member,
        string sourceExtensionMemberKey,
        string changeKind = "ScriptDerivative")
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(member);
        if (string.IsNullOrWhiteSpace(sourceExtensionMemberKey)
            || !TryLoad(host, sourceExtensionMemberKey, out ReflectionScriptEditableMember sourceMember, out _))
        {
            return member;
        }

        return CloneWithAttributes(
            member,
            ReplaceSourceAttribute(
                member.Attributes ?? [],
                member.Source,
                sourceMember.Attributes ?? [],
                sourceMember.Source,
                string.IsNullOrWhiteSpace(changeKind) ? "ScriptDerivative" : changeKind));
    }

    public bool TryReclassifyMainFork(
        DynHost host,
        string extensionMemberKey,
        string forkName,
        out ReflectionScriptEditableMember saved,
        out string errorMessage)
    {
        ArgumentNullException.ThrowIfNull(host);
        saved = null;
        errorMessage = null;
        if (!TryLoad(host, extensionMemberKey, out ReflectionScriptEditableMember existing, out errorMessage))
        {
            return false;
        }

        string hostPath = DynHost.GetExtensionMemberHostPath(extensionMemberKey);
        string localName = DynHost.GetExtensionMemberLocalName(extensionMemberKey);
        if (!ReflectionScriptExtensionMemberIdentity.TryCreateForkName(localName, forkName, out string newLocalName, out errorMessage))
        {
            return false;
        }

        string newKey = DynHost.BuildExtensionMemberKey(hostPath, newLocalName);
        if (host.ExtensionMembers.ContainsKey(newKey))
        {
            errorMessage = "Extension member already exists: " + newKey;
            return false;
        }

        ReflectionScriptEditableMember renamed = CloneWithName(existing, newLocalName);
        DynMember dynMember = CreateDynMember(renamed);
        host.AddExtensionMember(hostPath, dynMember);
        host.RemoveExtensionMember(extensionMemberKey);
        saved = CreateEditableMember(newKey, host.ExtensionMembers[newKey]);
        return true;
    }

    public ReflectionScriptEditableMember CreateProperty(
        string name,
        Type objectType,
        Type returnType,
        string source,
        DynAttribute[] attributes = null)
    {
        return new ReflectionScriptEditableMember
        {
            Kind = ReflectionScriptEditableMemberKind.Property,
            Name = name,
            ObjectType = objectType ?? typeof(object),
            ReturnType = returnType ?? typeof(object),
            Source = source ?? "",
            Attributes = ReplaceSourceAttribute(attributes ?? [], source)
        };
    }

    public ReflectionScriptEditableMember CreateStoredProperty(
        string name,
        Type objectType,
        Type returnType,
        object value,
        DynAttribute[] attributes = null)
    {
        return new ReflectionScriptEditableMember
        {
            Kind = ReflectionScriptEditableMemberKind.Property,
            Name = name,
            ObjectType = objectType ?? typeof(object),
            ReturnType = returnType ?? typeof(object),
            Source = "",
            IsStoredProperty = true,
            StoredValue = value,
            Attributes = ReplaceSourceAttribute(attributes ?? [], "")
        };
    }

    public ReflectionScriptEditableMember CreateMethod(
        string name,
        Type objectType,
        Type returnType,
        (string, Type)[] parameters,
        string source,
        DynAttribute[] attributes = null,
        object[] argDefaultValues = null)
    {
        return new ReflectionScriptEditableMember
        {
            Kind = ReflectionScriptEditableMemberKind.Method,
            Name = name,
            ObjectType = objectType ?? typeof(object),
            ReturnType = returnType ?? typeof(object),
            Parameters = parameters ?? [],
            Source = source ?? "",
            Attributes = ReplaceSourceAttribute(attributes ?? [], source),
            ArgDefaultValues = argDefaultValues?.ToArray()
        };
    }

    public ReflectionScriptMemberMetadataEditModel CreateMetadataModel(
        DynHost host,
        ReflectionScriptEditableMember member = null)
    {
        ArgumentNullException.ThrowIfNull(host);
        ReflectionScriptMemberMetadataEditModel model = new();
        if (member is not null)
        {
            model.ExistingKey = member.ExtensionMemberKey;
            model.Name = member.Name ?? "";
            model.Kind = member.Kind;
            model.ReturnTypeName = FormatTypeName(member.ReturnType);
            (string ParamName, Type ParamType)[] parameters = member.Parameters ?? [];
            object[] defaultValues = member.ArgDefaultValues ?? [];
            int defaultStartIndex = Math.Max(0, parameters.Length - defaultValues.Length);
            for (int i = 0; i < parameters.Length; i++)
            {
                (string ParamName, Type ParamType) parameter = parameters[i];
                bool hasDefaultValue = i >= defaultStartIndex && i - defaultStartIndex < defaultValues.Length;
                model.Parameters.Add(new ReflectionScriptParameterEditModel
                {
                    Name = parameter.ParamName,
                    TypeName = FormatTypeName(parameter.ParamType),
                    HasDefaultValue = hasDefaultValue,
                    DefaultValueText = hasDefaultValue ? FormatStoredValueText(defaultValues[i - defaultStartIndex]) : ""
                });
            }

            ReflectionScriptDocumentationDynAttribute docs = member.Attributes?
                .OfType<ReflectionScriptDocumentationDynAttribute>()
                .FirstOrDefault();
            if (docs is not null)
            {
                model.Summary = docs.Summary ?? "";
                model.Usage = docs.Usage ?? "";
                model.Notes = docs.Notes ?? "";
            }

            ReflectionScriptSourceDynAttribute source = member.Attributes?
                .OfType<ReflectionScriptSourceDynAttribute>()
                .FirstOrDefault();
            model.SourceVersion = source?.SourceVersion ?? "";
            RecSiteDynAttribute recSite = member.Attributes?
                .OfType<RecSiteDynAttribute>()
                .FirstOrDefault();
            model.RecSite = recSite?.RecSite ?? "";
            model.RecSiteShort = ReflectionScriptRecSiteDisplay.ShortHex(model.RecSite);
            model.ParentRecSite = recSite?.ParentRecSite ?? "";
            model.ParentRecSiteShort = ReflectionScriptRecSiteDisplay.ShortHex(model.ParentRecSite);
            model.ChangeRatio = recSite?.ChangeRatio ?? 0;
            model.ChangeRatioText = ReflectionScriptRecSiteDisplay.FormatChangeRatio(model.ChangeRatio);
            model.ChangeKind = recSite?.ChangeKind ?? "";
            model.RecSiteDisplayText = ReflectionScriptRecSiteDisplay.FormatAttributeSummary(recSite);
            model.RecSiteHistoryDisplayText = ReflectionScriptRecSiteDisplay.FormatHistorySummary(
                member.Attributes?.OfType<RecSiteHistoryDynAttribute>().FirstOrDefault()?.Entries);
            if (member.IsStoredProperty)
            {
                model.IsStoredProperty = true;
                model.StoredValueText = FormatStoredValueText(member.StoredValue);
            }

            model.AdditionalAttributesText = SerializeAdditionalAttributes(member.Attributes ?? []);
        }

        UpdateIdentityMetadata(model);
        string[] availableDependencyKeys = host.ExtensionMembers.Keys
            .Where(name => !string.Equals(name, member?.ExtensionMemberKey, StringComparison.Ordinal))
            .Where(IsSameHostDependencyName)
            .OrderBy(name => name, StringComparer.OrdinalIgnoreCase)
            .ToArray();
        string[] selectedDependencies = (member?.Attributes?
            .OfType<ReflectionScriptDependencyDynAttribute>()
            .Select(attribute => attribute.MemberName)
            .Where(name => !string.IsNullOrWhiteSpace(name))
            ?? [])
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        HashSet<string> selectedSet = new(
            selectedDependencies.Select(dependency => NormalizeDependencyNameForModel(availableDependencyKeys, dependency)),
            StringComparer.Ordinal);
        Dictionary<string, ReflectionScriptDependencyEditModel> dependencyModels = new(StringComparer.Ordinal);
        foreach (string dependencyKey in availableDependencyKeys)
        {
            string dependencyName = NormalizeDependencyNameForModel(availableDependencyKeys, dependencyKey);
            if (dependencyModels.ContainsKey(dependencyName))
            {
                continue;
            }

            ReflectionScriptDependencyEditModel dependency = new()
            {
                Name = dependencyName,
                StoredName = dependencyKey,
                IsSelected = selectedSet.Contains(dependencyName)
            };
            dependencyModels.Add(dependencyName, dependency);
            model.Dependencies.Add(dependency);
        }

        HashSet<string> availableSet = new(dependencyModels.Keys, StringComparer.Ordinal);
        foreach (string missingDependencyName in selectedDependencies
            .Select(name => NormalizeDependencyNameForModel(availableDependencyKeys, name))
            .Where(name => !availableSet.Contains(name))
            .Distinct(StringComparer.Ordinal)
            .OrderBy(name => name, StringComparer.OrdinalIgnoreCase))
        {
            model.Dependencies.Add(new ReflectionScriptDependencyEditModel
            {
                Name = missingDependencyName,
                StoredName = missingDependencyName,
                IsSelected = true,
                IsMissing = true
            });
        }

        return model;
    }

    public ReflectionScriptMemberMetadataEditModel CreateMetadataCopyModel(
        DynHost host,
        ReflectionScriptEditableMember member)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(member);

        ReflectionScriptMemberMetadataEditModel model = CreateMetadataModel(host, member);
        model.ExistingKey = null;
        model.Name = CreateAvailableCopyName(
            host,
            DynHost.GetExtensionMemberHostPath(member.ExtensionMemberKey),
            member.Name);
        UpdateIdentityMetadata(model);
        return model;
    }

    public bool TryValidateAdditionalAttributes(
        ReflectionScriptMemberMetadataEditModel model,
        out string errorMessage)
    {
        errorMessage = null;
        if (model is null)
        {
            errorMessage = "Member metadata is required.";
            return false;
        }

        return TryParseAdditionalAttributes(model.AdditionalAttributesText, out _, out errorMessage);
    }

    public bool TryValidateMemberIdentity(
        ReflectionScriptMemberMetadataEditModel model,
        out string errorMessage)
    {
        errorMessage = null;
        if (model is null)
        {
            errorMessage = "Member metadata is required.";
            return false;
        }

        UpdateIdentityMetadata(model);
        return ReflectionScriptExtensionMemberIdentity.TryValidateMemberName(model.Name, out errorMessage);
    }

    public string CreateAdditionalAttributeCatalogText()
    {
        StringBuilder text = new();
        text.AppendLine("Additional DynAttribute JSON catalog");
        text.AppendLine();
        text.AppendLine("Use short type names in JSON, for example:");
        text.AppendLine("{");
        text.AppendLine("  \"type\": \"DisplayMemberDyn\",");
        text.AppendLine("  \"properties\": { \"DisplayName\": \"Greeting\" }");
        text.AppendLine("}");
        text.AppendLine();
        text.AppendLine("Available additional DynAttributes:");

        Type[] additionalTypes = GetDynAttributeTypes()
            .Where(type => !IsManagedMetadataAttribute(type))
            .ToArray();
        foreach (Type type in additionalTypes)
        {
            AppendAttributeCatalogEntry(text, type);
        }

        Type[] managedTypes = GetDynAttributeTypes()
            .Where(IsManagedMetadataAttribute)
            .ToArray();
        if (managedTypes.Length > 0)
        {
            text.AppendLine();
            text.AppendLine("Editor-managed DynAttributes, not entered in Additional DynAttributes JSON:");
            foreach (Type type in managedTypes)
            {
                text.AppendLine("- " + type.FullName);
            }
        }

        return text.ToString();
    }

    public ReflectionScriptResult ValidateEditableMemberDependencies(DynHost host, ReflectionScriptEditableMember member)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(member);
        return ReflectionScriptDependencyValidator.Default.ValidateMember(host, CreateDynMember(member));
    }

    public void ApplyDependencySuggestions(
        DynHost host,
        ReflectionScriptMemberMetadataEditModel model,
        string source)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(model);

        string[] knownNames = model.Dependencies
            .SelectMany(dependency => new[] { dependency.Name, dependency.StoredName })
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        ReflectionScriptAnalysisResult analysis = ReflectionScriptScriptAnalyzer.Default.Analyze(
            source ?? "",
            new ReflectionScriptAnalysisOptions
            {
                KnownSameHostExtensionMemberNames = knownNames
            });
        HashSet<string> detected = new(analysis.DependencyCandidates ?? [], StringComparer.Ordinal);
        Dictionary<string, ReflectionScriptDependencyEditModel> dependencyByName = model.Dependencies
            .GroupBy(dependency => dependency.Name, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.First(), StringComparer.Ordinal);

        foreach (ReflectionScriptDependencyEditModel dependency in model.Dependencies)
        {
            dependency.IsDetected = detected.Contains(dependency.Name);
            if (dependency.IsDetected)
            {
                dependency.IsSelected = true;
            }
        }

        foreach (string detectedName in detected)
        {
            if (dependencyByName.ContainsKey(detectedName))
            {
                continue;
            }

            ReflectionScriptDependencyEditModel explicitDependency = new()
            {
                Name = detectedName,
                StoredName = detectedName,
                IsDetected = true,
                IsSelected = true,
                IsMissing = !model.Dependencies.Any(dependency => string.Equals(dependency.StoredName, detectedName, StringComparison.Ordinal))
            };
            model.Dependencies.Add(explicitDependency);
        }

        model.DependencySuggestionMessage = detected.Count == 0
            ? "No same-host EM references detected in this script."
            : "Detected same-host EM references are preselected: "
                + string.Join(", ", detected.OrderBy(name => name, StringComparer.OrdinalIgnoreCase));
    }

    public bool TryCreateEditableMember(
        DynHost host,
        ReflectionScriptMemberMetadataEditModel model,
        string source,
        out ReflectionScriptEditableMember member,
        out string errorMessage)
    {
        ArgumentNullException.ThrowIfNull(host);
        member = null;
        errorMessage = null;
        if (model is null)
        {
            errorMessage = "Member metadata is required.";
            return false;
        }

        if (string.IsNullOrWhiteSpace(model.Name))
        {
            errorMessage = "Member name is required.";
            return false;
        }

        if (!TryValidateMemberIdentity(model, out errorMessage))
        {
            return false;
        }

        if (!ReflectionScriptTypeCatalog.TryResolveTypeName(model.ReturnTypeName, out Type returnType))
        {
            errorMessage = "Return type not found: " + model.ReturnTypeName;
            return false;
        }

        object[] argDefaultValues = null;
        (string, Type)[] parameters = [];
        if (model.Kind == ReflectionScriptEditableMemberKind.Method
            && !TryCreateMethodParameterMetadata(model, out parameters, out argDefaultValues, out errorMessage))
        {
            return false;
        }

        if (!TryParseAdditionalAttributes(model.AdditionalAttributesText, out DynAttribute[] additionalAttributes, out errorMessage))
        {
            return false;
        }

        DynAttribute[] attributes = BuildMetadataAttributes(model, source, additionalAttributes);
        if (model.Kind == ReflectionScriptEditableMemberKind.Method)
        {
            member = CreateMethod(model.Name.Trim(), host.DataType, returnType, parameters, source, attributes, argDefaultValues);
            return true;
        }

        if (model.IsStoredProperty)
        {
            if (!TryParseStoredValueText(model.StoredValueText, returnType, out object storedValue, out errorMessage))
            {
                return false;
            }

            if (!ReflectionScriptDynProperty.TryValidateStoredValueType(model.Name.Trim(), returnType, storedValue, out errorMessage))
            {
                return false;
            }

            member = CreateStoredProperty(model.Name.Trim(), host.DataType, returnType, storedValue, attributes);
            return true;
        }

        member = CreateProperty(model.Name.Trim(), host.DataType, returnType, source, attributes);
        return true;
    }

    private static ReflectionScriptEditableMember CreateEditableMember(string key, DynMember member)
    {
        return new ReflectionScriptEditableMember
        {
            ExtensionMemberKey = key,
            Kind = member is ReflectionScriptDynMethod ? ReflectionScriptEditableMemberKind.Method : ReflectionScriptEditableMemberKind.Property,
            Name = member.Name,
            ObjectType = member.MyClass?.UnderlyingType ?? typeof(object),
            ReturnType = member.ReturnType ?? typeof(object),
            Parameters = member.Params?.ToArray() ?? [],
            Source = GetSource(member),
            IsStoredProperty = member is ReflectionScriptDynProperty { IsStored: true },
            StoredValue = member is ReflectionScriptDynProperty { IsStored: true } storedProperty
                ? storedProperty.Value
                : null,
            IsStatic = member.IsStatic,
            Attributes = ReplaceSourceAttribute(member.Attributes ?? [], GetSource(member)),
            ArgDefaultValues = member.ArgDefaultValues?.ToArray(),
            ParamAttributes = CloneParamAttributes(member.ParamAttributes)
        };
    }

    public static void UpdateIdentityMetadata(ReflectionScriptMemberMetadataEditModel model)
    {
        if (model is null)
        {
            return;
        }

        ReflectionScriptExtensionMemberIdentity identity = ReflectionScriptExtensionMemberIdentity.Parse(model.Name ?? "");
        model.IdentityRootName = identity.RootName;
        model.IdentityForkName = identity.HasMinorPart ? identity.Minor : "";
        model.IdentityIsMainFork = identity.IsMainFork;
        model.IdentityDisplayText = "Root: " + EmptyAsNone(identity.RootName)
            + " | Fork: " + (identity.IsMainFork ? "main" : EmptyAsNone(identity.Minor));
    }

    private static string NormalizeDependencyNameForModel(string[] availableDependencyKeys, string dependencyName)
    {
        if (string.IsNullOrWhiteSpace(dependencyName))
        {
            return "";
        }

        string trimmed = dependencyName.Trim();
        if (availableDependencyKeys.Any(key => string.Equals(key, trimmed, StringComparison.Ordinal)))
        {
            ReflectionScriptExtensionMemberIdentity identity = ReflectionScriptExtensionMemberIdentity.Parse(trimmed);
            if (identity.IsRootOnly)
            {
                return trimmed;
            }

            string stableName = identity.IsMainFork ? identity.RootName : identity.MinorKey;
            if (ReflectionScriptExtensionMemberIdentity.TryResolveSingle(
                    availableDependencyKeys,
                    stableName,
                    out string resolvedKey,
                    out _)
                && string.Equals(resolvedKey, trimmed, StringComparison.Ordinal))
            {
                return stableName;
            }
        }

        return trimmed;
    }

    internal static string NormalizeDependencyName(string[] availableDependencyKeys, string dependencyName)
    {
        return NormalizeDependencyNameForModel(availableDependencyKeys ?? [], dependencyName);
    }

    private static string CreateIdentitySortText(string key)
    {
        ReflectionScriptExtensionMemberIdentity identity = ReflectionScriptExtensionMemberIdentity.Parse(DynHost.GetExtensionMemberLocalName(key));
        string forkRank = identity.IsMainFork ? "0" : "1";
        string fork = identity.IsMainFork ? "" : identity.Minor;
        return identity.RootName + "|" + forkRank + "|" + fork + "|" + key;
    }

    private static bool IsSameHostDependencyName(string name)
    {
        return !string.IsNullOrWhiteSpace(name)
            && !name.Contains('.')
            && !name.Contains('[')
            && !name.Contains(']');
    }

    private static string EmptyAsNone(string text)
    {
        return string.IsNullOrWhiteSpace(text) ? "none" : text.Trim();
    }

    public bool TryValidateMethodParameters(ReflectionScriptMemberMetadataEditModel model, out string errorMessage)
    {
        return TryCreateMethodParameterMetadata(model, out _, out _, out errorMessage);
    }

    private static bool TryCreateMethodParameterMetadata(
        ReflectionScriptMemberMetadataEditModel model,
        out (string, Type)[] parameters,
        out object[] argDefaultValues,
        out string errorMessage)
    {
        parameters = [];
        argDefaultValues = null;
        errorMessage = null;
        if (model is null)
        {
            errorMessage = "Member metadata is required.";
            return false;
        }

        List<(string, Type)> parameterList = new();
        List<object> defaultValues = new();
        bool hasSeenDefault = false;
        foreach (ReflectionScriptParameterEditModel parameter in model.Parameters)
        {
            if (string.IsNullOrWhiteSpace(parameter.Name))
            {
                errorMessage = "Parameter name is required.";
                return false;
            }

            if (!ReflectionScriptTypeCatalog.TryResolveTypeName(parameter.TypeName, out Type parameterType))
            {
                errorMessage = "Parameter type not found: " + parameter.TypeName;
                return false;
            }

            if (!parameter.HasDefaultValue && hasSeenDefault)
            {
                errorMessage = "Parameter default values must be trailing.";
                return false;
            }

            parameterList.Add((parameter.Name.Trim(), parameterType));
            if (!parameter.HasDefaultValue)
            {
                continue;
            }

            hasSeenDefault = true;
            if (!TryParseStoredValueText(parameter.DefaultValueText, parameterType, out object defaultValue, out errorMessage))
            {
                errorMessage = "Cannot parse default value for " + parameter.Name + ": " + errorMessage;
                return false;
            }

            defaultValues.Add(defaultValue);
        }

        parameters = parameterList.ToArray();
        argDefaultValues = defaultValues.Count == 0 ? null : defaultValues.ToArray();
        return true;
    }

    private static ReflectionScriptEditableMember CloneWithSource(ReflectionScriptEditableMember member, string source)
    {
        return new ReflectionScriptEditableMember
        {
            ExtensionMemberKey = member.ExtensionMemberKey,
            Kind = member.Kind,
            Name = member.Name,
            ObjectType = member.ObjectType,
            ReturnType = member.ReturnType,
            Parameters = member.Parameters?.ToArray() ?? [],
            Source = source ?? "",
            IsStoredProperty = member.IsStoredProperty,
            StoredValue = member.StoredValue,
            IsStatic = member.IsStatic,
            Attributes = ReplaceSourceAttribute(member.Attributes ?? [], source),
            ArgDefaultValues = member.ArgDefaultValues?.ToArray(),
            ParamAttributes = CloneParamAttributes(member.ParamAttributes)
        };
    }

    private static ReflectionScriptEditableMember CloneWithName(ReflectionScriptEditableMember member, string name)
    {
        return new ReflectionScriptEditableMember
        {
            ExtensionMemberKey = null,
            Kind = member.Kind,
            Name = name,
            ObjectType = member.ObjectType,
            ReturnType = member.ReturnType,
            Parameters = member.Parameters?.ToArray() ?? [],
            Source = member.Source ?? "",
            IsStoredProperty = member.IsStoredProperty,
            StoredValue = member.StoredValue,
            IsStatic = member.IsStatic,
            Attributes = ReplaceSourceAttribute(member.Attributes ?? [], member.Source),
            ArgDefaultValues = member.ArgDefaultValues?.ToArray(),
            ParamAttributes = CloneParamAttributes(member.ParamAttributes)
        };
    }

    private static ReflectionScriptEditableMember CloneWithAttributes(
        ReflectionScriptEditableMember member,
        DynAttribute[] attributes)
    {
        return new ReflectionScriptEditableMember
        {
            ExtensionMemberKey = member.ExtensionMemberKey,
            Kind = member.Kind,
            Name = member.Name,
            ObjectType = member.ObjectType,
            ReturnType = member.ReturnType,
            Parameters = member.Parameters?.ToArray() ?? [],
            Source = member.Source ?? "",
            IsStoredProperty = member.IsStoredProperty,
            StoredValue = member.StoredValue,
            IsStatic = member.IsStatic,
            Attributes = attributes ?? [],
            ArgDefaultValues = member.ArgDefaultValues?.ToArray(),
            ParamAttributes = CloneParamAttributes(member.ParamAttributes)
        };
    }

    private static DynMember CreateDynMember(ReflectionScriptEditableMember member)
    {
        DynMember dynMember = member.Kind == ReflectionScriptEditableMemberKind.Method
            ? new ReflectionScriptDynMethod(
                member.Name,
                member.ObjectType ?? typeof(object),
                member.ReturnType ?? typeof(object),
                member.Parameters ?? [],
                member.Source ?? "",
                ReplaceSourceAttribute(member.Attributes ?? [], member.Source))
            : member.IsStoredProperty
                ? ReflectionScriptDynProperty.CreateStored(
                    member.Name,
                    member.ObjectType ?? typeof(object),
                    member.ReturnType ?? typeof(object),
                    member.StoredValue,
                    ReplaceSourceAttribute(member.Attributes ?? [], ""))
            : new ReflectionScriptDynProperty(
                member.Name,
                member.ObjectType ?? typeof(object),
                member.ReturnType ?? typeof(object),
                member.Source ?? "",
                ReplaceSourceAttribute(member.Attributes ?? [], member.Source));

        dynMember.IsStatic = member.IsStatic;
        dynMember.ArgDefaultValues = member.ArgDefaultValues?.ToArray();
        dynMember.ParamAttributes = CloneParamAttributes(member.ParamAttributes);
        return dynMember;
    }

    private static string GetSource(DynMember member)
    {
        return member switch
        {
            ReflectionScriptDynProperty property => property.IsStored ? "" : property.Source,
            ReflectionScriptDynMethod method => method.Source,
            _ => member.Attributes?.OfType<ReflectionScriptSourceDynAttribute>().FirstOrDefault()?.Source ?? ""
        };
    }

    private static string FormatStoredValueText(object value)
    {
        return value switch
        {
            null => "null",
            string text => text,
            bool flag => flag ? "true" : "false",
            IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
            _ => Convert.ToString(value, CultureInfo.InvariantCulture) ?? ""
        };
    }

    private static bool TryParseStoredValueText(string text, Type returnType, out object value, out string errorMessage)
    {
        value = null;
        errorMessage = null;
        Type targetType = Nullable.GetUnderlyingType(returnType) ?? returnType ?? typeof(object);
        string trimmed = text?.Trim() ?? "";
        if (string.Equals(trimmed, "null", StringComparison.OrdinalIgnoreCase))
        {
            if (returnType?.IsValueType == true && Nullable.GetUnderlyingType(returnType) is null)
            {
                errorMessage = "Stored value null is not valid for return type: " + returnType.Name;
                return false;
            }

            return true;
        }

        try
        {
            if (targetType == typeof(object) || targetType == typeof(string))
            {
                value = text ?? "";
                return true;
            }

            if (targetType == typeof(char))
            {
                if ((text ?? "").Length != 1)
                {
                    errorMessage = "Stored char value must contain exactly one character.";
                    return false;
                }

                value = text[0];
                return true;
            }

            if (targetType == typeof(Type))
            {
                if (!ReflectionScriptTypeCatalog.TryResolveTypeName(trimmed, out Type resolvedType))
                {
                    errorMessage = "Stored value type name not found: " + trimmed;
                    return false;
                }

                value = resolvedType;
                return true;
            }

            if (targetType.IsEnum)
            {
                value = Enum.Parse(targetType, trimmed, ignoreCase: true);
                return true;
            }

            value = Convert.ChangeType(trimmed, targetType, CultureInfo.InvariantCulture);
            return true;
        }
        catch (Exception ex) when (ex is FormatException or InvalidCastException or ArgumentException)
        {
            errorMessage = "Cannot convert stored value to " + targetType.Name + ": " + ex.Message;
            return false;
        }
    }

    private static DynAttribute[] ReplaceSourceAttribute(DynAttribute[] attributes, string source)
    {
        ReflectionScriptSourceDynAttribute existing = attributes?
            .OfType<ReflectionScriptSourceDynAttribute>()
            .FirstOrDefault();
        ReflectionScriptFingerprintDynAttribute existingFingerprint = attributes?
            .OfType<ReflectionScriptFingerprintDynAttribute>()
            .FirstOrDefault();
        RecSiteDynAttribute recSite = CreateRecSiteAttribute(
            attributes,
            existing?.Source ?? "",
            source ?? "",
            existingFingerprint,
            "ScriptCodeEdit");
        RecSiteHistoryDynAttribute history = ReflectionScriptRecSite.AppendHistory(
            attributes?.OfType<RecSiteHistoryDynAttribute>().FirstOrDefault()?.Entries,
            recSite);
        return (attributes ?? [])
            .Where(attribute => attribute is not ReflectionScriptSourceDynAttribute
                && attribute is not ReflectionScriptFingerprintDynAttribute
                && attribute is not RecSiteDynAttribute
                && attribute is not RecSiteHistoryDynAttribute)
            .Append(new ReflectionScriptSourceDynAttribute(source ?? "", existing?.SourceVersion))
            .Append(ReflectionScriptFingerprint.Create(source))
            .Append(recSite)
            .Append(history)
            .ToArray();
    }

    private static DynAttribute[] ReplaceSourceAttribute(
        DynAttribute[] attributes,
        string source,
        DynAttribute[] lineageAttributes,
        string lineageSource,
        string changeKind)
    {
        ReflectionScriptSourceDynAttribute currentSource = attributes?
            .OfType<ReflectionScriptSourceDynAttribute>()
            .FirstOrDefault();
        ReflectionScriptFingerprintDynAttribute existingFingerprint = lineageAttributes?
            .OfType<ReflectionScriptFingerprintDynAttribute>()
            .FirstOrDefault();
        RecSiteDynAttribute recSite = CreateRecSiteAttribute(
            lineageAttributes,
            lineageSource ?? "",
            source ?? "",
            existingFingerprint,
            changeKind);
        RecSiteHistoryDynAttribute history = ReflectionScriptRecSite.AppendHistory(
            lineageAttributes?.OfType<RecSiteHistoryDynAttribute>().FirstOrDefault()?.Entries,
            recSite);
        return (attributes ?? [])
            .Where(attribute => attribute is not ReflectionScriptSourceDynAttribute
                && attribute is not ReflectionScriptFingerprintDynAttribute
                && attribute is not RecSiteDynAttribute
                && attribute is not RecSiteHistoryDynAttribute)
            .Append(new ReflectionScriptSourceDynAttribute(source ?? "", currentSource?.SourceVersion))
            .Append(ReflectionScriptFingerprint.Create(source))
            .Append(recSite)
            .Append(history)
            .ToArray();
    }

    private static RecSiteDynAttribute CreateRecSiteAttribute(
        DynAttribute[] attributes,
        string oldSource,
        string newSource,
        ReflectionScriptFingerprintDynAttribute existingFingerprint,
        string changeKind)
    {
        RecSiteDynAttribute existing = attributes?
            .OfType<RecSiteDynAttribute>()
            .FirstOrDefault();
        ReflectionScriptFingerprintDynAttribute newFingerprint = ReflectionScriptFingerprint.Create(newSource);
        if (existing is null)
        {
            return ReflectionScriptRecSite.CreateNewAttribute();
        }

        string oldHash = existingFingerprint?.CombinedFingerprintHex
            ?? ReflectionScriptFingerprint.Create(oldSource).CombinedFingerprintHex;
        string newHash = newFingerprint.CombinedFingerprintHex;
        if (string.Equals(oldHash, newHash, StringComparison.OrdinalIgnoreCase))
        {
            return existing;
        }

        return ReflectionScriptRecSite.DeriveAttribute(
            existing,
            oldSource,
            newSource,
            oldHash,
            newHash,
            changeKind);
    }

    private static DynAttribute[] BuildMetadataAttributes(
        ReflectionScriptMemberMetadataEditModel model,
        string source,
        DynAttribute[] additionalAttributes)
    {
        List<DynAttribute> attributes = new()
        {
            new ReflectionScriptSourceDynAttribute(source ?? "", string.IsNullOrWhiteSpace(model.SourceVersion) ? null : model.SourceVersion.Trim()),
            ReflectionScriptFingerprint.Create(source)
        };

        if (!string.IsNullOrWhiteSpace(model.Summary)
            || !string.IsNullOrWhiteSpace(model.Usage)
            || !string.IsNullOrWhiteSpace(model.Notes))
        {
            attributes.Add(new ReflectionScriptDocumentationDynAttribute(model.Summary, model.Usage)
            {
                Notes = model.Notes
            });
        }

        foreach (ReflectionScriptDependencyEditModel dependency in model.Dependencies.Where(dependency => dependency.IsSelected))
        {
            if (!string.IsNullOrWhiteSpace(dependency.Name))
            {
                attributes.Add(new ReflectionScriptDependencyDynAttribute(dependency.Name.Trim()));
            }
        }

        attributes.AddRange(additionalAttributes ?? []);
        return attributes.ToArray();
    }

    private static bool TryParseAdditionalAttributes(
        string text,
        out DynAttribute[] attributes,
        out string errorMessage)
    {
        attributes = [];
        errorMessage = null;
        if (string.IsNullOrWhiteSpace(text))
        {
            return true;
        }

        try
        {
            using JsonDocument document = JsonDocument.Parse(text, new JsonDocumentOptions
            {
                AllowTrailingCommas = true,
                CommentHandling = JsonCommentHandling.Skip
            });

            IEnumerable<JsonElement> items = document.RootElement.ValueKind switch
            {
                JsonValueKind.Array => document.RootElement.EnumerateArray(),
                JsonValueKind.Object => [document.RootElement],
                _ => throw new InvalidOperationException("DynAttributes JSON must be an object or an array of objects.")
            };

            List<DynAttribute> parsedAttributes = new();
            foreach (JsonElement item in items)
            {
                DynAttributeJsonSpec spec = JsonSerializer.Deserialize<DynAttributeJsonSpec>(
                    item.GetRawText(),
                    AttributeJsonOptions);
                if (spec is null || string.IsNullOrWhiteSpace(spec.Type))
                {
                    throw new InvalidOperationException("Each DynAttribute entry requires a type.");
                }

                Type attributeType = ResolveDynAttributeType(spec.Type);
                if (attributeType is null)
                {
                    throw new InvalidOperationException("DynAttribute type not found: " + spec.Type);
                }

                if (IsManagedMetadataAttribute(attributeType))
                {
                    throw new InvalidOperationException(
                        "DynAttribute type is managed by the ReflectionScript editor and should not be entered here: "
                        + attributeType.Name);
                }

                DynAttribute attribute = CreateDynAttribute(attributeType, spec.Args);
                ApplyDynAttributeMembers(attribute, spec.Properties);
                parsedAttributes.Add(attribute);
            }

            attributes = parsedAttributes.ToArray();
            return true;
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or ArgumentException or TargetInvocationException)
        {
            errorMessage = ex.InnerException?.Message ?? ex.Message;
            return false;
        }
    }

    private static string SerializeAdditionalAttributes(IEnumerable<DynAttribute> attributes)
    {
        List<DynAttributeJsonSpec> specs = (attributes ?? [])
            .Where(attribute => attribute is not null && !IsManagedMetadataAttribute(attribute.GetType()))
            .Select(CreateDynAttributeJsonSpec)
            .ToList();

        return specs.Count == 0
            ? ""
            : JsonSerializer.Serialize(specs, AttributeJsonOptions);
    }

    private static DynAttributeJsonSpec CreateDynAttributeJsonSpec(DynAttribute attribute)
    {
        Dictionary<string, object> properties = new(StringComparer.OrdinalIgnoreCase);
        Type attributeType = attribute.GetType();
        foreach (FieldInfo field in attributeType.GetFields(BindingFlags.Public | BindingFlags.Instance))
        {
            if (field.IsInitOnly || field.IsLiteral)
            {
                continue;
            }

            object value = field.GetValue(attribute);
            if (ShouldSerializeDynAttributeValue(value, field.FieldType))
            {
                properties[field.Name] = value;
            }
        }

        foreach (PropertyInfo property in attributeType.GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            if (!property.CanRead || !property.CanWrite || property.GetIndexParameters().Length > 0)
            {
                continue;
            }

            object value = property.GetValue(attribute);
            if (ShouldSerializeDynAttributeValue(value, property.PropertyType))
            {
                properties[property.Name] = value;
            }
        }

        return new DynAttributeJsonSpec
        {
            Type = attributeType.FullName ?? attributeType.Name,
            Properties = properties.Count == 0
                ? null
                : properties.ToDictionary(
                    item => item.Key,
                    item => JsonSerializer.SerializeToElement(item.Value, AttributeJsonOptions),
                    StringComparer.OrdinalIgnoreCase)
        };
    }

    private static bool ShouldSerializeDynAttributeValue(object value, Type valueType)
    {
        if (value is null)
        {
            return false;
        }

        if (value is string text)
        {
            return text.Length > 0;
        }

        if (value is double number && double.IsNaN(number))
        {
            return false;
        }

        if (valueType.IsValueType)
        {
            object defaultValue = Activator.CreateInstance(valueType);
            return !Equals(value, defaultValue);
        }

        return true;
    }

    private static DynAttribute CreateDynAttribute(Type attributeType, JsonElement argsElement)
    {
        if (argsElement.ValueKind is JsonValueKind.Undefined or JsonValueKind.Null)
        {
            return CreateDynAttribute(attributeType, []);
        }

        if (argsElement.ValueKind != JsonValueKind.Array)
        {
            throw new InvalidOperationException("DynAttribute args must be an array: " + attributeType.Name);
        }

        return CreateDynAttribute(attributeType, argsElement.EnumerateArray().ToArray());
    }

    private static DynAttribute CreateDynAttribute(Type attributeType, JsonElement[] args)
    {
        foreach (ConstructorInfo constructor in attributeType.GetConstructors()
            .Where(constructor => CanMatchConstructorArgumentCount(constructor, args.Length))
            .OrderBy(constructor => constructor.GetParameters().Count(parameter => parameter.HasDefaultValue)))
        {
            ParameterInfo[] parameters = constructor.GetParameters();
            object[] convertedArgs = new object[parameters.Length];
            bool canUseConstructor = true;
            for (int i = 0; i < parameters.Length; i++)
            {
                if (i >= args.Length)
                {
                    convertedArgs[i] = parameters[i].DefaultValue;
                    continue;
                }

                if (!TryConvertJsonValue(args[i], parameters[i].ParameterType, out convertedArgs[i], out _))
                {
                    canUseConstructor = false;
                    break;
                }
            }

            if (canUseConstructor)
            {
                return (DynAttribute)constructor.Invoke(convertedArgs);
            }
        }

        throw new InvalidOperationException(
            "No usable constructor found for DynAttribute type "
            + attributeType.Name
            + " with "
            + args.Length
            + " argument(s).");
    }

    private static bool CanMatchConstructorArgumentCount(ConstructorInfo constructor, int argumentCount)
    {
        ParameterInfo[] parameters = constructor.GetParameters();
        return argumentCount <= parameters.Length
            && parameters.Skip(argumentCount).All(parameter => parameter.HasDefaultValue);
    }

    private static void ApplyDynAttributeMembers(
        DynAttribute attribute,
        Dictionary<string, JsonElement> properties)
    {
        foreach (KeyValuePair<string, JsonElement> item in properties ?? new Dictionary<string, JsonElement>())
        {
            Type attributeType = attribute.GetType();
            FieldInfo field = attributeType.GetField(item.Key, BindingFlags.Public | BindingFlags.Instance | BindingFlags.IgnoreCase);
            if (field is not null && !field.IsInitOnly && !field.IsLiteral)
            {
                field.SetValue(attribute, ConvertJsonValue(item.Value, field.FieldType, item.Key));
                continue;
            }

            PropertyInfo property = attributeType.GetProperty(item.Key, BindingFlags.Public | BindingFlags.Instance | BindingFlags.IgnoreCase);
            if (property is not null && property.CanWrite && property.GetIndexParameters().Length == 0)
            {
                property.SetValue(attribute, ConvertJsonValue(item.Value, property.PropertyType, item.Key));
                continue;
            }

            throw new InvalidOperationException(
                "DynAttribute member not found or not writable: "
                + attributeType.Name
                + "."
                + item.Key);
        }
    }

    private static object ConvertJsonValue(JsonElement value, Type targetType, string memberName)
    {
        if (TryConvertJsonValue(value, targetType, out object converted, out string errorMessage))
        {
            return converted;
        }

        throw new InvalidOperationException("Cannot convert DynAttribute value for " + memberName + ": " + errorMessage);
    }

    private static bool TryConvertJsonValue(
        JsonElement value,
        Type targetType,
        out object converted,
        out string errorMessage)
    {
        converted = null;
        errorMessage = null;
        Type actualType = Nullable.GetUnderlyingType(targetType) ?? targetType;
        try
        {
            if (value.ValueKind == JsonValueKind.Null)
            {
                if (!targetType.IsValueType || Nullable.GetUnderlyingType(targetType) is not null)
                {
                    return true;
                }

                errorMessage = "null is not valid for " + targetType.Name;
                return false;
            }

            if (actualType == typeof(Type))
            {
                string typeName = value.GetString();
                if (!ReflectionScriptTypeCatalog.TryResolveTypeName(typeName, out Type resolvedType))
                {
                    errorMessage = "type not found: " + typeName;
                    return false;
                }

                converted = resolvedType;
                return true;
            }

            if (actualType.IsEnum)
            {
                converted = value.ValueKind == JsonValueKind.String
                    ? Enum.Parse(actualType, value.GetString(), ignoreCase: true)
                    : Enum.ToObject(actualType, value.GetInt32());
                return true;
            }

            converted = JsonSerializer.Deserialize(value.GetRawText(), actualType, AttributeJsonOptions);
            return true;
        }
        catch (Exception ex) when (ex is JsonException or ArgumentException or InvalidOperationException)
        {
            errorMessage = ex.Message;
            return false;
        }
    }

    private static Type ResolveDynAttributeType(string typeName)
    {
        string normalized = (typeName ?? "").Trim();
        if (normalized.StartsWith("{", StringComparison.Ordinal) && normalized.EndsWith("}", StringComparison.Ordinal))
        {
            normalized = normalized[1..^1].Trim();
        }

        string[] candidates = normalized.EndsWith("Attribute", StringComparison.OrdinalIgnoreCase)
            ? [normalized]
            : [normalized, normalized + "Attribute"];

        foreach (string candidate in candidates)
        {
            Type type = RuntimeAssemblyCatalog.FindType(candidate);
            if (typeof(DynAttribute).IsAssignableFrom(type) && !type.IsAbstract)
            {
                return type;
            }
        }

        return null;
    }

    private static Type[] GetDynAttributeTypes()
    {
        return RuntimeAssemblyCatalog.GetLoadableTypes()
            .Where(type => typeof(DynAttribute).IsAssignableFrom(type)
                && !type.IsAbstract
                && type.IsVisible)
            .OrderBy(type => type.FullName ?? type.Name, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    private static bool IsManagedMetadataAttribute(Type attributeType)
    {
        return attributeType == typeof(ReflectionScriptSourceDynAttribute)
            || attributeType == typeof(ReflectionScriptFingerprintDynAttribute)
            || attributeType == typeof(RecSiteDynAttribute)
            || attributeType == typeof(RecSiteHistoryDynAttribute)
            || attributeType == typeof(ReflectionScriptDocumentationDynAttribute)
            || attributeType == typeof(ReflectionScriptDependencyDynAttribute)
            || attributeType == typeof(ReflectionScriptSkinDependencyDynAttribute)
            || attributeType == typeof(ProjectedExtensionMemberDynAttribute);
    }

    private static string CreateAvailableCopyName(DynHost host, string hostPath, string memberName)
    {
        string baseName = string.IsNullOrWhiteSpace(memberName) ? "Script" : memberName.Trim();
        string candidate = baseName + "Copy";
        int suffix = 2;
        while (host.ExtensionMembers.ContainsKey(DynHost.BuildExtensionMemberKey(hostPath, candidate)))
        {
            candidate = baseName + "Copy" + suffix;
            suffix++;
        }

        return candidate;
    }

    private static void AppendAttributeCatalogEntry(StringBuilder text, Type type)
    {
        text.AppendLine();
        text.AppendLine("- " + GetDynAttributeShortName(type) + " (" + (type.FullName ?? type.Name) + ")");

        ConstructorInfo[] constructors = type.GetConstructors();
        if (constructors.Length == 0)
        {
            text.AppendLine("  args: []");
        }
        else
        {
            foreach (ConstructorInfo constructor in constructors.OrderBy(item => item.GetParameters().Length))
            {
                string args = string.Join(", ", constructor.GetParameters().Select(FormatCatalogParameter));
                text.AppendLine("  args: [" + args + "]");
            }
        }

        string[] writableMembers = GetWritableDynAttributeMembers(type).ToArray();
        text.AppendLine(writableMembers.Length == 0
            ? "  properties: (none)"
            : "  properties: " + string.Join(", ", writableMembers));
    }

    private static IEnumerable<string> GetWritableDynAttributeMembers(Type type)
    {
        foreach (FieldInfo field in type.GetFields(BindingFlags.Public | BindingFlags.Instance))
        {
            if (!field.IsInitOnly && !field.IsLiteral)
            {
                yield return field.Name + " : " + FormatCatalogTypeName(field.FieldType);
            }
        }

        foreach (PropertyInfo property in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            if (property.CanWrite && property.GetIndexParameters().Length == 0)
            {
                yield return property.Name + " : " + FormatCatalogTypeName(property.PropertyType);
            }
        }
    }

    private static string FormatCatalogParameter(ParameterInfo parameter)
    {
        string text = parameter.Name + " : " + FormatCatalogTypeName(parameter.ParameterType);
        if (parameter.HasDefaultValue)
        {
            text += " = " + FormatCatalogDefaultValue(parameter.DefaultValue);
        }

        return text;
    }

    private static string FormatCatalogDefaultValue(object value)
    {
        return value switch
        {
            null => "null",
            string text => "\"" + text + "\"",
            bool flag => flag ? "true" : "false",
            _ => Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture)
        };
    }

    private static string GetDynAttributeShortName(Type type)
    {
        string name = type.Name;
        return name.EndsWith("Attribute", StringComparison.Ordinal)
            ? name[..^"Attribute".Length]
            : name;
    }

    private static string FormatCatalogTypeName(Type type)
    {
        Type actualType = Nullable.GetUnderlyingType(type) ?? type;
        (string Alias, Type Type) alias = ReflectionScriptTypeCatalog.Aliases.FirstOrDefault(item => item.Type == actualType);
        if (alias.Type is not null)
        {
            return Nullable.GetUnderlyingType(type) is not null ? alias.Alias + "?" : alias.Alias;
        }

        if (actualType.IsArray)
        {
            return FormatCatalogTypeName(actualType.GetElementType()) + "[]";
        }

        return actualType.Name;
    }

    private sealed class DynAttributeJsonSpec
    {
        public string Type { get; set; } = "";

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public JsonElement Args { get; set; }

        public Dictionary<string, JsonElement> Properties { get; set; }
    }

    private static string FormatTypeName(Type type)
    {
        if (type is null)
        {
            return "object";
        }

        (string Alias, Type Type) alias = ReflectionScriptTypeCatalog.Aliases.FirstOrDefault(item => item.Type == type);
        return alias.Type is not null ? alias.Alias : type.FullName ?? type.Name;
    }

    private static SortedList<string, List<DynAttribute>> CloneParamAttributes(SortedList<string, List<DynAttribute>> attributes)
    {
        SortedList<string, List<DynAttribute>> clone = new();
        foreach (KeyValuePair<string, List<DynAttribute>> item in attributes ?? new SortedList<string, List<DynAttribute>>())
        {
            clone[item.Key] = item.Value?.ToList() ?? new List<DynAttribute>();
        }

        return clone;
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using AutoWin.DynType;

namespace AutoWin.ReflectionScript;

public sealed class ReflectionScriptExtensionMemberInspector
{
    private readonly DynHost host;
    private readonly ReflectionScriptAccessPolicy accessPolicy;

    public ReflectionScriptExtensionMemberInspector(DynHost host, ReflectionScriptAccessPolicy accessPolicy)
    {
        this.host = host ?? new DynHost(new object(), typeof(object));
        this.accessPolicy = accessPolicy ?? new ReflectionScriptAccessPolicy();
    }

    internal DynHost Host => this.host;

    internal ReflectionScriptAccessPolicy AccessPolicy => this.accessPolicy;

    public string[] Names => GetVisibleMembers()
        .Select(item => item.Key)
        .OrderBy(name => name, StringComparer.OrdinalIgnoreCase)
        .ToArray();

    public int Count => this.Names.Length;

    public ReflectionScriptExtensionMemberMeta[] All => ListMeta();

    public bool Has(string name)
    {
        return TryGetVisibleMember(name, out _, out _);
    }

    public bool IsReflectionScript(string name)
    {
        return GetMeta(name)?.IsReflectionScript == true;
    }

    public bool IsStoredProperty(string name)
    {
        return GetMeta(name)?.IsStoredProperty == true;
    }

    public bool IsStoredValueSerializable(string name)
    {
        return GetMeta(name)?.IsStoredValueSerializable == true;
    }

    public bool WasStoredValueSkippedOnSerialization(string name)
    {
        return GetMeta(name)?.WasStoredValueSkippedOnSerialization == true;
    }

    public ReflectionScriptExtensionMemberMeta GetMeta(string name)
    {
        return TryGetVisibleMember(name, out string key, out DynMember member)
            ? CreateMeta(key, member)
            : null;
    }

    public object GetValue(string name)
    {
        if (!TryGetVisibleMember(name, out _, out DynMember member))
        {
            throw new InvalidOperationException("Extension member not found or not visible: " + name);
        }

        if (member is not DynProperty property)
        {
            throw new InvalidOperationException("Extension member is not a property: " + name);
        }

        return property.GetValue(this.host);
    }

    public object SetValue(string name, object value)
    {
        if (!TryGetCurrentHostMember(name, out string key, out DynMember member))
        {
            throw new InvalidOperationException("Extension member not found: " + name);
        }

        if (!this.accessPolicy.CanAccess(this.host, member, ReflectionScriptAccessCapability.Write, isExtensionMember: true))
        {
            throw new InvalidOperationException("Access denied: " + key);
        }

        if (member is not DynProperty property)
        {
            throw new InvalidOperationException("Extension member is not settable: " + key);
        }

        if (!property.canWrite)
        {
            throw new InvalidOperationException("Extension member is read-only: " + key);
        }

        property.SetValue(this.host, value);
        this.host.RebuildAttachedExtensionMembers();
        return value;
    }

    public ReflectionScriptDynProperty AddProperty(string name, ReflectionScriptPropertyDefinition definition)
    {
        return AddProperty(name, definition, typeof(object), null);
    }

    public ReflectionScriptDynProperty AddProperty(
        string name,
        ReflectionScriptPropertyDefinition definition,
        ReflectionScriptExtensionMemberDefinitionOptions options)
    {
        return AddProperty(name, definition, typeof(object), options);
    }

    public ReflectionScriptDynProperty AddProperty(string name, ReflectionScriptPropertyDefinition definition, object returnType)
    {
        return AddProperty(name, definition, returnType, null);
    }

    public ReflectionScriptDynProperty AddProperty(
        string name,
        ReflectionScriptPropertyDefinition definition,
        object returnType,
        ReflectionScriptExtensionMemberDefinitionOptions options)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new InvalidOperationException("Extension member name is required.");
        }

        if (!ReflectionScriptExtensionMemberIdentity.TryValidateMemberName(name.Trim(), out string nameError))
        {
            throw new InvalidOperationException(nameError);
        }

        if (definition is null)
        {
            throw new InvalidOperationException("Property definition is required.");
        }

        Type propertyReturnType = ResolveReturnType(returnType);
        ReflectionScriptDynProperty property = ReflectionScriptExtensionMemberFactory.CreateProperty(
            name.Trim(),
            this.host.DataType ?? typeof(object),
            propertyReturnType,
            definition.Source,
            options?.ToExtensionMemberOptions());
        this.host.AddExtensionMember(DynHost.CurrentHostExtensionPath, property);
        return (ReflectionScriptDynProperty)this.host.ExtensionMembers[DynHost.BuildExtensionMemberKey(DynHost.CurrentHostExtensionPath, property.Name)];
    }

    public ReflectionScriptDynMethod AddMethod(string name, ReflectionScriptMethodDefinition definition)
    {
        return AddMethod(name, definition, typeof(object), null);
    }

    public ReflectionScriptDynMethod AddMethod(
        string name,
        ReflectionScriptMethodDefinition definition,
        ReflectionScriptExtensionMemberDefinitionOptions options)
    {
        return AddMethod(name, definition, typeof(object), options);
    }

    public ReflectionScriptDynMethod AddMethod(string name, ReflectionScriptMethodDefinition definition, object returnType)
    {
        return AddMethod(name, definition, returnType, null);
    }

    public ReflectionScriptDynMethod AddMethod(
        string name,
        ReflectionScriptMethodDefinition definition,
        object returnType,
        ReflectionScriptExtensionMemberDefinitionOptions options)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new InvalidOperationException("Extension member name is required.");
        }

        if (!ReflectionScriptExtensionMemberIdentity.TryValidateMemberName(name.Trim(), out string nameError))
        {
            throw new InvalidOperationException(nameError);
        }

        if (definition is null)
        {
            throw new InvalidOperationException("Method definition is required.");
        }

        Type methodReturnType = ResolveReturnType(returnType);
        ReflectionScriptDynMethod method = ReflectionScriptExtensionMemberFactory.CreateMethod(
            name.Trim(),
            this.host.DataType ?? typeof(object),
            methodReturnType,
            definition.Parameters,
            definition.Source,
            options?.ToExtensionMemberOptions());
        this.host.AddExtensionMember(DynHost.CurrentHostExtensionPath, method);
        return (ReflectionScriptDynMethod)this.host.ExtensionMembers[DynHost.BuildExtensionMemberKey(DynHost.CurrentHostExtensionPath, method.Name)];
    }

    public DynMember GetClone(string name)
    {
        if (!TryGetVisibleMember(name, out _, out DynMember member))
        {
            return null;
        }

        if (ReflectionScriptAccessPolicy.IsForeignHost(this.host) && !CanExposeSource(member))
        {
            return null;
        }

        return global::AutoWin.SerializeExt.DeepClone(member);
    }

    public ReflectionScriptExtensionMemberPeerShareResult ImportClone(DynMember member)
    {
        if (member is null)
        {
            return new ReflectionScriptExtensionMemberPeerShareResult
            {
                SkippedNullCount = 1,
                Items =
                [
                    new ReflectionScriptExtensionMemberPeerShareResultItem
                    {
                        ActionText = "invalid",
                        Skipped = true,
                        ErrorKind = ReflectionScriptResult.KindExtensionMember,
                        ErrorCode = ReflectionScriptResult.CodeExtensionMemberImportInvalid,
                        Message = "Extension member data is missing or unavailable."
                    }
                ]
            };
        }

        ReflectionScriptExtensionMemberPeerShareService service = new();
        return service.ImportPublicExtensionMembersDetailed(
            this.host,
            [new KeyValuePair<string, DynMember>(member.Name, member)],
            this.accessPolicy);
    }

    public ReflectionScriptExtensionMemberPeerShareResult ImportClones(object members)
    {
        ReflectionScriptExtensionMemberPeerShareService service = new();
        return service.ImportPublicExtensionMembersDetailed(
            this.host,
            CreateMemberPairs(members),
            this.accessPolicy);
    }

    public ReflectionScriptExtensionMemberPeerShareResult ImportWithDependencies(DynHost sourceHost, string name)
    {
        ReflectionScriptExtensionMemberPeerShareService service = new();
        return service.ImportSelectedPeerShareItems(
            this.host,
            PreviewWithDependencies(sourceHost, name),
            this.accessPolicy);
    }

    public ReflectionScriptExtensionMemberPeerSharePreviewItem PreviewClone(DynMember member)
    {
        ReflectionScriptExtensionMemberPeerShareService service = new();
        IReadOnlyList<ReflectionScriptExtensionMemberPeerSharePreviewItem> preview = service.PreviewImportExtensionMembers(
            this.host,
            member is null
                ? [new KeyValuePair<string, DynMember>("", null)]
                : [new KeyValuePair<string, DynMember>(member.Name, member)],
            this.accessPolicy);
        ReflectionScriptExtensionMemberPeerSharePreviewItem item = preview.FirstOrDefault()
            ?? new ReflectionScriptExtensionMemberPeerSharePreviewItem
            {
                Action = ReflectionScriptExtensionMemberPeerShareImportAction.Invalid,
                Message = "No preview item was created."
            };
        item.Report = service.CreateImportPreviewReport(preview);
        return item;
    }

    public ReflectionScriptExtensionMemberPeerSharePreviewItem[] PreviewClones(object members)
    {
        ReflectionScriptExtensionMemberPeerShareService service = new();
        IReadOnlyList<ReflectionScriptExtensionMemberPeerSharePreviewItem> preview = service.PreviewImportExtensionMembers(
            this.host,
            CreateMemberPairs(members),
            this.accessPolicy);
        string report = service.CreateImportPreviewReport(preview);
        foreach (ReflectionScriptExtensionMemberPeerSharePreviewItem item in preview)
        {
            item.Report = report;
        }

        return preview.ToArray();
    }

    public ReflectionScriptExtensionMemberPeerSharePreviewItem[] PreviewWithDependencies(DynHost sourceHost, string name)
    {
        ReflectionScriptExtensionMemberPeerShareService service = new();
        DependencyClosurePairs closure = CreateDependencyClosurePairs(sourceHost, name);
        IReadOnlyList<ReflectionScriptExtensionMemberPeerSharePreviewItem> preview = service.PreviewImportExtensionMembers(
            this.host,
            closure.Pairs,
            this.accessPolicy);
        foreach (ReflectionScriptExtensionMemberPeerSharePreviewItem item in preview)
        {
            if (closure.Issues.TryGetValue(item.Key ?? "", out string issue))
            {
                item.Message = issue;
            }
        }

        if (closure.Notes.Length > 0)
        {
            ReflectionScriptExtensionMemberPeerSharePreviewItem noteTarget = preview.FirstOrDefault(item => item.CanImport)
                ?? preview.FirstOrDefault();
            if (noteTarget is not null)
            {
                noteTarget.DependencyGraftingNotes = closure.Notes;
                noteTarget.DependencyGraftingText = string.Join(" | ", closure.Notes);
            }
        }

        ApplyFriendlyDependencyMessages(preview);
        string report = service.CreateImportPreviewReport(preview);
        foreach (ReflectionScriptExtensionMemberPeerSharePreviewItem item in preview)
        {
            item.Report = report;
        }

        return preview.ToArray();
    }

    public ReflectionScriptSafetyResult CheckSafety(string name)
    {
        if (!TryGetVisibleMember(name, out string key, out DynMember member))
        {
            return ReflectionScriptSafetyAnalyzer.Default.CheckMembers(
                this.host,
                [new KeyValuePair<string, DynMember>(name ?? "", null)],
                this.accessPolicy);
        }

        return ReflectionScriptSafetyAnalyzer.Default.CheckMembers(
            this.host,
            [new KeyValuePair<string, DynMember>(key, member)],
            this.accessPolicy);
    }

    public ReflectionScriptSafetyResult CheckCloneSafety(DynMember member)
    {
        return ReflectionScriptSafetyAnalyzer.Default.CheckMembers(
            this.host,
            member is null
                ? [new KeyValuePair<string, DynMember>("", null)]
                : [new KeyValuePair<string, DynMember>(member.Name, member)],
            this.accessPolicy);
    }

    public ReflectionScriptSafetyResult CheckClonesSafety(object members)
    {
        return ReflectionScriptSafetyAnalyzer.Default.CheckMembers(
            this.host,
            CreateMemberPairs(members),
            this.accessPolicy);
    }

    public ReflectionScriptSafetyResult CheckWithDependencies(DynHost sourceHost, string name)
    {
        ReflectionScriptExtensionMemberPeerSharePreviewItem[] preview = PreviewWithDependencies(sourceHost, name);
        return ReflectionScriptSafetyAnalyzer.Default.CheckMembers(
            this.host,
            preview.Select(item => new KeyValuePair<string, DynMember>(item.Key ?? "", item.Member)),
            this.accessPolicy);
    }

    public ReflectionScriptExtensionMemberMeta[] ListImportableFrom(DynHost sourceHost)
    {
        if (sourceHost is null)
        {
            return [];
        }

        ReflectionScriptExtensionMemberInspector sourceInspector = new(sourceHost, this.accessPolicy);
        return sourceInspector.ListMeta()
            .Where(meta => meta.IsReflectionScript)
            .Where(meta => sourceInspector.GetClone(meta.LocalName) is not null)
            .OrderBy(meta => meta.LocalName, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    public string GetPreviewReport(object previewItems)
    {
        ReflectionScriptExtensionMemberPeerShareService service = new();
        return service.CreateImportPreviewReport(CreatePreviewItems(previewItems));
    }

    public string GetSafetyReport(object previewItems)
    {
        ReflectionScriptExtensionMemberPeerShareService service = new();
        return service.CreateSafetyPreviewReport(CreatePreviewItems(previewItems));
    }

    public ReflectionScriptExtensionMemberMeta[] ListMeta()
    {
        return GetVisibleMembers()
            .OrderBy(item => item.Key, StringComparer.OrdinalIgnoreCase)
            .Select(item => CreateMeta(item.Key, item.Value))
            .ToArray();
    }

    public ReflectionScriptExtensionMemberMeta[] GetAllMeta()
    {
        return ListMeta();
    }

    private IEnumerable<KeyValuePair<string, DynMember>> GetVisibleMembers()
    {
        foreach (KeyValuePair<string, DynMember> item in this.host.ExtensionMembers)
        {
            if (!DynHost.IsCurrentHostExtensionKey(item.Key))
            {
                continue;
            }

            if (!CanInspect(item.Value))
            {
                continue;
            }

            yield return item;
        }
    }

    private bool TryGetVisibleMember(string name, out string key, out DynMember member)
    {
        key = null;
        member = null;
        if (string.IsNullOrWhiteSpace(name))
        {
            return false;
        }

        foreach (KeyValuePair<string, DynMember> item in GetVisibleMembers())
        {
            if (string.Equals(item.Key, name, StringComparison.Ordinal)
                || string.Equals(DynHost.GetExtensionMemberLocalName(item.Key), name, StringComparison.Ordinal))
            {
                key = item.Key;
                member = item.Value;
                return true;
            }
        }

        KeyValuePair<string, DynMember>[] visibleMembers = GetVisibleMembers().ToArray();
        if (!ReflectionScriptExtensionMemberIdentity.TryResolveSingle(
            visibleMembers.Select(item => item.Key),
            name,
            out string resolvedKey,
            out _))
        {
            return false;
        }

        KeyValuePair<string, DynMember> resolvedItem = visibleMembers.FirstOrDefault(item =>
            string.Equals(item.Key, resolvedKey, StringComparison.Ordinal));
        if (resolvedItem.Value is null)
        {
            return false;
        }

        key = resolvedItem.Key;
        member = resolvedItem.Value;
        return true;
    }

    private bool TryGetCurrentHostMember(string name, out string key, out DynMember member)
    {
        key = null;
        member = null;
        if (string.IsNullOrWhiteSpace(name))
        {
            return false;
        }

        foreach (KeyValuePair<string, DynMember> item in this.host.ExtensionMembers)
        {
            if (!DynHost.IsCurrentHostExtensionKey(item.Key))
            {
                continue;
            }

            if (string.Equals(item.Key, name, StringComparison.Ordinal)
                || string.Equals(DynHost.GetExtensionMemberLocalName(item.Key), name, StringComparison.Ordinal))
            {
                key = item.Key;
                member = item.Value;
                return true;
            }
        }

        KeyValuePair<string, DynMember>[] currentMembers = this.host.ExtensionMembers
            .Where(item => DynHost.IsCurrentHostExtensionKey(item.Key))
            .ToArray();
        if (!ReflectionScriptExtensionMemberIdentity.TryResolveSingle(
            currentMembers.Select(item => item.Key),
            name,
            out string resolvedKey,
            out _))
        {
            return false;
        }

        KeyValuePair<string, DynMember> resolvedItem = currentMembers.FirstOrDefault(item =>
            string.Equals(item.Key, resolvedKey, StringComparison.Ordinal));
        if (resolvedItem.Value is null)
        {
            return false;
        }

        key = resolvedItem.Key;
        member = resolvedItem.Value;
        return true;
    }

    private bool CanInspect(DynMember member)
    {
        ReflectionScriptAccessCapability capability = member is DynMethod
            ? ReflectionScriptAccessCapability.Execute
            : ReflectionScriptAccessCapability.Read;
        return this.accessPolicy.CanAccess(this.host, member, capability, isExtensionMember: true);
    }

    private ReflectionScriptExtensionMemberMeta CreateMeta(string key, DynMember member)
    {
        ReflectionScriptDocumentationDynAttribute docs = member.Attributes?
            .OfType<ReflectionScriptDocumentationDynAttribute>()
            .FirstOrDefault();
        ReflectionScriptSourceDynAttribute source = member.Attributes?
            .OfType<ReflectionScriptSourceDynAttribute>()
            .FirstOrDefault();
        ReflectionScriptFingerprintDynAttribute fingerprint = ReflectionScriptFingerprint.GetOrCreate(member);
        RecSiteDynAttribute recSite = ReflectionScriptRecSiteDisplay.GetMemberRecSite(member);
        RecSiteHistoryEntry[] recSiteHistory = ReflectionScriptRecSiteDisplay.GetMemberHistory(member);
        ReflectionScriptResult dependencyResult = ReflectionScriptDependencyValidator.Default.ValidateMember(this.host, member);
        bool canExposeSource = CanExposeSource(member);
        ReflectionScriptDynProperty storedProperty = member as ReflectionScriptDynProperty;
        ReflectionScriptExtensionMemberIdentity identity = ReflectionScriptExtensionMemberIdentity.Parse(
            DynHost.GetExtensionMemberLocalName(key));

        return new ReflectionScriptExtensionMemberMeta
        {
            Name = key,
            LocalName = DynHost.GetExtensionMemberLocalName(key),
            IdentityText = FormatIdentityText(identity),
            IdentityRootName = identity.RootName,
            IdentityForkName = identity.Minor,
            IdentityIsMainFork = identity.IsMainFork,
            Kind = member is DynMethod ? "Method" : "Property",
            ReturnTypeName = member.ReturnType?.FullName ?? "object",
            Signature = FormatMemberSignature(member),
            ParameterText = FormatParameterText(member),
            Parameters = (member.Params ?? [])
                .Select((parameter, index) => new ReflectionScriptExtensionMemberParameterMeta
                {
                    Name = parameter.ParamName,
                    TypeName = parameter.ParamType?.FullName ?? "object",
                    HasDefaultValue = ReflectionScriptDynMemberFormatter.TryGetDefaultValue(member, index, out object defaultValue),
                    DefaultValue = defaultValue,
                    DefaultValueText = ReflectionScriptDynMemberFormatter.TryGetDefaultValue(member, index, out defaultValue)
                        ? ReflectionScriptDynMemberFormatter.FormatDefaultValue(defaultValue)
                        : ""
                })
                .ToArray(),
            Summary = docs?.Summary ?? "",
            Usage = docs?.Usage ?? "",
            Notes = docs?.Notes ?? "",
            Dependencies = member.Attributes?
                .OfType<ReflectionScriptDependencyDynAttribute>()
                .Select(attribute => attribute.MemberName)
                .Where(dependency => !string.IsNullOrWhiteSpace(dependency))
                .Distinct(StringComparer.Ordinal)
                .OrderBy(dependency => dependency, StringComparer.OrdinalIgnoreCase)
                .ToArray()
                ?? [],
            SourceVersion = source?.SourceVersion ?? "",
            SourceFingerprintHex = fingerprint.SourceFingerprintHex,
            ScriptFingerprintHex = fingerprint.CombinedFingerprintHex,
            ScriptFingerprintShort = ReflectionScriptFingerprint.FormatShort(member),
            RecSite = recSite?.RecSite ?? "",
            RecSiteShort = ReflectionScriptRecSiteDisplay.ShortHex(recSite?.RecSite),
            ParentRecSite = recSite?.ParentRecSite ?? "",
            ParentRecSiteShort = ReflectionScriptRecSiteDisplay.ShortHex(recSite?.ParentRecSite),
            ChangeRatio = recSite?.ChangeRatio ?? 0,
            ChangeRatioText = ReflectionScriptRecSiteDisplay.FormatChangeRatio(recSite?.ChangeRatio ?? 0),
            ChangeKind = recSite?.ChangeKind ?? "",
            RecSiteText = ReflectionScriptRecSiteDisplay.FormatMemberSummary(member),
            RecSiteHistory = recSiteHistory,
            RecSiteHistoryCount = recSiteHistory.Length,
            RecSiteHistoryText = ReflectionScriptRecSiteDisplay.FormatHistorySummary(recSiteHistory),
            IsReflectionScript = member is ReflectionScriptDynProperty or ReflectionScriptDynMethod,
            IsStoredProperty = storedProperty?.IsStored == true,
            StoredValueTypeName = storedProperty?.IsStored == true
                ? storedProperty.Value?.GetType().FullName ?? ""
                : "",
            IsStoredValueSerializable = storedProperty?.IsStored != true || storedProperty.IsStoredValueSerializable,
            WasStoredValueSkippedOnSerialization = storedProperty?.IsStored == true && storedProperty.WasStoredValueSkippedOnSerialization,
            CanRead = this.accessPolicy.CanAccess(this.host, member, ReflectionScriptAccessCapability.Read, isExtensionMember: true),
            CanWrite = this.accessPolicy.CanAccess(this.host, member, ReflectionScriptAccessCapability.Write, isExtensionMember: true),
            CanExecute = this.accessPolicy.CanAccess(this.host, member, ReflectionScriptAccessCapability.Execute, isExtensionMember: true),
            CanPeerShare = this.accessPolicy.CanAccess(this.host, member, ReflectionScriptAccessCapability.PeerShare, isExtensionMember: true),
            AccessText = FormatAccessText(member),
            CanExposeSource = canExposeSource,
            Source = canExposeSource ? source?.Source ?? "" : "",
            HasSource = !string.IsNullOrWhiteSpace(source?.Source),
            SourceLength = source?.Source?.Length ?? 0,
            DependencyStatus = dependencyResult.Success ? "OK" : "Error",
            DependencyError = dependencyResult.Success ? "" : dependencyResult.ErrorMessage ?? "",
            Attributes = CreateAttributeMeta(member.Attributes)
        };
    }

    private bool CanExposeSource(DynMember member)
    {
        if (member is not ReflectionScriptDynProperty and not ReflectionScriptDynMethod)
        {
            return false;
        }

        if (!ReflectionScriptAccessPolicy.IsForeignHost(this.host))
        {
            return true;
        }

        return this.accessPolicy.CanAccess(this.host, member, ReflectionScriptAccessCapability.PeerShare, isExtensionMember: true);
    }

    private static ReflectionScriptDynAttributeMeta[] CreateAttributeMeta(IEnumerable<DynAttribute> attributes)
    {
        return (attributes ?? [])
            .Where(attribute => attribute is not null
                && attribute is not ReflectionScriptSourceDynAttribute
                && attribute is not RecSiteHistoryDynAttribute)
            .Select(attribute => new ReflectionScriptDynAttributeMeta
            {
                TypeName = attribute.GetType().FullName ?? attribute.GetType().Name,
                ShortTypeName = GetDynAttributeShortName(attribute.GetType()),
                Properties = CreateAttributePropertyMeta(attribute)
            })
            .OrderBy(attribute => attribute.ShortTypeName, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    private static string FormatIdentityText(ReflectionScriptExtensionMemberIdentity identity)
    {
        identity ??= ReflectionScriptExtensionMemberIdentity.Parse("");
        return "root=" + identity.RootName
            + ", fork=" + (identity.IsMainFork ? "(main)" : identity.Minor);
    }

    private string FormatAccessText(DynMember member)
    {
        return (this.accessPolicy.CanAccess(this.host, member, ReflectionScriptAccessCapability.Read, isExtensionMember: true) ? "R" : "-")
            + (this.accessPolicy.CanAccess(this.host, member, ReflectionScriptAccessCapability.Write, isExtensionMember: true) ? "W" : "-")
            + (this.accessPolicy.CanAccess(this.host, member, ReflectionScriptAccessCapability.Execute, isExtensionMember: true) ? "X" : "-")
            + (this.accessPolicy.CanAccess(this.host, member, ReflectionScriptAccessCapability.PeerShare, isExtensionMember: true) ? "S" : "-");
    }

    private static string FormatMemberSignature(DynMember member)
    {
        string returnType = member.ReturnType?.Name ?? "object";
        if (member is DynMethod)
        {
            return member.Name + "(" + FormatParameterText(member) + ") : " + returnType;
        }

        return member.Name + " : " + returnType;
    }

    private static string FormatParameterText(DynMember member)
    {
        return ReflectionScriptDynMemberFormatter.FormatParameterText(
            member,
            type => type?.Name ?? "object");
    }

    private static ReflectionScriptDynAttributePropertyMeta[] CreateAttributePropertyMeta(DynAttribute attribute)
    {
        Type type = attribute.GetType();
        List<ReflectionScriptDynAttributePropertyMeta> properties = new();
        foreach (System.Reflection.FieldInfo field in type.GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance))
        {
            if (field.IsInitOnly || field.IsLiteral)
            {
                continue;
            }

            AddProperty(field.Name, field.GetValue(attribute), field.FieldType);
        }

        foreach (System.Reflection.PropertyInfo property in type.GetProperties(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance))
        {
            if (!property.CanRead || property.GetIndexParameters().Length > 0)
            {
                continue;
            }

            AddProperty(property.Name, property.GetValue(attribute), property.PropertyType);
        }

        return properties
            .OrderBy(property => property.Name, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        void AddProperty(string name, object value, Type valueType)
        {
            if (!ShouldExposeAttributeValue(value, valueType))
            {
                return;
            }

            properties.Add(new ReflectionScriptDynAttributePropertyMeta
            {
                Name = name,
                TypeName = valueType?.FullName ?? "object",
                Value = value is null ? "" : Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture)
            });
        }
    }

    private static bool ShouldExposeAttributeValue(object value, Type valueType)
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

        if (valueType?.IsValueType == true)
        {
            object defaultValue = Activator.CreateInstance(valueType);
            return !Equals(value, defaultValue);
        }

        return true;
    }

    private static Type ResolveReturnType(object returnType)
    {
        if (returnType is null)
        {
            return typeof(object);
        }

        if (returnType is Type type)
        {
            return type;
        }

        string typeName = Convert.ToString(returnType, System.Globalization.CultureInfo.InvariantCulture);
        if (string.IsNullOrWhiteSpace(typeName))
        {
            return typeof(object);
        }

        if (ReflectionScriptTypeCatalog.TryResolveTypeName(typeName, out Type resolvedType))
        {
            return resolvedType ?? typeof(object);
        }

        throw new InvalidOperationException("Property return type not found: " + typeName);
    }

    private static string GetDynAttributeShortName(Type type)
    {
        string name = type.Name;
        return name.EndsWith("Attribute", StringComparison.Ordinal)
            ? name[..^"Attribute".Length]
            : name;
    }

    private static KeyValuePair<string, DynMember>[] CreateMemberPairs(object members)
    {
        if (members is null)
        {
            return [new KeyValuePair<string, DynMember>("", null)];
        }

        if (members is DynMember member)
        {
            return [new KeyValuePair<string, DynMember>(member.Name, member)];
        }

        if (members is System.Collections.IEnumerable enumerable && members is not string)
        {
            List<KeyValuePair<string, DynMember>> pairs = new();
            foreach (object item in enumerable)
            {
                if (item is DynMember itemMember)
                {
                    pairs.Add(new KeyValuePair<string, DynMember>(itemMember.Name, itemMember));
                    continue;
                }

                pairs.Add(new KeyValuePair<string, DynMember>("", null));
            }

            return pairs.ToArray();
        }

        return [new KeyValuePair<string, DynMember>("", null)];
    }

    private DependencyClosurePairs CreateDependencyClosurePairs(DynHost sourceHost, string name)
    {
        if (sourceHost is null || string.IsNullOrWhiteSpace(name))
        {
            string key = name ?? "";
            return new DependencyClosurePairs(
                [new KeyValuePair<string, DynMember>(key, null)],
                new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    [key] = "Source host or extension member name is missing."
                },
                []);
        }

        ReflectionScriptExtensionMemberInspector sourceInspector = new(sourceHost, this.accessPolicy);
        Dictionary<string, DynMember> members = new(StringComparer.Ordinal);
        Dictionary<string, string> issues = new(StringComparer.Ordinal);
        HashSet<string> visiting = new(StringComparer.Ordinal);
        HashSet<string> visited = new(StringComparer.Ordinal);
        List<string> notes = [];

        Collect(name.Trim(), isRoot: true);
        return new DependencyClosurePairs(
            members
                .Select(item => new KeyValuePair<string, DynMember>(item.Key, item.Value))
                .ToArray(),
            issues,
            notes.Distinct(StringComparer.Ordinal).ToArray());

        void Collect(string memberName, bool isRoot)
        {
            if (string.IsNullOrWhiteSpace(memberName))
            {
                return;
            }

            if (visited.Contains(memberName))
            {
                return;
            }

            string[] targetMatches = [];
            if (!isRoot)
            {
                if (TryResolveTargetDependency(memberName, out string targetResolvedName, out targetMatches))
                {
                    issues[memberName] = CreateTargetSatisfiedMessage(memberName, targetResolvedName);
                    notes.Add(issues[memberName]);
                    visited.Add(memberName);
                    return;
                }

                if (targetMatches.Length > 1)
                {
                    members.TryAdd(memberName, null);
                    issues[memberName] = "Target dependency '" + memberName + "' is ambiguous: " + string.Join(", ", targetMatches) + ".";
                    visited.Add(memberName);
                    return;
                }
            }

            if (!TryResolveSourceDependency(sourceInspector, memberName, out string sourceResolvedName, out string[] sourceMatches))
            {
                if (sourceMatches.Length > 1)
                {
                    members.TryAdd(memberName, null);
                    issues[memberName] = "Source dependency '" + memberName + "' is ambiguous: " + string.Join(", ", sourceMatches) + ".";
                }
                else
                {
                    members.TryAdd(memberName, null);
                    issues[memberName] = CreateSourceMemberUnavailableMessage(sourceInspector, memberName);
                }

                visited.Add(memberName);
                return;
            }

            if (!string.Equals(sourceResolvedName, memberName, StringComparison.Ordinal))
            {
                notes.Add(CreateSourceResolvedMessage(memberName, sourceResolvedName, isRoot));
            }

            if (visited.Contains(sourceResolvedName))
            {
                return;
            }

            if (!visiting.Add(sourceResolvedName))
            {
                members.TryAdd(sourceResolvedName, null);
                issues[sourceResolvedName] = "Source dependency cycle detected at '" + sourceResolvedName + "'.";
                return;
            }

            DynMember clone = sourceInspector.GetClone(sourceResolvedName);
            if (clone is null)
            {
                members.TryAdd(sourceResolvedName, null);
                issues[sourceResolvedName] = CreateSourceMemberUnavailableMessage(sourceInspector, sourceResolvedName);
                visiting.Remove(sourceResolvedName);
                visited.Add(sourceResolvedName);
                return;
            }

            foreach (string dependency in GetDependencies(clone))
            {
                Collect(dependency, isRoot: false);
            }

            members[clone.Name] = clone;
            issues.Remove(clone.Name);
            visiting.Remove(sourceResolvedName);
            visited.Add(sourceResolvedName);
        }
    }

    private bool TryResolveTargetDependency(string name, out string resolvedName, out string[] matches)
    {
        resolvedName = "";
        matches = [];
        if (string.IsNullOrWhiteSpace(name))
        {
            return false;
        }

        return ReflectionScriptExtensionMemberIdentity.TryResolveSingle(
            this.host.ExtensionMembers.Keys.Where(DynHost.IsCurrentHostExtensionKey),
            name,
            out resolvedName,
            out matches);
    }

    private static bool TryResolveSourceDependency(
        ReflectionScriptExtensionMemberInspector sourceInspector,
        string name,
        out string resolvedName,
        out string[] matches)
    {
        resolvedName = "";
        matches = [];
        if (sourceInspector is null || string.IsNullOrWhiteSpace(name))
        {
            return false;
        }

        return ReflectionScriptExtensionMemberIdentity.TryResolveSingle(
            sourceInspector.GetVisibleMembers().Select(item => item.Key),
            name,
            out resolvedName,
            out matches);
    }

    private static string CreateTargetSatisfiedMessage(string requestedName, string resolvedName)
    {
        string mode = DescribeDependencyResolution(requestedName, resolvedName);
        return "Dependency '" + requestedName + "' is already satisfied locally by " + mode + " '" + resolvedName + "'; source dependency was not imported.";
    }

    private static string CreateSourceResolvedMessage(string requestedName, string resolvedName, bool isRoot)
    {
        string mode = DescribeDependencyResolution(requestedName, resolvedName);
        string prefix = isRoot ? "Requested EM" : "Source dependency";
        return prefix + " '" + requestedName + "' resolved to source " + mode + " '" + resolvedName + "'.";
    }

    private static string DescribeDependencyResolution(string requestedName, string resolvedName)
    {
        if (string.Equals(requestedName, resolvedName, StringComparison.Ordinal))
        {
            return "exact match";
        }

        ReflectionScriptExtensionMemberIdentity requested = ReflectionScriptExtensionMemberIdentity.Parse(requestedName ?? "");
        ReflectionScriptExtensionMemberIdentity resolved = ReflectionScriptExtensionMemberIdentity.Parse(resolvedName ?? "");
        if (requested.HasMinorPart)
        {
            return "fork stem";
        }

        if (resolved.IsMainFork)
        {
            return "main fork";
        }

        return "identity match";
    }

    private static IEnumerable<string> GetDependencies(DynMember member)
    {
        return member?.Attributes?
            .OfType<ReflectionScriptDependencyDynAttribute>()
            .Select(attribute => attribute.MemberName)
            .Where(dependency => !string.IsNullOrWhiteSpace(dependency))
            .Select(dependency => dependency.Trim())
            .Distinct(StringComparer.Ordinal)
            ?? [];
    }

    private static string CreateSourceMemberUnavailableMessage(ReflectionScriptExtensionMemberInspector sourceInspector, string memberName)
    {
        ReflectionScriptExtensionMemberMeta meta = sourceInspector.GetMeta(memberName);
        if (meta is null)
        {
            return "Source host has no visible extension member named '" + memberName + "'. It may be missing or blocked by source access policy.";
        }

        if (!meta.IsReflectionScript)
        {
            return "Source extension member '" + memberName + "' is visible but is not ReflectionScript-backed, so its code cannot be imported.";
        }

        if (!meta.CanExposeSource)
        {
            return "Source extension member '" + memberName + "' is ReflectionScript-backed but its source is not exposed. Mark it peer-shareable or allow PeerShare by policy.";
        }

        return "Source extension member '" + memberName + "' cannot be cloned for import.";
    }

    private static void ApplyFriendlyDependencyMessages(IEnumerable<ReflectionScriptExtensionMemberPeerSharePreviewItem> previewItems)
    {
        ReflectionScriptExtensionMemberPeerSharePreviewItem[] items = previewItems?.ToArray() ?? [];
        HashSet<string> unavailableSourceMembers = items
            .Where(item => item.Action == ReflectionScriptExtensionMemberPeerShareImportAction.Invalid
                && !string.IsNullOrWhiteSpace(item.Key)
                && !string.IsNullOrWhiteSpace(item.Message)
                && item.Message.StartsWith("Source ", StringComparison.Ordinal))
            .Select(item => item.Key)
            .ToHashSet(StringComparer.Ordinal);

        if (unavailableSourceMembers.Count == 0)
        {
            return;
        }

        foreach (ReflectionScriptExtensionMemberPeerSharePreviewItem item in items)
        {
            if (item.Action != ReflectionScriptExtensionMemberPeerShareImportAction.BlockedDependency)
            {
                continue;
            }

            string[] blockedDependencies = GetDependencies(item.Member)
                .Where(unavailableSourceMembers.Contains)
                .ToArray();
            if (blockedDependencies.Length == 0)
            {
                continue;
            }

            item.Message = "Blocked because source dependency is unavailable: " + string.Join(", ", blockedDependencies) + ".";
            item.DependencyStatus = item.Message;
        }
    }

    private static ReflectionScriptExtensionMemberPeerSharePreviewItem[] CreatePreviewItems(object previewItems)
    {
        if (previewItems is null)
        {
            return [];
        }

        if (previewItems is ReflectionScriptExtensionMemberPeerSharePreviewItem item)
        {
            return [item];
        }

        if (previewItems is System.Collections.IEnumerable enumerable && previewItems is not string)
        {
            return enumerable
                .OfType<ReflectionScriptExtensionMemberPeerSharePreviewItem>()
                .ToArray();
        }

        return [];
    }

    private sealed record DependencyClosurePairs(
        KeyValuePair<string, DynMember>[] Pairs,
        Dictionary<string, string> Issues,
        string[] Notes);
}

[PeerAccessibleDyn]
public sealed class ReflectionScriptExtensionMemberMeta
{
    [PeerAccessibleDyn]
    public string Name { get; init; }

    [PeerAccessibleDyn]
    public string LocalName { get; init; }

    [PeerAccessibleDyn]
    public string IdentityText { get; init; } = "";

    [PeerAccessibleDyn]
    public string IdentityRootName { get; init; } = "";

    [PeerAccessibleDyn]
    public string IdentityForkName { get; init; } = "";

    [PeerAccessibleDyn]
    public bool IdentityIsMainFork { get; init; }

    [PeerAccessibleDyn]
    public string Kind { get; init; }

    [PeerAccessibleDyn]
    public string ReturnTypeName { get; init; }

    [PeerAccessibleDyn]
    public string Signature { get; init; } = "";

    [PeerAccessibleDyn]
    public string ParameterText { get; init; } = "";

    [PeerAccessibleDyn]
    public ReflectionScriptExtensionMemberParameterMeta[] Parameters { get; init; } = [];

    [PeerAccessibleDyn]
    public string Summary { get; init; }

    [PeerAccessibleDyn]
    public string Usage { get; init; }

    [PeerAccessibleDyn]
    public string Notes { get; init; }

    [PeerAccessibleDyn]
    public string[] Dependencies { get; init; } = [];

    [PeerAccessibleDyn]
    public string SourceVersion { get; init; }

    [PeerAccessibleDyn]
    public string SourceFingerprintHex { get; init; } = "";

    [PeerAccessibleDyn]
    public string ScriptFingerprintHex { get; init; } = "";

    [PeerAccessibleDyn]
    public string ScriptFingerprintShort { get; init; } = "";

    [PeerAccessibleDyn]
    public string RecSite { get; init; } = "";

    [PeerAccessibleDyn]
    public string RecSiteShort { get; init; } = "";

    [PeerAccessibleDyn]
    public string ParentRecSite { get; init; } = "";

    [PeerAccessibleDyn]
    public string ParentRecSiteShort { get; init; } = "";

    [PeerAccessibleDyn]
    public double ChangeRatio { get; init; }

    [PeerAccessibleDyn]
    public string ChangeRatioText { get; init; } = "0%";

    [PeerAccessibleDyn]
    public string ChangeKind { get; init; } = "";

    [PeerAccessibleDyn]
    public string RecSiteText { get; init; } = "";

    [PeerAccessibleDyn]
    public RecSiteHistoryEntry[] RecSiteHistory { get; init; } = [];

    [PeerAccessibleDyn]
    public int RecSiteHistoryCount { get; init; }

    [PeerAccessibleDyn]
    public string RecSiteHistoryText { get; init; } = "";

    [PeerAccessibleDyn]
    public bool IsReflectionScript { get; init; }

    [PeerAccessibleDyn]
    public bool IsStoredProperty { get; init; }

    [PeerAccessibleDyn]
    public string StoredValueTypeName { get; init; } = "";

    [PeerAccessibleDyn]
    public bool IsStoredValueSerializable { get; init; }

    [PeerAccessibleDyn]
    public bool WasStoredValueSkippedOnSerialization { get; init; }

    [PeerAccessibleDyn]
    public bool CanRead { get; init; }

    [PeerAccessibleDyn]
    public bool CanWrite { get; init; }

    [PeerAccessibleDyn]
    public bool CanExecute { get; init; }

    [PeerAccessibleDyn]
    public bool CanPeerShare { get; init; }

    [PeerAccessibleDyn]
    public string AccessText { get; init; } = "";

    [PeerAccessibleDyn]
    public bool CanExposeSource { get; init; }

    [PeerAccessibleDyn]
    public string Source { get; init; } = "";

    [PeerAccessibleDyn]
    public bool HasSource { get; init; }

    [PeerAccessibleDyn]
    public int SourceLength { get; init; }

    [PeerAccessibleDyn]
    public string DependencyStatus { get; init; } = "";

    [PeerAccessibleDyn]
    public string DependencyError { get; init; } = "";

    [PeerAccessibleDyn]
    public ReflectionScriptDynAttributeMeta[] Attributes { get; init; } = [];
}

[PeerAccessibleDyn]
public sealed class ReflectionScriptExtensionMemberParameterMeta
{
    [PeerAccessibleDyn]
    public string Name { get; init; }

    [PeerAccessibleDyn]
    public string TypeName { get; init; }

    [PeerAccessibleDyn]
    public bool HasDefaultValue { get; init; }

    [PeerAccessibleDyn]
    public object DefaultValue { get; init; }

    [PeerAccessibleDyn]
    public string DefaultValueText { get; init; } = "";
}

[PeerAccessibleDyn]
public sealed class ReflectionScriptDynAttributeMeta
{
    [PeerAccessibleDyn]
    public string TypeName { get; init; }

    [PeerAccessibleDyn]
    public string ShortTypeName { get; init; }

    [PeerAccessibleDyn]
    public ReflectionScriptDynAttributePropertyMeta[] Properties { get; init; } = [];
}

[PeerAccessibleDyn]
public sealed class ReflectionScriptDynAttributePropertyMeta
{
    [PeerAccessibleDyn]
    public string Name { get; init; }

    [PeerAccessibleDyn]
    public string TypeName { get; init; }

    [PeerAccessibleDyn]
    public string Value { get; init; }
}

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Serialization;
using System.Security;
using System.Text;
using System.Threading.Tasks;
using AutoWin.ExtensionMethods;
using AutoWin.ExtensionMethods.Skins;
using Microsoft.VisualBasic;

namespace AutoWin.DynType;

[Serializable()]
public class HostDataUpdatedEventArgs : EventArgs
{
    public bool IsCascadeUpdate { get; set; }
    public Type OriginContainerType { get; set; }
}

[Serializable()]
public class DynHost : IDeserializationCallback
{
    public const string CurrentHostExtensionPath = "";

    public Guid HostId { get; private set; } = Guid.NewGuid();

    public byte[] RecSite { get; private set; } = AutoWin.ReflectionScript.ReflectionScriptRecSite.CreateNew();

    public List<AutoWin.ReflectionScript.RecSiteHistoryEntry> RecSiteHistory { get; private set; } = new();

    public string RecSiteHex => AutoWin.ReflectionScript.ReflectionScriptRecSite.FormatHex(this.RecSite);

    public void SetRecSite(byte[] recSite)
    {
        SetRecSite(recSite, null, 0, "");
    }

    public void SetRecSite(byte[] recSite, string parentRecSite, double changeRatio, string changeKind)
    {
        this.RecSite = AutoWin.ReflectionScript.ReflectionScriptRecSite.ParseHex(
            AutoWin.ReflectionScript.ReflectionScriptRecSite.FormatHex(recSite));
        AddRecSiteHistoryEntry(new AutoWin.ReflectionScript.RecSiteHistoryEntry(
            this.RecSiteHex,
            parentRecSite ?? "",
            changeRatio,
            changeKind ?? ""));
    }

    private void EnsureRecSite()
    {
        this.RecSiteHistory ??= new();
        byte[] normalized = AutoWin.ReflectionScript.ReflectionScriptRecSite.ParseHex(this.RecSiteHex);
        this.RecSite = normalized.All(value => value == 0)
            ? AutoWin.ReflectionScript.ReflectionScriptRecSite.CreateNew()
            : normalized;
        AddRecSiteHistoryEntry(new AutoWin.ReflectionScript.RecSiteHistoryEntry(
            this.RecSiteHex,
            changeKind: "Create"));
    }

    private void AddRecSiteHistoryEntry(AutoWin.ReflectionScript.RecSiteHistoryEntry entry)
    {
        this.RecSiteHistory ??= new();
        if (entry is null || string.IsNullOrWhiteSpace(entry.RecSite))
        {
            return;
        }

        if (this.RecSiteHistory.Any(existing => string.Equals(existing.RecSite, entry.RecSite, StringComparison.OrdinalIgnoreCase)))
        {
            return;
        }

        this.RecSiteHistory.Add(entry);
        int limit = AutoWin.ReflectionScript.ReflectionScriptRecSite.DefaultHistoryLimit;
        if (this.RecSiteHistory.Count > limit)
        {
            this.RecSiteHistory.RemoveRange(0, this.RecSiteHistory.Count - limit);
        }
    }


    [field: NonSerialized]
    public event DataUpdatedEventHandler DataUpdated;

    public delegate void DataUpdatedEventHandler(DynHost sender, HostDataUpdatedEventArgs e);
    public void RaiseHostDataUpdatedEvent(DynHost sender, HostDataUpdatedEventArgs e)
    {
        DataUpdated?.Invoke(sender, e);
        //dataUpdated(sender, e);
    }

    [NonSerialized]
    public DynClass MyDefClass;
    private string m_defTypeName;
    private string m_defDpName;
    private bool m_hadDefDp;
    public DynClass MyDataClass
    {
        get
        {
            if (this.Data is null) return this.MyDefClass;
            return DynClass.GetClass(this.Data.GetType());
        }
    }
    [field: NonSerialized]
    public DynProperty DefDp { get; set; }

    [NonSerialized]
    private IBox[] m_boxedDefArgs;
    public SortedList<string, object> Attachments { get; } = new();

    [NonSerialized]
    private List<DynProperty> m_attachedProperties = new();
    [NonSerialized]
    private List<DynMethod> m_attachedMethods = new();

    public List<DynProperty> AttachedProperties
    {
        get
        {
            EnsureAttachedMemberLists();
            return this.m_attachedProperties;
        }
        set => this.m_attachedProperties = value ?? new();
    }

    public List<DynMethod> AttachedMethods
    {
        get
        {
            EnsureAttachedMemberLists();
            return this.m_attachedMethods;
        }
        set => this.m_attachedMethods = value ?? new();
    }
    public Dictionary<string, DynMember> ExtensionMembers { get; } = new();

    public IEnumerable<KeyValuePair<string, DynProperty>> ExtensionProperties =>
        this.ExtensionMembers
            .Where(kv => kv.Value is DynProperty)
            .Select(kv => new KeyValuePair<string, DynProperty>(kv.Key, (DynProperty)kv.Value));

    public IEnumerable<KeyValuePair<string, DynMethod>> ExtensionMethods =>
        this.ExtensionMembers
            .Where(kv => kv.Value is DynMethod)
            .Select(kv => new KeyValuePair<string, DynMethod>(kv.Key, (DynMethod)kv.Value));

    public List<string> SelectedSkinTypeNames { get; private set; } = new();

    [field: NonSerialized]
    public DynHost ParentHost { get; set; }

    internal object m_data;
    public object Data
    {
        get
        {
            return this.m_data;
        }
        set
        {
            this.m_data = value;
            Type originContainerType = this.ParentHost?.DataType ?? this.DataType;
            //this.MemberPathCache.Clear();
            if (this.ParentHost is not null)
            {
                this.RaiseHostDataUpdatedEvent(this, new HostDataUpdatedEventArgs() { IsCascadeUpdate = false, OriginContainerType = originContainerType });
            }

            CascadUpdateData(false, originContainerType);
        }
    }
    public string ErrorMessage { get; set; }
    public virtual DynHost RootHost
    {
        get
        {
            if (this.ParentHost == null)
                return this;
            else
                return this.ParentHost.RootHost;
        }
    }

    public List<DynProperty> GetDataProperties(
        AutoWin.Display.DisplayMemberOrderMode orderMode = AutoWin.Display.DisplayMemberOrderMode.DefinedOrder,
        bool includeStaticMembers = true)
    {
        using IDisposable measure = AutoWin.PerformanceTrace.Measure($"Get data properties: {this.DataType.FullName}");
        List<DynProperty> list1 = new();
        if (this.Data is null)
        {
            if (includeStaticMembers)
            {
                foreach (DynProperty p1 in this.MyDataClass.Properties)
                {
                    if (p1.IsStatic)
                    {
                        list1.Add(p1);
                    }
                }
                foreach (DynProperty p1 in this.AttachedProperties)
                {
                    if (p1.IsStatic)
                    {
                        list1.Add(p1);
                    }
                }
            }
        }
        else
        {
            foreach (DynProperty p1 in this.MyDataClass.Properties)
            {
                if (includeStaticMembers || !p1.IsStatic)
                {
                    list1.Add(p1);
                }
            }
            if (typeof(IDynMemberProvider).IsAssignableFrom(this.Data.GetType()))
            {
                foreach (DynProperty p1 in ((IDynMemberProvider)this.Data).ProvideProperties())
                {
                    if (includeStaticMembers || !p1.IsStatic)
                    {
                        list1.Add(p1);
                    }
                }
            }
            foreach (DynProperty p1 in this.AttachedProperties)
            {
                if (includeStaticMembers || !p1.IsStatic)
                {
                    list1.Add(p1);
                }
            }
        }
        return AutoWin.Display.DynMemberDisplayOrderService.PreparePropertiesForDisplay(this, list1, orderMode);
    }

    public List<DynMethod> GetDataMethods()
    {
        using IDisposable measure = AutoWin.PerformanceTrace.Measure($"Get data methods: {this.DataType.FullName}");
        List<DynMethod> list1 = new();
        if (this.Data is null)
        {
            list1.AddRange(Array.FindAll(this.MyDataClass.Methods, p => p.IsStatic));
            list1.AddRange(this.AttachedMethods.FindAll(m => m.IsStatic));
        }
        else
        {
            list1.AddRange(this.MyDataClass.Methods);
            if (typeof(IDynMemberProvider).IsAssignableFrom(this.Data.GetType()))
            {
                list1.AddRange(((IDynMemberProvider)this.Data).ProvideMethods());
            }
            list1.AddRange(this.AttachedMethods);
        }
        return list1;
    }

    public IReadOnlyList<Skin> GetCompatibleSkins()
    {
        return Skin.ScanSkinsInAppDomain(this.Data)
            .OrderBy(skin => skin.GetType().FullName ?? skin.GetType().Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public IReadOnlyList<Type> GetSelectedSkinTypes()
    {
        return this.SelectedSkinTypeNames
            .Select(name => Skin.TryResolveSkinType(name, out Type type) ? type : null)
            .Where(type => type is not null)
            .ToList();
    }

    public bool HasSelectedSkin(string skinTypeName)
    {
        if (!Skin.TryResolveSkinType(skinTypeName, out Type requestedType))
        {
            return false;
        }

        string requestedIdentity = Skin.GetSkinTypeIdentity(requestedType);
        return this.SelectedSkinTypeNames.Any(name =>
            string.Equals(name, requestedIdentity, StringComparison.Ordinal)
            || (Skin.TryResolveSkinType(name, out Type selectedType)
                && selectedType == requestedType
                && Skin.CreateSkin(selectedType, this.Data) is not null));
    }

    public void SetSelectedSkinTypes(IEnumerable<Type> skinTypes)
    {
        this.SelectedSkinTypeNames = (skinTypes ?? [])
            .Where(type => type is not null)
            .Select(Skin.GetSkinTypeIdentity)
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .Distinct(StringComparer.Ordinal)
            .ToList();
        RebuildAttachedExtensionMembers();
    }

    public void ClearSelectedSkins()
    {
        this.SelectedSkinTypeNames.Clear();
        RebuildAttachedExtensionMembers();
    }

    public void AddExtensionMember(string memberPath, DynMember member)
    {
        if (member is null)
        {
            throw new ArgumentNullException(nameof(member));
        }

        if (member is not DynProperty and not DynMethod)
        {
            throw new ArgumentException("Extension member must be a DynProperty or DynMethod.", nameof(member));
        }

        if (!CanStoreExtensionMember(member, out string issue))
        {
            throw new ArgumentException(issue, nameof(member));
        }

        string key = BuildExtensionMemberKey(memberPath, member.Name);
        AddExtensionMemberCore(key, SerializeExt.DeepClone(member), propagateUpstream: true);
    }

    public void RemoveExtensionMember(string extensionMemberKey)
    {
        RemoveExtensionMemberCore(extensionMemberKey, propagateUpstream: true);
    }

    public void ReplaceExtensionMembers(IEnumerable<KeyValuePair<string, DynMember>> extensionMembers)
    {
        if (extensionMembers is null)
        {
            throw new ArgumentNullException(nameof(extensionMembers));
        }

        List<KeyValuePair<string, DynMember>> newMembers = extensionMembers.ToList();
        foreach (string key in this.ExtensionMembers.Keys.ToList())
        {
            RemoveExtensionMemberCore(key, propagateUpstream: true);
        }

        foreach (KeyValuePair<string, DynMember> item in newMembers)
        {
            if (item.Value is null)
            {
                continue;
            }

            if (!CanStoreExtensionMember(item.Value, out string issue))
            {
                throw new ArgumentException(issue, nameof(extensionMembers));
            }

            AddExtensionMemberCore(item.Key, SerializeExt.DeepClone(item.Value), propagateUpstream: true);
        }
    }

    public static bool CanStoreExtensionMember(DynMember member, out string issue)
    {
        if (member is null)
        {
            issue = "Extension member is required.";
            return false;
        }

        if (member is not DynProperty and not DynMethod)
        {
            issue = "Extension member must be a DynProperty or DynMethod.";
            return false;
        }

        if (member is DelegateDynProperty or DelegateDynMethod)
        {
            issue = "Delegate-backed extension members are runtime callbacks and cannot be stored as durable ExtensionMembers.";
            return false;
        }

        issue = null;
        return true;
    }

    private void AddExtensionMemberCore(string extensionMemberKey, DynMember member, bool propagateUpstream)
    {
        string normalizedKey = NormalizeExtensionMemberKey(extensionMemberKey);
        string oldInventory = AutoWin.ReflectionScript.ReflectionScriptRecSite.CreateHostInventorySnapshot(this);
        this.ExtensionMembers[normalizedKey] = member;
        this.RebuildAttachedExtensionMembers();
        AutoWin.ReflectionScript.ReflectionScriptRecSite.TryUpdateHostRecSiteForExtensionMemberChange(
            this,
            oldInventory,
            "HostExtensionMemberUpsert");

        if (propagateUpstream && this.ParentHost is not null && this.DefDp is not null)
        {
            string parentKey = PrefixExtensionMemberKeyForParent(normalizedKey, GetExtensionPathSegmentFromParent());
            this.ParentHost.AddExtensionMemberCore(parentKey, member, propagateUpstream: true);
        }
    }

    private void RemoveExtensionMemberCore(string extensionMemberKey, bool propagateUpstream)
    {
        string normalizedKey = NormalizeExtensionMemberKey(extensionMemberKey);
        string oldInventory = AutoWin.ReflectionScript.ReflectionScriptRecSite.CreateHostInventorySnapshot(this);
        this.ExtensionMembers.Remove(normalizedKey);
        this.RebuildAttachedExtensionMembers();
        AutoWin.ReflectionScript.ReflectionScriptRecSite.TryUpdateHostRecSiteForExtensionMemberChange(
            this,
            oldInventory,
            "HostExtensionMemberRemove");

        if (propagateUpstream && this.ParentHost is not null && this.DefDp is not null)
        {
            string parentKey = PrefixExtensionMemberKeyForParent(normalizedKey, GetExtensionPathSegmentFromParent());
            this.ParentHost.RemoveExtensionMemberCore(parentKey, propagateUpstream: true);
        }
    }

    public void RebuildAttachedExtensionMembers()
    {
        EnsureAttachedMemberLists(rebuildExtensionsIfCreated: false);
        RebuildAttachedExtensionMembersCore();
    }

    private void RebuildAttachedExtensionMembersCore()
    {
        this.m_attachedProperties.RemoveAll(IsRuntimeProjectedMember);
        this.m_attachedMethods.RemoveAll(IsRuntimeProjectedMember);

        foreach (KeyValuePair<string, DynMember> item in this.ExtensionMembers)
        {
            if (!IsCurrentHostExtensionKey(item.Key))
            {
                continue;
            }

            DynMember projection = CreateProjectedExtensionMember(item.Key, item.Value);
            if (projection is DynProperty property)
            {
                this.m_attachedProperties.Add(property);
            }
            else if (projection is DynMethod method)
            {
                this.m_attachedMethods.Add(method);
            }
        }

        AddSelectedSkinMethods();
    }

    private void EnsureAttachedMemberLists(bool rebuildExtensionsIfCreated = true)
    {
        bool created = false;
        if (this.m_attachedProperties is null)
        {
            this.m_attachedProperties = new();
            created = true;
        }
        if (this.m_attachedMethods is null)
        {
            this.m_attachedMethods = new();
            created = true;
        }

        if (created && rebuildExtensionsIfCreated)
        {
            RebuildAttachedExtensionMembersCore();
            return;
        }

        if (rebuildExtensionsIfCreated
            && (this.ExtensionMembers.Any(item => IsCurrentHostExtensionKey(item.Key)) || this.SelectedSkinTypeNames.Count > 0)
            && !this.m_attachedProperties.Cast<DynMember>().Concat(this.m_attachedMethods).Any(IsRuntimeProjectedMember))
        {
            RebuildAttachedExtensionMembersCore();
        }
    }

    private void AddSelectedSkinMethods()
    {
        if (this.Data is null || this.SelectedSkinTypeNames.Count == 0)
        {
            return;
        }

        foreach (string skinTypeName in this.SelectedSkinTypeNames.ToArray())
        {
            if (!Skin.TryResolveSkinType(skinTypeName, out Type skinType))
            {
                continue;
            }

            Skin skin = Skin.CreateSkin(skinType, this.Data);
            if (skin is null)
            {
                continue;
            }

            foreach (MethodInfo method in GetRunnableSkinMethods(skin.GetType()))
            {
                this.m_attachedMethods.Add(new ProjectedSkinDynMethod(skin.GetType(), method));
            }
        }
    }

    private static IEnumerable<MethodInfo> GetRunnableSkinMethods(Type skinType)
    {
        return skinType
            .GetMethods(BindingFlags.Instance | BindingFlags.Public)
            .Where(method => !method.IsSpecialName)
            .Where(method => !method.ContainsGenericParameters)
            .Where(method => method.DeclaringType != typeof(object))
            .Where(method => method.DeclaringType != typeof(Skin))
            .Where(method => method.DeclaringType is null
                || !method.DeclaringType.IsGenericType
                || method.DeclaringType.GetGenericTypeDefinition() != typeof(Skin<>))
            .Where(method => method.GetCustomAttribute<DisplayMemberDynAttribute>(inherit: true)?.NotDisplayed != true);
    }

    public static string BuildExtensionMemberKey(string hostPath, string memberName)
    {
        if (string.IsNullOrWhiteSpace(memberName))
        {
            throw new ArgumentException("Extension member name is required.", nameof(memberName));
        }

        string normalizedHostPath = NormalizeExtensionHostPath(hostPath);
        return string.IsNullOrEmpty(normalizedHostPath) ? memberName.Trim() : normalizedHostPath + "." + memberName.Trim();
    }

    public static string GetExtensionMemberHostPath(string extensionMemberKey)
    {
        string key = NormalizeExtensionMemberKey(extensionMemberKey);
        int separatorIndex = key.LastIndexOf('.');
        return separatorIndex < 0 ? CurrentHostExtensionPath : key[..separatorIndex];
    }

    public static string GetExtensionMemberLocalName(string extensionMemberKey)
    {
        string key = NormalizeExtensionMemberKey(extensionMemberKey);
        int separatorIndex = key.LastIndexOf('.');
        return separatorIndex < 0 ? key : key[(separatorIndex + 1)..];
    }

    public static bool IsCurrentHostExtensionKey(string extensionMemberKey)
    {
        return GetExtensionMemberHostPath(extensionMemberKey) == CurrentHostExtensionPath;
    }

    public static bool TryShiftExtensionMemberKeyToChild(string extensionMemberKey, string childHostPathSegment, out string shiftedKey)
    {
        shiftedKey = null;
        string key = NormalizeExtensionMemberKey(extensionMemberKey);
        string childSegment = NormalizeExtensionHostPath(childHostPathSegment);
        if (string.IsNullOrEmpty(childSegment))
        {
            return false;
        }

        string prefix = childSegment + ".";
        if (!key.StartsWith(prefix, StringComparison.Ordinal))
        {
            return false;
        }

        shiftedKey = key[prefix.Length..];
        return !string.IsNullOrWhiteSpace(shiftedKey);
    }

    public static string PrefixExtensionMemberKeyForParent(string childExtensionMemberKey, string childHostPathSegment)
    {
        string key = NormalizeExtensionMemberKey(childExtensionMemberKey);
        string childSegment = NormalizeExtensionHostPath(childHostPathSegment);
        if (string.IsNullOrEmpty(childSegment))
        {
            return key;
        }

        return childSegment + "." + key;
    }

    private static string NormalizeExtensionHostPath(string hostPath)
    {
        if (string.IsNullOrWhiteSpace(hostPath) || hostPath.Trim() == ".")
        {
            return CurrentHostExtensionPath;
        }

        return hostPath.Trim().Trim('.');
    }

    private static string NormalizeExtensionMemberKey(string extensionMemberKey)
    {
        if (string.IsNullOrWhiteSpace(extensionMemberKey))
        {
            throw new ArgumentException("Extension member key is required.", nameof(extensionMemberKey));
        }

        return extensionMemberKey.Trim().Trim('.');
    }

    private static bool IsProjectedExtensionMember(DynMember member)
    {
        return member?.Attributes?.Any(a => a is ProjectedExtensionMemberDynAttribute) == true;
    }

    private static bool IsRuntimeProjectedMember(DynMember member)
    {
        return member?.Attributes?.Any(a => a is ProjectedExtensionMemberDynAttribute or ProjectedSkinMemberDynAttribute) == true;
    }

    private static DynMember CreateProjectedExtensionMember(string extensionMemberKey, DynMember member)
    {
        return member switch
        {
            DynProperty property => new ProjectedExtensionDynProperty(extensionMemberKey, property),
            DynMethod method => new ProjectedExtensionDynMethod(extensionMemberKey, method),
            _ => null
        };
    }

    private static void CopyExtensionProjectionMetadata(DynMember projection, DynMember source)
    {
        projection.MyClass = source.MyClass;
        projection.Params = source.Params?.ToArray() ?? Array.Empty<(string, Type)>();
        projection.ArgDefaultValues = source.ArgDefaultValues?.ToArray();
        projection.ReturnType = source.ReturnType;
        projection.IsStatic = source.IsStatic;
        projection.Attributes = (source.Attributes ?? Array.Empty<DynAttribute>())
            .Where(a => a is not ProjectedExtensionMemberDynAttribute)
            .Append(new ProjectedExtensionMemberDynAttribute())
            .ToArray();
        projection.ParamAttributes = new SortedList<string, List<DynAttribute>>();
        foreach (KeyValuePair<string, List<DynAttribute>> item in source.ParamAttributes ?? new SortedList<string, List<DynAttribute>>())
        {
            projection.ParamAttributes[item.Key] = item.Value?.ToList() ?? new List<DynAttribute>();
        }
    }

    private void InheritExtensionMembersFromParent()
    {
        if (this.ParentHost is null || this.DefDp is null)
        {
            return;
        }

        string childSegment = GetExtensionPathSegmentFromParent();
        foreach (KeyValuePair<string, DynMember> item in this.ParentHost.ExtensionMembers)
        {
            if (TryShiftExtensionMemberKeyToChild(item.Key, childSegment, out string shiftedKey))
            {
                this.ExtensionMembers[shiftedKey] = item.Value;
            }
        }

        this.RebuildAttachedExtensionMembers();
    }

    [Serializable]
    private sealed class ProjectedExtensionDynProperty : DynProperty
    {
        private readonly string extensionMemberKey;
        private readonly string name;

        public ProjectedExtensionDynProperty(string extensionMemberKey, DynProperty source)
        {
            this.extensionMemberKey = extensionMemberKey;
            this.name = source.Name;
            CopyExtensionProjectionMetadata(this, source);
            this.canRead = source.canRead;
            this.canWrite = source.canWrite;
            this.InLineMethods = source.InLineMethods?.ToList() ?? new List<DynMethod>();
        }

        public override string Name => this.name;

        public override object GetValue(DynHost host, params object[] args)
        {
            return GetDurableProperty(host, this.extensionMemberKey).GetValue(host, args);
        }

        public override void SetValue(DynHost host, object value, params object[] args)
        {
            GetDurableProperty(host, this.extensionMemberKey).SetValue(host, value, args);
        }

        private static DynProperty GetDurableProperty(DynHost host, string extensionMemberKey)
        {
            if (host is null || !host.ExtensionMembers.TryGetValue(extensionMemberKey, out DynMember member))
            {
                throw new InvalidOperationException("Projected extension member not found: " + extensionMemberKey);
            }

            if (member is not DynProperty property)
            {
                throw new InvalidOperationException("Projected extension member is not a property: " + extensionMemberKey);
            }

            return property;
        }
    }

    [Serializable]
    private sealed class ProjectedExtensionDynMethod : DynMethod
    {
        private readonly string extensionMemberKey;
        private readonly string name;

        public ProjectedExtensionDynMethod(string extensionMemberKey, DynMethod source)
        {
            this.extensionMemberKey = extensionMemberKey;
            this.name = source.Name;
            CopyExtensionProjectionMetadata(this, source);
            this.PreRunHandler = source.PreRunHandler;
            this.PostRunHandler = source.PostRunHandler;
        }

        public override string Name => this.name;

        public override object invoke(DynHost host, params object[] args)
        {
            return GetDurableMethod(host, this.extensionMemberKey).invoke(host, args);
        }

        private static DynMethod GetDurableMethod(DynHost host, string extensionMemberKey)
        {
            if (host is null || !host.ExtensionMembers.TryGetValue(extensionMemberKey, out DynMember member))
            {
                throw new InvalidOperationException("Projected extension member not found: " + extensionMemberKey);
            }

            if (member is not DynMethod method)
            {
                throw new InvalidOperationException("Projected extension member is not a method: " + extensionMemberKey);
            }

            return method;
        }
    }

    [Serializable]
    private sealed class ProjectedSkinDynMethod : DynMethod
    {
        private readonly Type skinType;
        private readonly MethodInfo method;
        private readonly string name;

        public ProjectedSkinDynMethod(Type skinType, MethodInfo method)
            : base(
                DynClass.GetClass(skinType ?? typeof(object)),
                method?.ReturnType ?? typeof(object),
                (method?.GetParameters() ?? []).Select(parameter => (parameter.Name, parameter.ParameterType)).ToArray())
        {
            this.skinType = skinType ?? throw new ArgumentNullException(nameof(skinType));
            this.method = method ?? throw new ArgumentNullException(nameof(method));
            this.name = method.Name;
            this.ArgDefaultValues = method.GetParameters()
                .Select(parameter => parameter.HasDefaultValue ? parameter.DefaultValue : null)
                .ToArray();

            List<DynAttribute> attributes = method
                .GetCustomAttributes<DynAttribute>(inherit: true)
                .Where(attribute => attribute is not ProjectedSkinMemberDynAttribute)
                .ToList();
            attributes.Add(new ProjectedSkinMemberDynAttribute(Skin.GetSkinTypeIdentity(this.skinType)));
            if (!attributes.Any(attribute => attribute.GetType() == typeof(InlineActionDynAttribute)))
            {
                attributes.Add(new InlineActionDynAttribute
                {
                    DisplayName = method.Name,
                    ToolTip = "Skin: " + (this.skinType.FullName ?? this.skinType.Name)
                });
            }

            this.Attributes = attributes.ToArray();

            foreach (ParameterInfo parameter in method.GetParameters())
            {
                foreach (DynAttribute attribute in parameter.GetCustomAttributes<DynAttribute>(inherit: true))
                {
                    this.ParamAttributes.AddToList(parameter.Name, attribute);
                }
            }
        }

        public override string Name => this.name;

        public override object invoke(DynHost host, params object[] args)
        {
            Skin skin = Skin.CreateSkin(this.skinType, host?.Data);
            if (skin is null)
            {
                throw new InvalidOperationException("Skin is not compatible with host data: " + (this.skinType.FullName ?? this.skinType.Name));
            }

            return this.method.Invoke(skin, args ?? []);
        }
    }

    private string GetExtensionPathSegmentFromParent()
    {
        if (this.DefDp is null)
        {
            return CurrentHostExtensionPath;
        }

        if (this.m_boxedDefArgs is null || this.m_boxedDefArgs.Length == 0)
        {
            return this.DefDp.Name;
        }

        string args = string.Join(",", this.m_boxedDefArgs.Select(box => FormatExtensionPathArgument(box.Data)));
        return this.DefDp.Name + "[" + args + "]";
    }

    private static string FormatExtensionPathArgument(object arg)
    {
        if (arg is null)
        {
            return "null";
        }

        if (arg is string text)
        {
            return text.Replace("\\", "\\\\").Replace("]", "\\]");
        }

        return Convert.ToString(arg, CultureInfo.InvariantCulture)?.Replace("\\", "\\\\").Replace("]", "\\]") ?? "null";
    }



    public IndexedProperty<string, object> MemberPathValue
    {
        get
        {
            return new IndexedProperty<string, object>(get_MemberPathValue, set_MemberPathValue);
        }
    }

    private object get_MemberPathValue(string memberPath)
    {
        //if (memberPath.Contains("."))
        //{
        //    if (!this.MemberPathCache.ContainsKey(memberPath))
        //    {
        //        object cache = AutoWin.Display.MemberPath.GetMemberPathValue(this, typeof(DynHost), memberPath);
        //        this.MemberPathCache[memberPath] = cache;
        //    }
        //    return this.MemberPathCache[memberPath];
        //}
        //else
        //{
        //    return AutoWin.Display.MemberPath.GetMemberPathValue(this, typeof(DynHost), memberPath);
        //}
        return AutoWin.Display.MemberPath.GetMemberPathValue(this, typeof(DynHost), memberPath);
    }
    private void set_MemberPathValue(string memberPath, object value)
    {
        //this.MemberPathCache.Clear();
        AutoWin.Display.MemberPath.SetMemberPathValue(this, typeof(DynHost), memberPath, value, Array.Empty<object>());
    }

    public string DataExtraInfo
    {
        get
        {
            if (this.DataType == this.DefType) return "";
            DynClass dataClass = this.MyDataClass;
            List<string> list1 = new();
            foreach (var dp in dataClass.Properties)
            {
                if (dp.Params.Length == 0 && !Array.Exists(this.MyDefClass.Properties, dp1 => dp1.Params.Length == 0 && dp1.Name == dp.Name))
                {
                    list1.Add(dp.Name + "=" + dp.GetValue(this).ToString());
                }
            }
            return string.Join("\n", list1.ToArray());
        }
    }


    //public object[] DefArgs
    //{
    //    get => Array.ConvertAll<IBox, object>(this.m_boxedDefArgs, b1 => b1.Data);
    //}

    public IndexedProperty<int, object> DefArgs
    {
        get => new IndexedProperty<int, object>(index => this.m_boxedDefArgs[index].Data, (index, value) => this.m_boxedDefArgs[index].Data = value);
    }

    //public IndexedProperty<string, object> Attachments
    //{
    //    //get => new IndexedProperty<string, object>(key => this.m_attachments[key], (key, value) => this.m_attachments[key] = value);
    //    get => new IndexedProperty<string, object>(key => this.m_attachments[key], null);
    //} 


    private void CascadUpdateData(bool isMemberUpdate, Type originContainerType = null)
    {
        if (this.ParentHost is null)
        {
            this.RaiseHostDataUpdatedEvent(this, new HostDataUpdatedEventArgs() { IsCascadeUpdate = isMemberUpdate, OriginContainerType = originContainerType ?? this.DataType });
            return;
        }
        DynHost host1 = this;
        if (isMemberUpdate)
        {
            if (!IsValueTypeLike(this.DataType))
            {
                this.RaiseHostDataUpdatedEvent(this, new HostDataUpdatedEventArgs() { IsCascadeUpdate = true, OriginContainerType = originContainerType ?? this.DataType });
                return;
            }
        }
        if (host1.DefDp != null)
        {
            host1.DefDp.SetValue(host1.ParentHost, host1.Data, Array.ConvertAll<IBox, object>(this.m_boxedDefArgs, b1 => b1.Data));
            host1.ParentHost.CascadUpdateData(true, originContainerType ?? host1.DataType);
        }
    }

    private bool IsValueTypeLike(Type t)
    {
        if (t.IsValueType) return false;
        if (t == typeof(string)) return false; //todo: add record type derivatives when available.
        return true;
    }


    public DynHost(string errorMessage, DynHost parentHost, DynProperty defDp, params object[] args)
    {
        this.m_data = null;
        this.ParentHost = parentHost;
        this.DefDp = defDp;
        this.ErrorMessage = errorMessage;
        if (DefDp != null)
        {
            this.m_boxedDefArgs = new IBox[DefDp.Params.Length];
            for (int i = 0; i < DefDp.Params.Length; i++)
            {
                IBox box1 = (IBox)Activator.CreateInstance(typeof(Box<>).MakeGenericType(DefDp.Params[i].ParamType));
                box1.Data = args[i];
                this.m_boxedDefArgs[i] = box1;
            }
        }
        else
        {
            this.m_boxedDefArgs = Array.Empty<IBox>();
        }
        this.MyDefClass = DynClass.GetClass(this.DefDp.ReturnType);
        EnsureRecSite();
    }
    public DynHost(DynHost parentHost, DynProperty defDp, params object[] args)
    {
        this.ParentHost = parentHost;
        this.DefDp = defDp;
        if (DefDp != null)
        {
            this.m_boxedDefArgs = new IBox[DefDp.Params.Length];
            for (int i = 0; i < DefDp.Params.Length; i++)
            {
                IBox box1 = (IBox)Activator.CreateInstance(typeof(Box<>).MakeGenericType(DefDp.Params[i].ParamType));
                box1.Data = args[i];
                this.m_boxedDefArgs[i] = box1;
            }
        }
        else
        {
            this.m_boxedDefArgs = Array.Empty<IBox>();
        }
        this.m_data = defDp.GetValue(parentHost, args);
        this.MyDefClass = DynClass.GetClass(this.DefDp.ReturnType);
        EnsureRecSite();
        InheritExtensionMembersFromParent();
    }

    public DynHost(object data, Type defType = null)
    {
        this.m_data = data;
        this.ParentHost = null;
        this.DefDp = null;
        this.m_boxedDefArgs = Array.Empty<IBox>();
        Type underlyingType = defType ?? typeof(object);
        this.MyDefClass = DynClass.GetClass(underlyingType);
        EnsureRecSite();
    }

    public Type DefType
    {
        get
        {
            return this.MyDefClass.UnderlyingType;
        }
    }

    public Type DataType
    {
        get
        {
            if (this.Data != null)
                return this.Data.GetType();
            else
                return this.DefType;

        }
    }

    public string GetDataStr()
    {
        return this.MyDataClass.StringConverter.GetStr(this.Data);
    }

    public bool CanRead => string.IsNullOrEmpty(this.ErrorMessage) && (this.DefDp?.canRead ?? true);
    public bool CanWrite => string.IsNullOrEmpty(this.ErrorMessage) && (this.DefDp?.canWrite ?? true);

    [OnSerializing]
    private void OnSerializing(StreamingContext context)
    {
        this.m_defTypeName = this.DefType?.AssemblyQualifiedName;
        this.m_defDpName = this.DefDp?.Name;
        this.m_hadDefDp = this.DefDp is not null;
    }

    [OnDeserialized]
    private void OnDeserialized(StreamingContext context)
    {
        EnsureRecSite();
        this.SelectedSkinTypeNames ??= new();
        Type defType = string.IsNullOrWhiteSpace(this.m_defTypeName)
            ? this.DefDp?.ReturnType ?? this.m_data?.GetType() ?? typeof(object)
            : Type.GetType(this.m_defTypeName, throwOnError: false) ?? typeof(object);
        this.MyDefClass = DynClass.GetClass(defType);
        this.m_boxedDefArgs = Array.Empty<IBox>();
        this.ParentHost = null;
        if (this.m_hadDefDp)
        {
            this.DefDp = new NameDynProperty(string.IsNullOrWhiteSpace(this.m_defDpName) ? "NoName" : this.m_defDpName, defType);
        }
    }

    void IDeserializationCallback.OnDeserialization(object sender)
    {
        EnsureRecSite();
        this.SelectedSkinTypeNames ??= new();
        this.m_attachedProperties ??= new();
        this.m_attachedMethods ??= new();
        this.RebuildAttachedExtensionMembers();
    }

}


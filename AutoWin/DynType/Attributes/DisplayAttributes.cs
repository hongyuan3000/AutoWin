using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace AutoWin.DynType;

[Serializable]
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property | AttributeTargets.Method, Inherited = false, AllowMultiple = true)]
public class DisplayMemberDynAttribute : DynAttribute
{
    public string DisplayName;
    public bool NotDisplayed;
    public double DisplayOrder = double.NaN;
    public string Tooltip;

    public static List<T> SortMembersByDisplayOrder<T>(List<T> members) where T : DynMember
    {
        SortedList<double, T> sorter = new();
        List<T> theRest = new();
        foreach (T member in members)
        {
            DisplayMemberDynAttribute attr1 = member.Attributes.FirstOrDefault(a => a is DisplayMemberDynAttribute) as DisplayMemberDynAttribute;
            if (attr1 != null)
            {
                if (double.IsNaN(attr1.DisplayOrder))
                {
                    theRest.Add(member);
                }
                else
                {
                    sorter.Add(attr1.DisplayOrder, member);
                }
            }
            else
            {
                theRest.Add(member);
            }
        }
        theRest.InsertRange(0, sorter.Values);
        return theRest;
    }
}

[Serializable]
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct, Inherited = false)]
public class DisplayTypeDynAttribute : DynAttribute
{
    public string FilterFuncName;
    public string SortFuncName;
    public bool OriginalOrder = false;

    public DisplayTypeDynAttribute(string filterFuncName = "Display_FilterMembers", string sortFuncName = "Display_SortMembers")
    {
        this.FilterFuncName = filterFuncName;
        this.SortFuncName = sortFuncName;
    }

    public DisplayTypeDynAttribute(bool originalOrder)
    {
        this.OriginalOrder = originalOrder;
    }

    public Func<List<string>, List<string>> FilterFunc;
    public Func<List<string>, List<string>> SortFunc;

    public List<T> ApplyToInstance<T>(object data, List<T> members) where T : DynMember
    {
        List<string> names = members.ConvertAll(x => x.Name);
        List<string> filteredNames = GetFilteredNamesForInstance(data, names);
        List<T> filteredMembers = ApplyFilterSelection(members, filteredNames);
        List<string> sortedNames = GetOrderedNamesForInstance(data, filteredMembers.ConvertAll(x => x.Name));
        return ApplyNameOrder(filteredMembers, sortedNames);
    }

    public List<T> ApplyToType<T>(Type dataType, List<T> members) where T : DynMember
    {
        List<string> names = members.ConvertAll(x => x.Name);
        List<string> filteredNames = GetFilteredNamesForType(dataType, names);
        List<T> filteredMembers = ApplyFilterSelection(members, filteredNames);
        List<string> sortedNames = GetOrderedNamesForType(dataType, filteredMembers.ConvertAll(x => x.Name));
        return ApplyNameOrder(filteredMembers, sortedNames);
    }

    public List<string> GetFilteredNamesForInstance(object data, List<string> memberNames)
    {
        return ApplyFilter(memberNames, data?.GetType(), data, allowInstanceMembers: true);
    }

    public List<string> GetFilteredNamesForType(Type dataType, List<string> memberNames)
    {
        return ApplyFilter(memberNames, dataType, null, allowInstanceMembers: false);
    }

    public List<string> GetOrderedNamesForInstance(object data, List<string> memberNames)
    {
        return ApplySort(memberNames, data?.GetType(), data, allowInstanceMembers: true);
    }

    public List<string> GetOrderedNamesForType(Type dataType, List<string> memberNames)
    {
        return ApplySort(memberNames, dataType, null, allowInstanceMembers: false);
    }

    public List<T> FilterMembers<T>(object data, List<T> members) where T : DynMember
    {
        return ApplyToInstance(data, members);
    }

    public List<T> SortMembers<T>(object data, List<T> members) where T : DynMember
    {
        return ApplyToInstance(data, members);
    }

    public List<T> FilterMembersByType<T>(Type dataType, List<T> members) where T : DynMember
    {
        return ApplyToType(dataType, members);
    }

    public List<T> SortMembersByType<T>(Type dataType, List<T> members) where T : DynMember
    {
        return ApplyToType(dataType, members);
    }

    private List<string> ApplyFilter(List<string> memberNames, Type hostType, object target, bool allowInstanceMembers)
    {
        if (this.FilterFunc != null)
        {
            return this.FilterFunc(memberNames);
        }

        MethodInfo method = FindListTransformMethod(hostType, this.FilterFuncName, allowInstanceMembers);
        if (method is null)
        {
            return memberNames;
        }

        return InvokeListTransform(method, target, memberNames);
    }

    private List<string> ApplySort(List<string> memberNames, Type hostType, object target, bool allowInstanceMembers)
    {
        if (this.SortFunc != null)
        {
            return this.SortFunc(memberNames);
        }

        MethodInfo method = FindListTransformMethod(hostType, this.SortFuncName, allowInstanceMembers);
        if (method is not null)
        {
            return InvokeListTransform(method, target, memberNames);
        }

        if (this.OriginalOrder && hostType is not null)
        {
            return hostType.GetMembers().Select(x => x.Name).ToList();
        }

        return memberNames;
    }

    private static MethodInfo FindListTransformMethod(Type hostType, string methodName, bool allowInstanceMembers)
    {
        if (hostType is null || string.IsNullOrWhiteSpace(methodName))
        {
            return null;
        }

        BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;
        if (allowInstanceMembers)
        {
            flags |= BindingFlags.Instance;
        }

        return hostType.GetMethod(methodName, flags, null, [typeof(List<string>)], null);
    }

    private static List<string> InvokeListTransform(MethodInfo method, object target, List<string> memberNames)
    {
        object invocationTarget = method.IsStatic ? null : target;
        return (List<string>)method.Invoke(invocationTarget, [memberNames]);
    }

    private static List<T> ApplyNameOrder<T>(List<T> members, List<string> orderedNames) where T : DynMember
    {
        SortedList<int, T> matchedMembers = new();
        List<T> unmatchedMembers = new();

        foreach (T member in members)
        {
            int index = orderedNames.IndexOf(member.Name);
            if (index >= 0)
            {
                matchedMembers.Add(index, member);
            }
            else
            {
                unmatchedMembers.Add(member);
            }
        }

        unmatchedMembers.InsertRange(0, matchedMembers.Values);
        return unmatchedMembers;
    }

    private static List<T> ApplyFilterSelection<T>(List<T> members, List<string> filteredNames) where T : DynMember
    {
        SortedList<int, T> keptMembers = new();
        foreach (T member in members)
        {
            int index = filteredNames.IndexOf(member.Name);
            if (index >= 0)
            {
                keptMembers.Add(index, member);
            }
        }
        return keptMembers.Values.ToList();
    }
}

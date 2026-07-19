using AutoWin.DynType;
using System;
using System.Collections.Generic;
using System.Linq;

namespace AutoWin.Display;

public static class DynMemberDisplayOrderService
{
    public static List<DynProperty> PreparePropertiesForDisplay(DynHost host, List<DynProperty> members, DisplayMemberOrderMode orderMode = DisplayMemberOrderMode.DefinedOrder)
    {
        members ??= new();
        return PreparePropertiesForDisplayCore(
            members,
            host.MyDataClass,
            host.Data,
            host.Data is null ? host.DefType : null,
            orderMode);
    }

    public static List<DynProperty> PreparePropertiesForDisplay(Type dataType, List<DynProperty> members, DisplayMemberOrderMode orderMode = DisplayMemberOrderMode.DefinedOrder)
    {
        members ??= new();
        return PreparePropertiesForDisplayCore(
            members,
            DynClass.GetClass(dataType),
            data: null,
            declaredType: dataType,
            orderMode);
    }

    private static List<DynProperty> PreparePropertiesForDisplayCore(
        List<DynProperty> members,
        DynClass dynClass,
        object data,
        Type declaredType,
        DisplayMemberOrderMode orderMode)
    {
        using IDisposable measure = PerformanceTrace.Measure($"Prepare properties for display: {dynClass?.Name}");
        DisplayTypeDynAttribute displayType = Array.Find(dynClass.Attributes, a => a is DisplayTypeDynAttribute) as DisplayTypeDynAttribute;
        List<DynProperty> filteredMembers = ApplyDisplayTypeFilter(members, displayType, data, declaredType);
        List<DynProperty> displayOrderedMembers = GetDisplayOrderedMembers(filteredMembers);
        List<DynProperty> remainingMembers = RemoveMembers(filteredMembers, displayOrderedMembers);

        if (orderMode == DisplayMemberOrderMode.Alphabetical)
        {
            displayOrderedMembers.AddRange(SortAlphabetically(remainingMembers));
            return displayOrderedMembers;
        }

        List<string> typeOrderedNames = GetDisplayTypeOrderedNames(displayType, remainingMembers.Select(m => m.Name).ToList(), data, declaredType);
        List<DynProperty> typeOrderedMembers = ApplyExplicitNameOrder(remainingMembers, typeOrderedNames);
        List<DynProperty> unorderedMembers = RemoveMembers(remainingMembers, typeOrderedMembers);

        if (orderMode == DisplayMemberOrderMode.DefinedThenAlphabeticalRemainder)
        {
            unorderedMembers = SortAlphabetically(unorderedMembers);
        }

        displayOrderedMembers.AddRange(typeOrderedMembers);
        displayOrderedMembers.AddRange(unorderedMembers);
        return displayOrderedMembers;
    }

    private static List<DynProperty> ApplyDisplayTypeFilter(
        List<DynProperty> members,
        DisplayTypeDynAttribute displayType,
        object data,
        Type declaredType)
    {
        if (displayType is null)
        {
            return new List<DynProperty>(members);
        }

        List<string> names = members.Select(m => m.Name).ToList();
        List<string> filteredNames = data is null
            ? displayType.GetFilteredNamesForType(declaredType, names)
            : displayType.GetFilteredNamesForInstance(data, names);

        return ApplyExplicitNameOrder(members, filteredNames);
    }

    private static List<string> GetDisplayTypeOrderedNames(
        DisplayTypeDynAttribute displayType,
        List<string> memberNames,
        object data,
        Type declaredType)
    {
        if (displayType is null)
        {
            return new();
        }

        return data is null
            ? displayType.GetOrderedNamesForType(declaredType, memberNames)
            : displayType.GetOrderedNamesForInstance(data, memberNames);
    }

    private static List<DynProperty> GetDisplayOrderedMembers(List<DynProperty> members)
    {
        List<(DynProperty Member, double Order, int Index)> orderedMembers = new();
        for (int index = 0; index < members.Count; index++)
        {
            DynProperty member = members[index];
            DisplayMemberDynAttribute attr = GetDisplayMemberAttribute(member);
            if (attr is not null && !double.IsNaN(attr.DisplayOrder))
            {
                orderedMembers.Add((member, attr.DisplayOrder, index));
            }
        }

        orderedMembers.Sort((left, right) =>
        {
            int orderCompare = left.Order.CompareTo(right.Order);
            return orderCompare != 0 ? orderCompare : left.Index.CompareTo(right.Index);
        });

        return orderedMembers.Select(item => item.Member).ToList();
    }

    private static List<DynProperty> ApplyExplicitNameOrder(List<DynProperty> members, List<string> orderedNames)
    {
        if (orderedNames.Count == 0 || members.Count == 0)
        {
            return new();
        }

        Dictionary<string, DynProperty> membersByName = new(StringComparer.Ordinal);
        foreach (DynProperty member in members)
        {
            membersByName.TryAdd(member.Name, member);
        }

        List<DynProperty> orderedMembers = new();
        HashSet<DynProperty> addedMembers = new();
        foreach (string name in orderedNames)
        {
            if (membersByName.TryGetValue(name, out DynProperty member) && addedMembers.Add(member))
            {
                orderedMembers.Add(member);
            }
        }
        return orderedMembers;
    }

    private static List<DynProperty> SortAlphabetically(List<DynProperty> members)
    {
        return members
            .OrderBy(GetDisplayLabel, StringComparer.OrdinalIgnoreCase)
            .ThenBy(m => m.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static string GetDisplayLabel(DynProperty member)
    {
        DisplayMemberDynAttribute attr = GetDisplayMemberAttribute(member);
        return attr?.DisplayName ?? member.Name;
    }

    private static DisplayMemberDynAttribute GetDisplayMemberAttribute(DynProperty member)
    {
        if (member.Attributes is null)
        {
            return null;
        }

        foreach (DynAttribute attr in member.Attributes)
        {
            if (attr is DisplayMemberDynAttribute displayMember)
            {
                return displayMember;
            }
        }

        return null;
    }

    private static List<DynProperty> RemoveMembers(List<DynProperty> members, List<DynProperty> membersToRemove)
    {
        if (membersToRemove.Count == 0)
        {
            return new(members);
        }

        HashSet<DynProperty> removeSet = new(membersToRemove);
        List<DynProperty> result = new(members.Count - membersToRemove.Count);
        foreach (DynProperty member in members)
        {
            if (!removeSet.Contains(member))
            {
                result.Add(member);
            }
        }

        return result;
    }
}

using AutoWin.DynType;
using System;
using System.Collections;
using System.Collections.Generic;

namespace AutoWin.Display;

public static class TreeRootListFactory
{
    public static IList CreateRootDataList(IEnumerable<DynHost> rootHosts)
    {
        List<object> rootData = new();
        foreach (DynHost host in rootHosts)
        {
            if (host.Data is not null)
            {
                rootData.Add(host.Data);
            }
        }

        if (rootData.Count == 0)
        {
            return null;
        }

        Type baseType = GetCommonBaseType(rootData);
        IList typedList = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(baseType));
        foreach (object item in rootData)
        {
            typedList.Add(item);
        }
        return typedList;
    }

    private static Type GetCommonBaseType(List<object> items)
    {
        Type baseType = items[0].GetType();
        for (int i = 1; i < items.Count; i++)
        {
            while (!baseType.IsAssignableFrom(items[i].GetType()))
            {
                baseType = baseType.BaseType;
            }
        }
        return baseType;
    }
}

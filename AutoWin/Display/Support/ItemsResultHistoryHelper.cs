using AutoWin.DynType;
using System;
using System.Collections;
using System.Collections.Generic;

namespace AutoWin.Display;

internal static class ItemsResultHistoryHelper
{
    public static void AddToHistory(object result, string note)
    {
        ResultHistoryService.Current.Add(new RunResult(null, result, default, note));
    }

    public static bool TryCopySelectedListItemsToHistory(IList selectedItems, Type itemType)
    {
        if (selectedItems.Count == 1)
        {
            AddToHistory(((DynHost)selectedItems[0]).Data, "Copied from list");
            return true;
        }
        if (selectedItems.Count > 1)
        {
            IList list = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(itemType));
            foreach (DynHost host in selectedItems)
            {
                list.Add(host.Data);
            }
            AddToHistory(list, "Copied from list");
            return true;
        }
        return false;
    }

    public static List<RunResult> GetCompatibleListResults(Type itemType)
    {
        Type rangeType = typeof(List<>).MakeGenericType(itemType);
        return ResultHistoryService.Current
            .GetSnapshot()
            .FindAll(result => result.Result != null && (itemType.IsAssignableFrom(result.Result.GetType()) || rangeType == result.Result.GetType()));
    }

    public static bool TryCopySelectedDictItemsToHistory(IList selectedItems, Type keyType, Type valueType)
    {
        if (selectedItems.Count == 1)
        {
            IKeyValue kv = IKeyValue.Create(keyType, valueType);
            DynHost host = (DynHost)selectedItems[0];
            kv.Key = host.DefArgs[0];
            kv.Value = host.Data;
            AddToHistory(kv, "Copied from dict");
            return true;
        }
        if (selectedItems.Count > 1)
        {
            IKeyValue sample = IKeyValue.Create(keyType, valueType);
            IList list = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(sample.GetType()));
            foreach (DynHost host in selectedItems)
            {
                IKeyValue kv = IKeyValue.Create(keyType, valueType);
                kv.Key = host.DefArgs[0];
                kv.Value = host.Data;
                list.Add(kv);
            }
            AddToHistory(list, "Copied from dict");
            return true;
        }
        return false;
    }

    public static List<RunResult> GetCompatibleDictResults(Type keyType, Type valueType)
    {
        Type itemType = typeof(KeyValue<,>).MakeGenericType(keyType, valueType);
        Type rangeType = typeof(List<>).MakeGenericType(itemType);
        return ResultHistoryService.Current
            .GetSnapshot()
            .FindAll(result => result.Result != null && (itemType == result.Result.GetType() || rangeType == result.Result.GetType()));
    }
}

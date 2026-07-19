using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Collections;

namespace AutoWin.ExtensionMethods;
public static class DictExt
{
    public static void AddToList<TKey, TItem>(this IDictionary<TKey, List<TItem>> dict, TKey key, TItem value)
    {
        List<TItem> list = null;
        if (!dict.TryGetValue(key, out list))
        {
            list = new List<TItem>();
            dict.Add(key, list);
        }
        list.Add(value);
    }

    public static void AddToListByType(this IDictionary<Type, IList> dict, object value)
    {
        IList list = null;
        if (!dict.TryGetValue(value.GetType(), out list))
        {
            list =Activator.CreateInstance(typeof(List<>).MakeGenericType(value.GetType())) as IList;
            dict.Add(value.GetType(), list);
        }
        list.Add(value);
    }


    public static void AddToTotal<TKey>(this IDictionary<TKey, decimal> dict, TKey key, decimal value)
    {
        decimal total = 0;
        if (!dict.TryGetValue(key, out total))
        {
            dict.Add(key, value);
        }
        else
        {
            dict[key] = total + value;
        }
    }

    public static void AddToTotal<TKey>(this IDictionary<TKey, double> dict, TKey key, double value)
    {
        double total = 0;
        if (!dict.TryGetValue(key, out total))
        {
            dict.Add(key, value);
        }
        else
        {
            dict[key] = total + value;
        }
    }
    public static void AddToTotal<TKey>(this IDictionary<TKey, int> dict, TKey key, int value)
    {
        int total = 0;
        if (!dict.TryGetValue(key, out total))
        {
            dict.Add(key, value);
        }
        else
        {
            dict[key] = total + value;
        }
    }
    public static Dictionary<TKey,TValue>AwFindAll<TKey,TValue>(this Dictionary<TKey,TValue> dict, Func<KeyValuePair<TKey, TValue>,bool> predicate )
    {
        Dictionary<TKey, TValue > result = new();
        foreach(KeyValuePair<TKey, TValue> kvp in dict)
        {
            if (predicate(kvp)) result.Add(kvp.Key, kvp.Value);
        }
        return result;
    }
    public static SortedList<TKey, TValue> AwFindAll<TKey, TValue>(this SortedList<TKey, TValue> dict, Func<KeyValuePair<TKey, TValue>, bool> predicate)
    {
        SortedList<TKey, TValue> result = new();
        foreach (KeyValuePair<TKey, TValue> kvp in dict)
        {
            if (predicate(kvp)) result.Add(kvp.Key, kvp.Value);
        }
        return result;
    }
    public static void AwRemoveAll<TKey, TValue>(this IDictionary<TKey, TValue> dict, Func<KeyValuePair<TKey, TValue>, bool> predicate)
    {
        List<TKey> removedKeys = new List<TKey>();
        foreach (KeyValuePair<TKey, TValue> kvp in dict)
        {
            if (predicate(kvp)) removedKeys.Add(kvp.Key);
        }
        foreach (TKey key in removedKeys)
        {
            dict.Remove(key);
        }
    }
}

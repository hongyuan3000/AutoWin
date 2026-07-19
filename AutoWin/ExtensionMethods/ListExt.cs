using AutoWin.ExtensionMethods.Skins;
using AutoWin.Statises;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace AutoWin.ExtensionMethods;
public static class ListExt
{
    public static List<T>Flatten<T>(this IEnumerable<List<T>> listOfLists)
    {
        List<T> flattened = new List<T>();
        foreach (var list1 in listOfLists)
        {
            flattened.AddRange(list1);
        }
        return flattened;
    }

    public static List<object> AwRemoveAll (this IList list, Func<object, bool> predicate)
    {
        List<object> removed =new() ;
        for (int i = list.Count - 1; i >= 0; i--)
        {
            if (predicate(list[i]))
            {
                removed.Add(list[i]);
                list.RemoveAt(i);
            }

        }
        removed.Reverse();
        return removed;
    }


    public static ListSkin<T> Ext<T>(this List<T> list) => new(list);

    //public static List<T> TopsFromEachCategory<T, Tscore, TCategory>(this IEnumerable<T> items, Func<T, Tscore> scoreFunc, Func<T, TCategory> categoryFunc, int numOfTopsEachCategory=1) where Tscore : IComparable<Tscore>
    //{
    //    return Top.GetCategorizedTops(items, scoreFunc, categoryFunc, numOfTopsEachCategory).Values.Flatten();
    //}
    //public static List<T>Tops<T, Tscore>(this IEnumerable<T> items, Func<T, Tscore> scoreFunc, int numOfTops) where Tscore : IComparable<Tscore>
    //{
    //    return Top.GetTops(items, scoreFunc, numOfTops);
    //}

}

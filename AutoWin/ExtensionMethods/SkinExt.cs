using AutoWin.ExtensionMethods.Skins;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;

namespace AutoWin.ExtensionMethods;
public static class SkinExt
{
    public static ListOfListSkin<T> ListOfListExt<T>(this List<List<T>> listOfLists)
    {
        return new ListOfListSkin<T>(listOfLists);
    }

    public static DictionaryOfListSkin<TKey, TItem> DictOfListExt<TKey, TItem>(this IDictionary<TKey, List<TItem>> dict)
    {
        return new DictionaryOfListSkin<TKey, TItem> (dict);
    }

    public static ObjectSkin<T> ObjectExt<T>(this T obj)=>new ObjectSkin<T>(obj);
    public static T Skin<T>(this object obj) where T : Skin
    {
        T skin = Activator.CreateInstance(typeof(T), [obj]) as T;
        return skin;
    }
    public static RngSkin SK(this RandomNumberGenerator rng)=>new RngSkin(rng);
}

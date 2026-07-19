using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
namespace AutoWin.ExtensionMethods.Skins;

// IntelliSense-friendly accessors
public static class SkinAccessors
{
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static BitSkin<T> BitSK<T>(this ref T value)
        where T : unmanaged, IBinaryInteger<T>, IMinMaxValue<T>
        => new(ref value);
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static ByteArraySkin SK(this byte[] value) => new ByteArraySkin(value);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static RngSkin SK(this RandomNumberGenerator rng)=>new RngSkin(rng);
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static DictionaryOfListSkin<TKey, TItem> DictionaryOfListSK<TKey, TItem>(this IDictionary<TKey, List<TItem>> dict) => new(dict);
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static ListSkin<T> ListSK<T>(this List<T> list) => new(list);
    //public static TSkin SK<T,TSkin>(this T obj) where TSkin: Skin<T> =>(TSkin)Activator.CreateInstance(typeof(TSkin), obj);
}


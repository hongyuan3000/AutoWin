using AutoWin.ExtensionMethods;
using System;
using System.Collections.Generic;
namespace AutoWin.ExtensionMethods.Skins;

[Serializable]
public class DictionaryOfListSkin<TKey, TItem> : Skin<IDictionary<TKey, List<TItem>>>
{
    public DictionaryOfListSkin(IDictionary<TKey, List<TItem>> body) : base(body) { }
    public void AddToList(TKey key, TItem item)
    {
        this.Body.AddToList(key, item);
    }
}

using System;
using System.Collections.Generic;
namespace AutoWin.ExtensionMethods.Skins;

[Serializable]
public class ListOfListSkin<T> : Skin<List<List<T>>>
{
    public ListOfListSkin(List<List<T>> body) : base(body) { }
    public List<T> Flatten()
    {
        List<T> list = new List<T>();
        foreach (var item in this.Body)
        {
            list.AddRange(item);
        }
        return list;
    }
}

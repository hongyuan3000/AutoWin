using System;
using System.Collections.Generic;
using System.Linq;
namespace AutoWin.ExtensionMethods.Skins;

[Serializable]
public class ArraySkin<T> : Skin<T[]>
{
    public ArraySkin(T[] body) : base(body)
    {
    }
    public List<T> ToList() => this.Body.ToList();
}

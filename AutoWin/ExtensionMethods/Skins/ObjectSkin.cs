using System;
using System.Reflection;
namespace AutoWin.ExtensionMethods.Skins;

[Serializable]
public class ObjectSkin<T> : Skin<T>
{
    public ObjectSkin(T body) : base(body) { }
    public new T MemberwiseClone()
    {
        MethodInfo method = this.Body.GetType().GetMethod("MemberwiseClone", BindingFlags.Instance | BindingFlags.NonPublic);
        return (T) method.Invoke(this.Body, new object[0]);
    }
    public T DeepClone()
    {
        return AW.DeepClone(this.Body);
    }
}

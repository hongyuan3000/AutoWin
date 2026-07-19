using System;
using AutoWin.DynType;

namespace AutoWin.Display;

[Serializable]
[DisplayTypeDyn]
public class TypeSelectionItem
{
    public TypeSelectionItem(Type type)
    {
        this.Type = type ?? throw new ArgumentNullException(nameof(type));
    }

    [DisplayMemberDyn(DisplayOrder = 0)]
    public string Name => this.Type.Name;

    [DisplayMemberDyn(DisplayOrder = 1)]
    public string Namespace => this.Type.Namespace ?? "";

    [DisplayMemberDyn(DisplayOrder = 2)]
    public string Assembly => this.Type.Assembly.GetName().Name ?? "";

    [DisplayMemberDyn(DisplayOrder = 3)]
    public string FullName => this.Type.FullName ?? this.Type.Name;

    [DisplayMemberDyn(NotDisplayed = true)]
    public Type Type { get; }

    public override string ToString()
    {
        return this.FullName + " [" + this.Assembly + "]";
    }
}

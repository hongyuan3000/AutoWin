using System;
using AutoWin.DynType;

namespace AutoWin.Display.Support.Demos;

[Serializable]
[DisplayTypeDyn]
public class DemoConstructorPicker
{
    public DemoConstructorPicker()
    {
        this.Name = "Default";
        this.Count = 1;
        this.Note = "Created with the parameterless constructor.";
    }

    public DemoConstructorPicker(string name)
    {
        this.Name = name;
        this.Count = 1;
        this.Note = "Created with the name constructor.";
    }

    public DemoConstructorPicker(string name, int count = 3)
    {
        this.Name = name;
        this.Count = count;
        this.Note = "Created with the name/count constructor.";
    }

    [DisplayMemberDyn(DisplayOrder = 0)]
    public string Name { get; set; }

    [DisplayMemberDyn(DisplayOrder = 1)]
    public int Count { get; set; }

    [DisplayMemberDyn(DisplayOrder = 2)]
    public string Note { get; set; }

    public string Summary => this.Name + " x " + this.Count;

    public override string ToString()
    {
        return this.Summary;
    }
}

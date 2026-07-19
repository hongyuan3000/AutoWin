using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace AutoWin.DynType;

public interface IDynMemberProvider
{
    List<DynProperty> ProvideProperties();
    List<DynMethod> ProvideMethods();
    IndexedProperty<string, object> PropertyByName { get; } 
}

[Serializable]
public class DynMemberProvider : IDynMemberProvider
{

    [DisplayMemberDyn(NotDisplayed = true)]
    public SortedList<string, object> Fields = new();
    [DisplayMemberDyn(NotDisplayed = true)]
    public SortedList<string, (Func<DynMemberProvider, object> getter, Action<DynMemberProvider, object> setter)> Properties = new();
    [DisplayMemberDyn(NotDisplayed =true)]
    public SortedList<string, DynMethod> Methods = new();
    [DisplayMemberDyn(NotDisplayed = true)]
    public Func<DynMemberProvider, string> ToStringFunc;
    [DisplayMemberDyn(NotDisplayed =true)]
    public IndexedProperty<string, object> PropertyByName=> new IndexedProperty<string, object>(this.getPropertyValue, this.setPropertyValue);
    private object getPropertyValue(string name)
    {
        if (this.Fields.ContainsKey(name)) return this.Fields[name];
        var gs = this.Properties[name];
        return gs.getter(this);
    }
    private void setPropertyValue(string name, object value)
    {
        if (this.Fields.ContainsKey(name))
        {
            this.Fields[name] = value;
            return;
        }
        var gv= this.Properties[name];
        gv.setter(this, value);
    }
    public List<DynMethod> ProvideMethods()
    {
        return this.Methods.Values.ToList();
    }

    public List<DynProperty> ProvideProperties()
    {
        List<DynProperty> list1 = new();
        foreach( var kv in this.Fields )
        {
            list1.Add(new DelegateDynProperty(kv.Key, os => this.Fields[kv.Key], (os,v) => this.Fields[kv.Key] = v, Array.Empty<object>(), kv.Value?.GetType() ?? typeof(object)));
        }
        foreach(var kv in this.Properties )
        {
            list1.Add(new DelegateDynProperty(kv.Key, os => kv.Value.getter(this), (os, v) => kv.Value.setter(this, v), Array.Empty<object>(), kv.Value.getter.Method.ReturnType));
        }
        list1.Sort((p1,p2)=>p1.Name.CompareTo(p2.Name));
        return list1;
    }
    public override string ToString()
    {
        if (this.ToStringFunc != null) return this.ToStringFunc(this);
        return this.GetType().Name;
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace AutoWin.DynType;

[Serializable]
public class IndexedProperty<TIndex1, TValue>
{
    private Func<TIndex1, TValue> Getter;
    private Action<TIndex1, TValue> Setter;
    public IndexedProperty(Func<TIndex1, TValue> getter, Action<TIndex1, TValue> setter)
    {
        this.Getter = getter;
        this.Setter = setter;
    }
    public TValue this[TIndex1 param1]
    {
        get => Getter == null ? default : Getter(param1);
        set
        {
            if (this.Setter != null) Setter(param1, value);
        }
    }
}

[Serializable]
public class IndexedPropertyFromDict<TIndex1, TValue>
{
    private Dictionary<TIndex1, TValue> Dict;
    public IndexedPropertyFromDict(Dictionary<TIndex1,TValue> dict)
    {
        this.Dict = dict.ToDictionary();
    }
    public TValue this[TIndex1 param1]
    {
        get => this.Dict[param1];
        set
        {
            this.Dict[param1] = value;
        }
    }
}

[Serializable]
public class IndexedPropertyFromList<TValue>
{
    private List<TValue> List;
    public IndexedPropertyFromList(List<TValue> list)
    {
        this.List = list.ToList();
    }
    public TValue this[int param1]
    {
        get => this.List[param1];
        set
        {
            this.List[param1] = value;
        }
    }
}


[Serializable]
public class IndexedProperty<TIndex1, TIndex2, TValue>
{
    private Func<TIndex1, TIndex2, TValue> Getter;
    private Action<TIndex1, TIndex2, TValue> Setter;
    public IndexedProperty(Func<TIndex1, TIndex2, TValue> getter, Action<TIndex1, TIndex2, TValue> setter)
    {
        this.Getter = getter;
        this.Setter = setter;
    }
    public TValue this[TIndex1 param1, TIndex2 param2]
    {
        get => this.Getter == null ? default : Getter(param1, param2);
        set
        {
            if (this.Setter != null) Setter(param1, param2, value);
        }
    }
}

[Serializable]
public abstract class IndexedPropertyBase<THost,TIndex, TValue>
{
    public bool IsReadonly = false;
    public readonly THost Host;
    public IndexedPropertyBase(THost host)
    {
        this.Host = host;
    }
    protected abstract TValue GetValue(TIndex index);
    protected abstract void SetValue(TIndex index, TValue value);
    public TValue this[TIndex index]
    {
        get => GetValue(index);
        set
        {
            if (!IsReadonly) this.SetValue(index, value);
        }
    }
}
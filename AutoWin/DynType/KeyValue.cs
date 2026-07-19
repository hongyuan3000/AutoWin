using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace AutoWin.DynType;

public interface IKeyValue
{
    object Key { get; set; }
    object Value { get; set; }
    Type TKey { get; }
    Type TValue { get; }
    static IKeyValue Create(Type tkey, Type tvalue)
    {
        Type t1 = typeof(KeyValue<,>).MakeGenericType(tkey, tvalue);
        return (IKeyValue)Activator.CreateInstance(t1);
    }
    static IKeyValue Create(Type tkey, Type tvalue, object key, object value)
    {
        Type t1 = typeof(KeyValue<,>).MakeGenericType(tkey, tvalue);
        return (IKeyValue)Activator.CreateInstance(t1, key, value);
    }
    //static IKeyValue Create(Type tIKV, object key, object value)
    //{
    //    return (IKeyValue)Activator.CreateInstance(tIKV, key, value);
    //}
    static IKeyValue CreateFromInstance(object key, object value)
    {
        Type t1 = typeof(KeyValue<,>).MakeGenericType(key.GetType(), value.GetType());
        return (IKeyValue)Activator.CreateInstance(t1, key, value);
    }
}
[Serializable]
public class KeyValue<TKey, TValue> : IKeyValue
{
    public TKey Key { get; set; }
    public TValue Value { get; set; }
    object IKeyValue.Key { get => this.Key; set => this.Key = (TKey)value; }
    object IKeyValue.Value { get => this.Value; set => this.Value = (TValue)value; }
    Type IKeyValue.TKey => typeof(TKey);
    Type IKeyValue.TValue => typeof(TValue);

    public KeyValue()
    {

    }
    public KeyValue(TKey key, TValue value)
    {
        this.Key = key;
        this.Value = value;
    }
}

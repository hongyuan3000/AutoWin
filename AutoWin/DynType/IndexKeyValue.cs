//using System;
//using System.Collections.Generic;
//using System.Linq;
//using System.Text;
//using System.Threading.Tasks;

//namespace AutoWin.DynType
//{
//    public interface IIndexKeyValue
//    {
//        int Index { get; }
//        object Key { get; }
//        object Value { get; set; }
//        Type TKey { get; }
//        Type TValue { get; }
//        static IIndexKeyValue Create(Type tkey, Type tvalue, int index, object key, object value)
//        {
//            Type t1 = typeof(IndexKeyValue<,>).MakeGenericType(tkey, tvalue);
//            return (IIndexKeyValue) Activator.CreateInstance(t1, index, key, value);
//        }
//        static IIndexKeyValue Create(Type tIKV, int index, object key, object value)
//        {
//            return (IIndexKeyValue)Activator.CreateInstance(tIKV, index, key, value);
//        }
//    }
//    [Serializable]
//    public class IndexKeyValue<TKey, TValue> : IIndexKeyValue
//    {
//        public int Index { get;}
//        public TKey Key { get;}
//        public TValue Value { get; set; }
//        object IIndexKeyValue.Key { get => this.Key; }
//        object IIndexKeyValue.Value { get => this.Value; set => this.Value = (TValue)value; }
//        Type IIndexKeyValue.TKey => typeof(TKey);
//        Type IIndexKeyValue.TValue => typeof(TValue);

//        public IndexKeyValue(int index, TKey key, TValue value)
//        {
//            this.Index = index;
//            this.Key = key;
//            this.Value = value;
//        }
//    }
//}

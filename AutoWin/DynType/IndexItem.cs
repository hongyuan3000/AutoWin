//using System;
//using System.Collections.Generic;
//using System.Linq;
//using System.Text;
//using System.Threading.Tasks;

//namespace AutoWin.DynType
//{

//    public interface IIndexItem
//    {
//        int Index { get; }
//        object Item { get; set; }
//        Type TItem { get; }
//        static IIndexKeyValue Create(Type itemType, int index, object item)
//        {
//            Type t1 = typeof(IndexItem<>).MakeGenericType(itemType);
//            return (IIndexKeyValue)Activator.CreateInstance(t1, index, item);
//        }
//    }
//    [Serializable]
//    public class IndexItem<TItem> : IIndexItem
//    {
//        public int Index { get;}
//        public TItem item { get; set; }
//        object IIndexItem.Item { get => this.item; set => this.item = (TItem)value; }

//        Type IIndexItem.TItem => typeof(TItem);

//        public IndexItem(int index, TItem item)
//        {
//            this.Index = index;
//            this.item  = item;
//        }
//    }

//}

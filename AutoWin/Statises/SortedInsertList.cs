using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace AutoWin.Statises;

[Serializable]
public class SortedInsertList<T> : IList<T>, IList
{
    private readonly List<T> _items = new();
    private readonly IComparer<T> _comparer;
    private readonly bool _insertAfterEqual;

    public SortedInsertList(IComparer<T> comparer = null, bool insertAfterEqual = false)
    {
        _comparer = comparer ?? new AutoComparer<T>();
        _insertAfterEqual = insertAfterEqual;
    }

    public void Add(T item)
    {
        int index = BinarySearchInsertIndex(item);
        _items.Insert(index, item);
    }

    int IList.Add(object value)
    {
        VerifyType(value);
        Add((T)value);
        return IndexOf((T)value);
    }

    public bool Remove(T item) => _items.Remove(item);

    void IList.Remove(object value)
    {
        if (IsCompatibleObject(value))
            Remove((T)value);
    }
    public List<T> ToList() => [.. _items];
    public void Clear() => _items.Clear();

    public bool Contains(T item) => _items.Contains(item);

    bool IList.Contains(object value) => IsCompatibleObject(value) && Contains((T)value);

    public void CopyTo(T[] array, int arrayIndex) => _items.CopyTo(array, arrayIndex);

    void ICollection.CopyTo(Array array, int index) => ((ICollection)_items).CopyTo(array, index);

    public IEnumerator<T> GetEnumerator() => _items.GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => _items.GetEnumerator();

    public int IndexOf(T item) => _items.IndexOf(item);

    int IList.IndexOf(object value) => IsCompatibleObject(value) ? IndexOf((T)value) : -1;

    public void Insert(int index, T item) =>
        throw new NotSupportedException("Cannot insert at arbitrary index in a sorted list. Use Add() instead.");

    void IList.Insert(int index, object value) =>
        throw new NotSupportedException("Cannot insert at arbitrary index in a sorted list. Use Add() instead.");

    public void RemoveAt(int index) => _items.RemoveAt(index);

    void IList.RemoveAt(int index) => RemoveAt(index);

    public int Count => _items.Count;

    public bool IsReadOnly => false;

    public bool IsFixedSize => false;

    public object SyncRoot => ((ICollection)_items).SyncRoot;

    public bool IsSynchronized => ((ICollection)_items).IsSynchronized;

    public T this[int index]
    {
        get => _items[index];
        set => throw new NotSupportedException("Cannot set item at index in a sorted list.");
    }

    object IList.this[int index]
    {
        get => this[index]!;
        set => throw new NotSupportedException("Cannot set item at index in a sorted list.");
    }

    private int BinarySearchInsertIndex(T item)
    {
        int low = 0;
        int high = _items.Count;

        while (low < high)
        {
            int mid = (low + high) / 2;
            int cmp = _comparer.Compare(item, _items[mid]);

            if (cmp < 0)
                high = mid;
            else if (cmp > 0)
                low = mid + 1;
            else
                low = _insertAfterEqual ? mid + 1 : mid;
        }

        return low;
    }

    private static bool IsCompatibleObject(object value)
    {
        return value is T || (value == null && default(T) == null);
    }

    private static void VerifyType(object value)
    {
        if (!IsCompatibleObject(value))
            throw new ArgumentException($"Value must be of type {typeof(T)}.", nameof(value));
    }

    [Serializable]
    private class AutoComparer<TValue> : IComparer<TValue>
    {
        public int Compare(TValue a, TValue b)
        {
            if (a is null) return b is null ? 0 : -1;
            if (b is null) return 1;

            if (a is IComparable<TValue> cmpT)
                return cmpT.CompareTo(b);

            if (a is IComparable cmp)
                return cmp.CompareTo(b);

            throw new InvalidOperationException(
                $"Type {typeof(TValue)} must implement IComparable<TValue> or IComparable.");
        }
    }
}
    

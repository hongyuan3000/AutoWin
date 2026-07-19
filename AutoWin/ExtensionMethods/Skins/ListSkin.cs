using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Controls.Primitives;
namespace AutoWin.ExtensionMethods.Skins;

[Serializable]
public class ListSkin<T> : Skin<List<T>>
{
    public ListSkin(List<T> body) : base(body) { }
    public string ElementType => this.Body.GetType().Name;

    public List<T>Distinct()=>this.Body.Distinct().ToList();

    public void StableSort(Comparison<T> comparison)
    {
        List<(T, int)> PosList = new();
        for (int i = 0; i < this.Body.Count; i++)
        {
            PosList.Add((this.Body[i], i));
        }
        int comp((T, int) i1, (T, int) i2)
        {
            int r = comparison(i1.Item1, i1.Item1);
            if (r == 0) { r = i1.Item2.CompareTo(i2.Item2); }
            return r;
        }
        PosList.Sort(comp);
        for (int i = 0; i < this.Body.Count; i++)
        {
            this.Body[i] = PosList[i].Item1;
        }
    }

    public void StableSort<TScore>(Func<T, TScore> scoreFunc) where TScore : IComparable<TScore>
    {
        List<(T, TScore, int)> PosList = new();
        for (int i = 0; i < this.Body.Count; i++)
        {
            PosList.Add((this.Body[i], scoreFunc(this.Body[i]), i));
        }
        int comp((T, TScore, int) i1, (T, TScore, int) i2)
        {
            int r = i1.Item2.CompareTo(i2.Item2);
            if (r == 0) { r = i1.Item3.CompareTo(i2.Item3); }
            return r;
        }
        PosList.Sort(comp);
        for (int i = 0; i < this.Body.Count; i++)
        {
            this.Body[i] = PosList[i].Item1;
        }
    }

    private int BinarySearchInsertIndex(T item, Comparison<T> comparison , bool insertAfterEqual = true)
    {
        int low = 0;
        int high = this.Body.Count;

        while (low < high)
        {
            int mid = (low + high) / 2;
            int cmp = comparison(item, this.Body[mid]);

            if (cmp < 0)
                high = mid;
            else if (cmp > 0)
                low = mid + 1;
            else
                low = insertAfterEqual ? mid + 1 : mid;
        }

        return low;
    }

    /// <summary>
    /// Assume that list is sorted
    /// </summary>
    public int BinaryInsert(T item, Comparison<T> comparison, bool insertAfterEqual = true )
    {
        int index= BinarySearchInsertIndex(item, comparison, insertAfterEqual);
        this.Body.Insert(index, item);
        return index;
    }


    /// <summary>
    /// Remove from current list.  Return removed items.
    /// </summary>
    /// <param name="predicate"></param>
    /// <returns>the REMOVED items</returns>
    public List<T> RemoveAll(Func<T, bool> predicate)
    {
        List<T> removed = new();
        for (int i = this.Body.Count - 1; i >= 0; i--)
        {
            if (predicate(this.Body[i]))
            {
                removed.Add(this.Body[i]);
                this.Body.RemoveAt(i);
            }

        }
        removed.Reverse();
        return removed;
    }


    //public (T MaxItem, TScore MaxScore)? FirstMaxOrDefault<TScore>(Func<T, TScore> scoreFunc) where TScore : IComparable<TScore>
    //{
    //    if (this.Body.Count == 0) return null;
    //    T max = this.Body[0];
    //    TScore maxScore = scoreFunc(max);
    //    for (int i = 1; i < this.Body.Count; i++)
    //    {
    //        TScore score = scoreFunc(this.Body[i]);
    //        if (score.CompareTo(maxScore) > 0)
    //        {
    //            max = this.Body[i];
    //            maxScore = score;
    //        }
    //    }
    //    return (max, maxScore);
    //}

    public List<T> SelectAndSort<TScore>(Func<T, TScore> scoreFunc, Func<TScore, bool> selectFunc) where TScore : IComparable<TScore>
    {
        List<(T, TScore)> scoreKeepers = new();
        foreach (T item in this.Body)
        {
            TScore score = scoreFunc(item);
            if (selectFunc(score)) scoreKeepers.Add((item, score));
        }
        scoreKeepers.Sort((ip1, ip2) => ip1.Item2.CompareTo(ip2.Item2));
        List<T> list = scoreKeepers.ConvertAll(ip => ip.Item1);
        return list;
    }
    public List<T> SelectAndSort<TScore>(Func<T, TScore> scoreFunc, Func<T, TScore, bool> selectFunc) where TScore : IComparable<TScore>
    {
        List<(T, TScore)> scoreKeepers = new();
        foreach (T item in this.Body)
        {
            TScore score = scoreFunc(item);
            if (selectFunc(item, score)) scoreKeepers.Add((item, score));
        }
        scoreKeepers.Sort((ip1, ip2) => ip1.Item2.CompareTo(ip2.Item2));
        List<T> list = scoreKeepers.ConvertAll(ip => ip.Item1);
        return list;
    }
    public List<int> FindIndice(Predicate<T> predicate)
    {
        List<int> indice = new List<int>();
        for (int i = 0; i < this.Body.Count; i++)
        {
            if (predicate(this.Body[i])) indice.Add(i);
        }
        return indice;
    }
    public T Pop(int index = 0)
    {
        T item = this.Body[index];
        this.Body.RemoveAt(index);
        return item;
    }

    public T PopFromLast(int indexFromLast = 0)
    {
        int index = this.Body.Count - 1 - indexFromLast;
        return Pop(index);
    }

    public List<T> PopRange(int index = 0, int count = 1)
    {
        List<T> items = this.Body.GetRange(index, count);
        this.Body.RemoveAt(index);
        return items;
    }

    public List<T> PopRangeFromLast(int indexFromLast = 0, int count = 1)
    {
        int index = this.Body.Count - count - indexFromLast;
        return PopRange(index);
    }
    public List<List<T>> Split(Func<T, bool> isDelimiter, bool keepDelimiter = true)
    {
        List<List<T>> result = [];
        List<T> currentList = [];

        foreach (T item in this.Body)
        {
            if (isDelimiter(item))
            {
                if (keepDelimiter) { currentList.Add(item); }
                result.Add(currentList);
                currentList = [];
            }
            else
            {
                currentList.Add(item);
            }
        }
        if (currentList.Count > 0) result.Add(currentList);
        return result;
    }

    public (List<int> Indices, List<T> MaxItems, TScore MaxScore) Maxes<TScore>(Func<T, TScore> scoreFunc = null, int startIndex = 0, int count = -1) where TScore : IComparable<TScore>
    {
        if (startIndex < 0 || startIndex >= this.Body.Count || count == 0) return (new(), default, default);
        if (count < 0) count = this.Body.Count - startIndex;
        if (scoreFunc == null)
        {
            scoreFunc = item => (TScore)(object)item;
        }
        TScore maxScore = scoreFunc(this.Body[startIndex]);
        List<int> indices = [startIndex];
        List<T> maxItems = new();
        for (int i = startIndex; i < count; i++)
        {
            TScore score = scoreFunc(this.Body[i]);
            int compareResult=score.CompareTo(maxScore);
            if (compareResult > 0)
            {
                maxScore = score;
                maxItems = [this.Body[i]];
                indices = [i];
            }
            else if (compareResult == 0)
            {
                maxItems.Add(this.Body[i]);
                indices.Add(i);
            }
        }
        return (indices, maxItems, maxScore);
    }
    public (List<int> Indices, List<T> MinItems, TScore MinScore) Mins<TScore>(Func<T, TScore> scoreFunc = null, int startIndex = 0, int count = -1) where TScore : IComparable<TScore>
    {
        if (startIndex < 0 || startIndex >= this.Body.Count || count == 0) return (new(), default, default);
        if (count < 0) count = this.Body.Count - startIndex;
        if (scoreFunc == null)
        {
            scoreFunc = item => (TScore)(object)item;
        }
        TScore minScore = scoreFunc(this.Body[startIndex]);
        List<int> indices = [startIndex];
        List<T> minItems = new();
        for (int i = startIndex; i < count; i++)
        {
            TScore score = scoreFunc(this.Body[i]);
            int compareResult = score.CompareTo(minScore);
            if (compareResult < 0)
            {
                minScore = score;
                minItems = [this.Body[i]];
                indices = [i];
            }
            else if (compareResult == 0)
            {
                minItems.Add(this.Body[i]);
                indices.Add(i);
            }
        }
        return (indices, minItems, minScore);
    }


    /// <summary>
    /// split a list into list of sub lists by pattern and offset relative to pattern.  Invalid split positions are skipped.
    /// </summary>
    public (List<List<T>> SubLists, List<int> SplitIndexes) SplitByPatternNoOverlap<TPattern>(IList<TPattern> patterns, Func<T, TPattern, bool> matchPattern,  int splitOffset)
    {
        if (patterns == null || patterns.Count == 0)
            throw new ArgumentException("Pattern must not be empty.");

        int patternLength = patterns.Count;
        var splitIndexes = new List<int>();

        // First pass: find valid split points
        for (int i = 0; i <= this.Body.Count - patternLength; i++)
        {
            bool isMatch = true;
            for (int j = 0; j < patternLength; j++)
            {
                if (!matchPattern(this.Body[i + j], patterns[j]))
                {
                    isMatch = false;
                    break;
                }
            }

            if (isMatch)
            {
                int splitIndex = i + splitOffset;
                if (splitIndex >= 0 && splitIndex <= this.Body.Count)
                {
                    splitIndexes.Add(splitIndex);
                    i += patternLength - 1; // skip over matched pattern to prevent overlapping
                }
            }
        }

        // Second pass: split the source list
        var result = new List<List<T>>();
        int start = 0;
        foreach (int splitIndex in splitIndexes)
        {
            result.Add(this.Body.GetRange(start, splitIndex - start));
            start = splitIndex;
        }

        if (start < this.Body.Count)
            result.Add(this.Body.GetRange(start, this.Body.Count - start));

        return (result, splitIndexes);
    }

    public List<int> FindMatchIndexes<TPattern>(IList<TPattern> patterns, Func<T, TPattern, bool> matchPattern)
    {
        if (patterns == null || patterns.Count == 0)
            throw new ArgumentException("Pattern must not be empty.", nameof(patterns));

        var result = new List<int>();
        int patternLength = patterns.Count;

        for (int i = 0; i <= this.Body.Count - patternLength; i++)
        {
            bool isMatch = true;
            for (int j = 0; j < patternLength; j++)
            {
                if (!matchPattern(this.Body[i+j], patterns[j]))
                {
                    isMatch = false;
                    break;
                }
            }

            if (isMatch)
            {
                result.Add(i);
                // Allow overlapping: don't skip ahead
            }
        }

        return result;
    }
    public int FindMatchIndex<TPattern>(IList<TPattern> patterns, Func<T, TPattern, bool> matchPatten,  int startIndex = 0, int count = -1)
    {
        if (patterns == null || patterns.Count == 0)
            throw new ArgumentException("Pattern must not be empty.", nameof(patterns));
        if (matchPatten == null) throw new ArgumentNullException(nameof(matchPatten));
        if (startIndex < 0 || startIndex > this.Body.Count)
            throw new ArgumentOutOfRangeException(nameof(startIndex));

        int available = this.Body.Count - startIndex;
        int maxCount = count < 0 || count > available ? available : count;
        int patternLength = patterns.Count;

        if (maxCount < patternLength)
            return -1; // Not enough room for a match

        int end = startIndex + maxCount - patternLength + 1;

        for (int i = startIndex; i < end; i++)
        {
            bool isMatch = true;
            for (int j = 0; j < patternLength; j++)
            {
                if (!matchPatten(this.Body[i+j], patterns[j]))
                {
                    isMatch = false;
                    break;
                }
            }

            if (isMatch)
                return i;
        }

        return -1; // No match
    }
    public bool IsMatchAt<TPattern>(IList<TPattern> patterns, Func<T, TPattern, bool> matchPattern,  int pos)
    {
        if (patterns == null || patterns.Count == 0)
            throw new ArgumentException("Pattern must not be empty.", nameof(patterns));
        if (matchPattern == null) throw new ArgumentNullException(nameof(matchPattern));
        if (pos < 0 || pos + patterns.Count > this.Body.Count)
            return false; // Out of bounds or not enough items

        for (int i = 0; i < patterns.Count; i++)
        {
            if (!matchPattern(this.Body[pos+i], patterns[i]))
            {
                return false;
            }
        }

        return true;
    }
}

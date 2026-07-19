using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace AutoWin.Statises;
[Serializable]
public class Topper<T, Tscore> where Tscore : IComparable<Tscore>
{
    public int NumOfTops;
    public Func<T, Tscore> ScoreFunc;

    class ScoreHighToLowComparer : IComparer<(Tscore score, T item)>
    {
        int IComparer<(Tscore score, T item)>.Compare((Tscore score, T item) x, (Tscore score, T item) y) => -x.score.CompareTo(y.score);
        public static ScoreHighToLowComparer Instance = new ScoreHighToLowComparer();
    }

    protected List<(Tscore score, T item)> scoreKeepers = new();

    public List<T> Tops => scoreKeepers.ConvertAll(sk => sk.item);
    public Topper(int numOfTops, Func<T, Tscore> scoreFunc)
    {
        this.NumOfTops = numOfTops;
        ScoreFunc = scoreFunc;
    }
    public void AddTops(IEnumerable<T> list)
    {
        foreach (T item in list)
        {
            scoreKeepers.Add((this.ScoreFunc(item), item));
        }
        this.scoreKeepers.Sort(ScoreHighToLowComparer.Instance);
        if (this.scoreKeepers.Count > this.NumOfTops) this.scoreKeepers = this.scoreKeepers.GetRange(0, this.NumOfTops);
    }
    public void AddTop(T item)
    {
        Tscore score = ScoreFunc(item);
        (Tscore score, T item) scoreKeeper = (score, item);
        int index = this.scoreKeepers.BinarySearch(scoreKeeper, ScoreHighToLowComparer.Instance);
        if (index < 0) index = -index - 1;
        this.scoreKeepers.Insert(index, scoreKeeper);
        if (this.scoreKeepers.Count > this.NumOfTops) this.scoreKeepers.RemoveAt(this.scoreKeepers.Count - 1);
    }

}

[Serializable]
public static class Top
{
    //public static Topper<T, Tscore> GetTopper<T, Tscore>(IEnumerable<T> items, Func<T, Tscore> scoreFunc, int numOfTops) where Tscore : IComparable<Tscore>
    //{
    //    Topper<T, Tscore> top1 = new(numOfTops, scoreFunc);
    //    top1.AddTops(items);
    //    return top1;
    //}

    public static List<T> GetTops<T, Tscore>(IEnumerable<T> items, Func<T, Tscore> scoreFunc, int numOfTops) where Tscore : IComparable<Tscore>
    {
        Topper<T, Tscore> top1 = new(numOfTops, scoreFunc);
        top1.AddTops(items);
        return top1.Tops;
    }
    public static Dictionary<TCategory, List<T>> GetCategorizedTops<T, Tscore, TCategory>(IEnumerable<T> items, Func<T, Tscore> scoreFunc, Func<T, TCategory> categoryFunc, int numOfTops) where Tscore : IComparable<Tscore>
    {
        Dictionary<TCategory, Topper<T, Tscore>> toppersByCategory = new();
        foreach (var item in items)
        {
            TCategory category = categoryFunc(item);
            if (!toppersByCategory.TryGetValue(category, out Topper<T, Tscore> topper))
            {
                topper = new Topper<T, Tscore>(numOfTops, scoreFunc);
                toppersByCategory.Add(category, topper);
            }
            topper.AddTop(item);
        }
        Dictionary<TCategory, List<T>> categorizedTops = new();
        List<T> tops = new();
        foreach (var kv in toppersByCategory)
        {
            categorizedTops.Add(kv.Key, kv.Value.Tops);
        }
        return categorizedTops;
    }

    public static T GetMaxItem<T, Tscore>(IEnumerable<T> items, Func<T, Tscore> scoreFunc) where Tscore : IComparable<Tscore>
    {
        Tscore maxScore = default;
        T max = default;
        bool isFirst = true;
        foreach (var item in items)
        {
            Tscore score = scoreFunc(item);
            if (isFirst)
            {
                max = item;
                maxScore = score;
                isFirst = false;
            }
            else if (score.CompareTo(maxScore) > 0)
            {
                max = item;
                maxScore = score;
            }
        }
        return max;
    }
    public static Dictionary<TCategory, T> GetCategorizedMaxItems<T, Tscore, TCategory>(IEnumerable<T> items, Func<T, Tscore> scoreFunc, Func<T, TCategory> categoryFunc) where T : class where Tscore : IComparable<Tscore>
    {
        var topped = GetCategorizedTops(items, scoreFunc, categoryFunc, 1);
        Dictionary<TCategory, T> categorized = new();
        foreach (var kv in topped)
        {
            categorized.Add(kv.Key, kv.Value[0]);
        }
        return categorized;
    }


}
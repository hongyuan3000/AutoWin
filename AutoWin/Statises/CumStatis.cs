using System;
using System.Collections.Generic;

namespace AutoWin.Statises;

[Serializable]
public class CumStatis : ICum<Statis>, IDeepClonable<CumStatis>
{
    public Statis Current { get; set; } = new();
    public Statis Last { get; set; } = new();
    public Statis CumPast { get; set; } = new();
    public double Weight { get; set; }

    public double Diff => this.Last.Average - this.CumPast.Average;

    public void PushToCum(double decay)
    {
        this.Weight *= 1.0 - decay;
        this.CumPast = this.Projection;
        this.Weight += this.Current.Count;
        this.Last = this.Current;
        this.Current = new Statis();
    }

    public Statis Projection
    {
        get
        {
            Statis statis = new();
            if (this.Weight == 0)
            {
                statis.Count = this.Current.Count;
                statis.Sum = this.Current.Sum;
                statis.Sum2 = this.Current.Sum2;
                statis.Min = this.Current.Min;
                statis.Max = this.Current.Max;
            }
            else
            {
                statis.Count = (this.CumPast.Count * this.Weight + this.Current.Count * this.Current.Count) / (this.Weight + this.Current.Count);
                statis.Sum = (this.CumPast.Sum * this.Weight + this.Current.Sum * this.Current.Count) / (this.Weight + this.Current.Count);
                statis.Sum2 = (this.CumPast.Sum2 * this.Weight + this.Current.Sum2 * this.Current.Count) / (this.Weight + this.Current.Count);
                statis.Min = (this.CumPast.Min * this.Weight + this.Current.Min * this.Current.Count) / (this.Weight + this.Current.Count);
                statis.Max = (this.CumPast.Max * this.Weight + this.Current.Max * this.Current.Count) / (this.Weight + this.Current.Count);
            }
            return statis;
        }
    }

    public override string ToString() => new CumRecord("Average", this.CumPast.Average, this.Last.Average).ToString();

    public CumStatis DeepClone()
    {
        return new()
        {
            CumPast = this.CumPast.DeepClone(),
            Last = this.Last.DeepClone(),
            Current = this.Current.DeepClone(),
            Weight = this.Weight
        }; 
    }

    public List<CumRecord> Records
    {
        get
        {
            List<CumRecord> list1 =
            [
                new("Count", this.CumPast.Count, this.Last.Count),
                new("Average", this.CumPast.Average, this.Last.Average),
                new("Min", this.CumPast.Min, this.Last.Min),
                new("Max", this.CumPast.Max, this.Last.Max),
                new("Sum", this.CumPast.Sum, this.Last.Sum),
                new("Sum2", this.CumPast.Sum2, this.Last.Sum2),
                new("StdDev", this.CumPast.StdDev, this.Last.StdDev),
            ];
            return list1;
        }
    }
    public static CumStatis operator + (CumStatis a, CumStatis b)
    {
        return new CumStatis()
        {
            Current = a.Current + b.Current,
            Last = a.Last + b.Last,
            CumPast = a.CumPast + b.CumPast,
            Weight = a.Weight + b.Weight
        };
    }
}

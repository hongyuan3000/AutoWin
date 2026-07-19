using AutoWin.ExtensionMethods;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Policy;
using System.Windows.Forms;

namespace AutoWin.Statises;

[Serializable]
public class CumHisto : ICum<SortedList<string, double>>, IDeepClonable<CumHisto>
{
    public SortedList<string, double> Current { get; set; } = new();
    public SortedList<string, double> Last { get; set; } = new();
    public SortedList<string, double> CumPast { get; set; } = new();
    public double Weight { get; set; }

    public int NewHisto => this.Last.Keys.Count(k => !this.CumPast.ContainsKey(k));
    public int MissedHisto => this.CumPast.Keys.Count(k => !this.Last.ContainsKey(k));

    public void Add(string name, double value)
    {
        this.Current.AddToTotal(name, value);
    }

    public SortedList<string, double> Projection
    {
        get
        {
            SortedList<string, double> list1 = new();
            foreach (var kv in this.CumPast)
            {
                if (!this.Current.TryGetValue(kv.Key, out double currentValue)) currentValue = 0;
                list1.Add(kv.Key, (kv.Value * this.Weight + currentValue) / (this.Weight + 1.0));
            }
            foreach (var kv in this.Current)
            {
                if (!this.CumPast.ContainsKey(kv.Key)) list1.Add(kv.Key, kv.Value);
            }
            return list1;
        }
    }


    public List<CumRecord> Records
    {
        get
        {
            List<CumRecord> list1 = new();
            double sumPast =0, sumLast =0;
            foreach (var kv in this.CumPast)
            {
                if (!this.Last.TryGetValue(kv.Key, out double lastValue)) lastValue = 0;
                list1.Add(new(kv.Key, kv.Value, lastValue));
                sumPast += kv.Value;
                sumLast += lastValue;
            }
            foreach (var kv in this.Last)
            {
                if (!this.CumPast.ContainsKey(kv.Key))
                {
                    list1.Add(new(kv.Key, 0, kv.Value));
                    sumLast += kv.Value;
                }
            }
            list1.Add(new("SUM", sumPast, sumLast));
            return list1;
        }
    }

    public void PushToCum(double decay)
    {
        this.Weight *= 1.0 - decay;
        this.CumPast = this.Projection;
        this.Last = this.Current;
        this.Current = new();
        this.Weight += 1;
    }
    public override string ToString() => new CumRecord("HistoCount", this.CumPast.Count, this.Last.Count).ToString();

    public CumHisto DeepClone()
    {
        return new()
        {
            Current = new(this.Current),
            Weight = this.Weight,
            CumPast = new(this.CumPast),
            Last = new(this.Last)
        };
    }

    public static CumHisto operator +(CumHisto a, CumHisto b)
    {
        SortedList<string, double> merge(SortedList<string, double> s1, SortedList<string, double> s2)
        {
            SortedList<string, double> slist = new(s1);
            foreach (var kv in s2)
            {
                slist.AddToTotal(kv.Key, kv.Value);
            }
            return slist;
        }
        return new()
        {
            CumPast = merge(a.CumPast, b.CumPast),
            Current = merge(a.Current, b.Current),
            Last = merge(a.Last, b.Last),
            Weight = a.Weight + b.Weight

        };
    }

}

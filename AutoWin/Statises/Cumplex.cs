using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace AutoWin.Statises;

[Serializable]
public class Cumplex : IDeepClonable<Cumplex>
{
    public SortedList<string, CumCounter> Counters = new();
    public SortedList<string, CumStatis> Statises = new();
    public SortedList<string, CumHisto> Histos = new();
    public void AddToCounter(string counterName, double data)
    {
        if (!this.Counters.TryGetValue(counterName, out CumCounter cc))
        {
            cc = new();
            this.Counters.Add(counterName, cc);
        }
        cc.Current += data;
    }
    public void AddToStatis(string statisName, double data)
    {
        if (!this.Statises.TryGetValue(statisName, out CumStatis cs))
        {
            cs = new();
            this.Statises.Add(statisName, cs);
        }
        cs.Current.Add(data);
    }
    public void AddToStatis(string statisName, double[] data)
    {
        if (!this.Statises.TryGetValue(statisName, out CumStatis cs))
        {
            cs = new();
            this.Statises.Add(statisName, cs);
        }
        cs.Current.AddDataSet(data);
    }
    public void AddToStatis(string statisName, Statis statis)
    {
        if (!this.Statises.TryGetValue(statisName, out CumStatis cs))
        {
            cs = new();
            this.Statises.Add(statisName, cs);
        }
        cs.Current+=statis;
    }

    public void AddToHisto(string histoName, string dataCategory, double data)
    {
        if (!this.Histos.TryGetValue(histoName, out CumHisto ch))
        {
            ch = new();
            this.Histos.Add(histoName, ch);
        }
        ch.Add(dataCategory, data);
    }
    public void PushToCum(double decay)
    {
        foreach (var cumCounter in this.Counters.Values)
        {
            cumCounter.PushToCum(decay);
        }
        foreach (var cumStatis in this.Statises.Values)
        {
            cumStatis.PushToCum(decay);
        }
        foreach (var cumHisto in this.Histos.Values)
        {
            cumHisto.PushToCum(decay);
        }
    }
    public static Cumplex operator + (Cumplex a, Cumplex b)
    {
        Cumplex c = a.DeepClone();
        foreach (var kv in b.Counters)
        {
            if (c.Counters.ContainsKey(kv.Key))
            {
                c.Counters[kv.Key] += kv.Value;
            }
            else
            {
                c.Counters.Add(kv.Key, kv.Value.DeepClone()); 
            }
        }
        foreach (var kv in b.Statises)
        {
            if (c.Statises.ContainsKey(kv.Key))
            {
                c.Statises[kv.Key] += kv.Value;
            }
            else
            {
                c.Statises.Add(kv.Key, kv.Value.DeepClone());
            }
        }
        foreach(var kv in b.Histos)
        {
            if (c.Histos.ContainsKey(kv.Key))
            {
                c.Histos[kv.Key] += kv.Value;
            }
            else
            {
                c.Histos.Add(kv.Key, kv.Value.DeepClone());
            }
        }
        return c;
    }
    public override string ToString()
    {
        return $"{this.GetType().Name}({this.Counters.Count},{this.Statises.Count},{this.Histos.Count})";
    }

    public Cumplex DeepClone()
    {
        Cumplex clone = new Cumplex();
        foreach (var kv in this.Counters)
        {
            clone.Counters.Add(kv.Key, kv.Value.DeepClone());
        }
        foreach(var kv in this.Statises)
        {
            clone.Statises.Add(kv.Key, kv.Value.DeepClone());
        }
        foreach (var kv in this.Histos)
        {
            clone.Histos.Add(kv.Key, kv.Value.DeepClone());
        }
        return clone;
    }
}

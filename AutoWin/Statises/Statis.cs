using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace AutoWin.Statises;
[Serializable]
public class Statis : IDeepClonable<Statis>
{
    public double Count;
    public double Sum;
    public double Sum2;
    public double Max = double.NaN;
    public double Min = double.NaN;

    public Statis()
    {

    }

    public Statis(double[] dataSet)
    {
        AddDataSet(dataSet);
    }

    public Statis(IEnumerable objs, Func<object, double> getValue)
    {
        AddDataSet(objs, getValue);
    }

    public void AddDataSet(double[] dataSet)
    {
        foreach (var data1 in dataSet)
            Add(data1);
    }

    public void AddDataSet(IEnumerable objs, Func<object, double> getValue)
    {
        foreach (var obj1 in objs)
            Add(getValue(obj1));
    }

    public double Average
    {
        get
        {
            if (this.Count == 0d)
                return 0d;
            return this.Sum / this.Count;
        }
    }
    public double StdDev
    {
        get
        {
            if (this.Count == 0d)
                return 0d;
            return Math.Sqrt(this.Sum2 / this.Count - Math.Pow(this.Sum / this.Count, 2d));
        }
    }

    public void Add(double data)
    {
        if (this.Count == 0d)
        {
            this.Min = data;
            this.Max = data;
        }
        else
        {
            if (data < this.Min)
                this.Min = data;
            if (data > this.Max)
                this.Max = data;
        }
        this.Count += 1d;
        this.Sum += data;
        this.Sum2 += data * data;
    }
    public void Clear()
    {
        this.Count = 0d;
        this.Sum = 0d;
        this.Sum2 = 0d;
        this.Max = double.NaN;
        this.Min = double.NaN;
    }
    public string StatisStr
    {
        get
        {
            return "min=" + this.Min + ", max=" + this.Max + ", sum=" + this.Sum + ", count=" + this.Count + ", avg=" + this.Average + ", stdDev=" + this.StdDev;
        }
    }

    public static Statis operator + (Statis a, Statis b)
    {
        Statis c = new()
        {
            Count = a.Count + b.Count,
            Sum = a.Sum + b.Sum,
            Sum2 = a.Sum2 + b.Sum2,
        };
        if (double.IsNaN(a.Min))
            c.Min = b.Min;
        else if (double.IsNaN(b.Min))
            c.Min = a.Min;
        else 
            c.Min=Math.Min(a.Min, b.Min);
        if (double.IsNaN(a.Max))
            c.Max = b.Max;
        else if (double.IsNaN(b.Max))
            c.Max = a.Max;
        else
            c.Max=Math.Max(a.Max, b.Max);
        return c;
    }

    //public string Header
    //{
    //    get
    //    {
    //        string item = this.Name.PadLeft(30);
    //        if (item.Length > 30)
    //            item = item.Substring(0, 30);
    //        return item + " min".PadLeft(10) + "max".PadLeft(10) + "count".PadLeft(10) + "average".PadLeft(10) + "stdDev".PadLeft(10);
    //    }
    //}
    //public string Content
    //{
    //    get
    //    {
    //        string item = this.Name.PadLeft(30);
    //        if (item.Length > 30)
    //            item = item.Substring(0, 30);
    //        return item + " " + this.Min.ToString("G4").PadLeft(10) + this.Max.ToString("G4").PadLeft(10) + this.Count.ToString("G4").PadLeft(10) + this.Average.ToString("G4").PadLeft(10) + this.StdDev.ToString("G4").PadLeft(10);
    //    }
    //}
    public override string ToString()
    {
        return "Statis(" + this.StatisStr + ")";
    }

    public Statis DeepClone()
    {
        return new()
        {
            Min = this.Min,
            Max = this.Max,
            Sum = this.Sum,
            Sum2 = this.Sum2,
            Count = this.Count
        };
    }
}


using System;
using System.Collections.Generic;

namespace AutoWin.Statises;

[Serializable]
public class CumCounter : ICum<double>, IDeepClonable<CumCounter>
{
    public double Current;
    public double Last;
    public double CumPast;
    public double Weight;
    public double Diff => this.Last - this.CumPast;

    double ICum<double>.Current { get => this.Current; set => this.Current=value; }
    double ICum<double>.Last { get => this.Last; set => this.Last = value; }
    double ICum<double>.CumPast { get => this.CumPast; set => this.CumPast =value; }
    double ICum.Weight { get => this.Weight; set => this.Weight=value; }

    public double Projection => (this.CumPast * this.Weight + this.Current) / (this.Weight + 1);

    double ICum<double>.Projection => this.Projection;

    public void PushToCum(double decay)
    {
        this.Weight *= 1.0 - decay;
        this.CumPast = this.Projection ;
        this.Last = this.Current;
        this.Current = 0;
        this.Weight += 1;
    }
    public override string ToString() => new CumRecord("Counter", this.CumPast, this.Last).ToString();

    void ICum.PushToCum(double decay)=>this.PushToCum(decay);

    public CumCounter DeepClone()
    {
        return new()
        {
            Current = this.Current,
            Last = this.Last,
            Weight = this.Weight,
            CumPast = this.CumPast
        };
    }

    public List<CumRecord> Records => [new("Counter", this.CumPast, this.Last)];
    public static CumCounter operator + (CumCounter a, CumCounter b)
    {
        return new CumCounter()
        {
            Current = a.Current + b.Current,
            Weight = a.Weight + b.Weight,
            Last = a.Last + b.Last,
            CumPast = a.CumPast + b.CumPast
        };
    }
}

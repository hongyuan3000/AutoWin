using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace AutoWin.Statises;

[Serializable]
public class CumRecord
{
    public string Name;
    public double CumPast;
    //public double Current;
    public double Last;
    public double Diff=>this.Last - this.CumPast;
    public override string ToString()
    {
        return $"{Name}: {this.Last.ToString("G4")}, cum={this.CumPast.ToString("G4")}";
        //double diff = this.Last - this.CumPast;
        //if (Math.Abs(diff) < this.CumPast * 1e-14) diff = 0;
        //string addedPlus = !(diff < 0) ? "+" : "";
        //return $"{Name}: {this.Last.ToString("G4")}, {this.CumPast.ToString("G4")}{addedPlus}{diff.ToString("G4")}";
    }

    public CumRecord(string name, double cumPast, double last)
    {
        this.Name = name;
        this.CumPast = cumPast;
        this.Last = last;
    }
}

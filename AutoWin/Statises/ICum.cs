using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Windows.Interop;

namespace AutoWin.Statises;

public interface ICum
{
    double Weight { get; set; }
    void PushToCum(double decay);
    List<CumRecord>Records { get; }
}

public interface ICum<T> : ICum
{
    T Last { get; set; }
    T Current { get; set; }
    T CumPast { get; set; }
    T Projection { get; }
    
}

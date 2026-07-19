using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace AutoWin.DynType;
public delegate void DataChangedEventHandler(object send, EventArgs eventArgs);
public interface IDataChanged
{
    event DataChangedEventHandler DataChanged;
}



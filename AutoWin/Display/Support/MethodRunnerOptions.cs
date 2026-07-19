using AutoWin.DynType;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace AutoWin.Display;
public class MethodRunnerOptions
{
    public bool ShowResult = true;
    public bool CatchError = true;
    public bool DoEventsIfNotNewThread = true;
    public int MaxParallel = 1;
    public bool UseNewThread = true;
    public DynMethod PreRunHandler = null;
    public DynMethod PostRunHandler = null;
}

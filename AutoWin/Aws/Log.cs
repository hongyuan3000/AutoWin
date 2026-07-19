using Microsoft.VisualBasic.Logging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace AutoWin.Aws;

public class Log
{
    public DateTime LogTime { get; set; } = DateTime.Now;
    public string LogEvent { get; set; }
    public string Category { get; set; }
    public string  Note { get; set; }

    public Log(string logEvent, string category = null, string note = null )
    {
        this.LogEvent = logEvent;
        this.Category = category;
        this.Note = note;
    }
    public override string ToString()
    {
        return $"{this.LogTime}\t{this.LogEvent}\t{this.Category}\t{this.Note}\n";
    }

}

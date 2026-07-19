using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using AutoWin.DynType;

namespace AutoWin;

[Serializable]
public class AppSettings
{
    public static AppSettings Current = new();
    public Display.DisplaySettings DefaultDisplaySettings = new();
    public Folders Folders = new Folders();

[InlineActionDyn]
    public void Save()
    {

    }
[InlineActionDyn]
    public void Load()
    {

    }

}

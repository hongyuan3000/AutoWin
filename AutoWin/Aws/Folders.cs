using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace AutoWin;

public class Folders
{
    public string DataFolder
    {
        get
        {
            if (string.IsNullOrEmpty(Properties.Settings.Default.DataFolder))
            {
                return System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "AutoWin");
            }
            else
            {
                return Properties.Settings.Default.DataFolder;
            }
        }
        set
        {
            Properties.Settings.Default.DataFolder = value;
        }
    }
    public string ScriptFolder { get => System.IO.Path.Combine(DataFolder,"Scripts"); }
    public string SerializationFolder { get => System.IO.Path.Combine(DataFolder, "Serializations"); }

}

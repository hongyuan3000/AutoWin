using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;

namespace AutoWin.Display;

internal class ColumnBindingPathInfo
{
    public string MemberPath;
    public string FullHeaderStr;
    public Type ColumnDataType;
    public string DisplayStr
    {
        get
        {
            int index = this.FullHeaderStr.LastIndexOf(".");
            if (index < 0) return this.FullHeaderStr;
            int counter = (int)this.FullHeaderStr.LongCount(c => c == '.');
            return new string('.', counter) + this.FullHeaderStr[(index + 1)..];
        }
    }
    public string EscapedDisplayStr => this.DisplayStr.Replace("_", "__");
    //{
    //    get
    //    {

    //        int index= this.DisplayStr.IndexOf("_");
    //        if (index<0) return this.DisplayStr;
    //        return this.DisplayStr[..index] + "_" + this.DisplayStr[index..];
    //    }
    //}
    public ColumnBindingPathInfo(string fullHeaderStr, string memberPath, Type columnDataType)
    {
        this.MemberPath = memberPath;
        this.FullHeaderStr = fullHeaderStr;
        this.ColumnDataType = columnDataType;
    }
    public string WpfPath
    {
        get { return $"MemberPathValue[{this.MemberPath}]"; }
    }

}

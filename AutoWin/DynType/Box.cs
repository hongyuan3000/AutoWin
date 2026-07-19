using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace AutoWin.DynType;

public interface IBox
{
    object Data { get; set; }
    Type BoxType { get; }
    Type DataType { get => this.Data?.GetType() ?? this.BoxType; }
}

public class Box<T> : IBox
{
    public T Data;
    object IBox.Data { get => this.Data; set => this.Data = (T)Microsoft.VisualBasic.Conversion.CTypeDynamic(value, typeof(T)); }

    public Type BoxType => typeof(T);
}

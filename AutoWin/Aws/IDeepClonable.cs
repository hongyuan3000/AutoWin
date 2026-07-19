using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace AutoWin;
public interface IDeepClonable
{
    object DeepClone();
}
public interface IDeepClonable<T> : IDeepClonable
{
    new T DeepClone();
    object IDeepClonable.DeepClone() => DeepClone();
}

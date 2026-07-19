using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Data;

namespace AutoWin.Display;

[Serializable]
public class DisplayStringConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value == null) return "[null]";
        if (value is IDictionary)
        {
            return value.GetType().Name + "[" + (value as IDictionary).Count + "]";
        }
        else if (value is IList)
        {
            return value.GetType().Name + "[" + (value as IList).Count + "]";
        }
        else
        {
            return value.ToString();
        }
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
    public static readonly DisplayStringConverter SharedInstance = new DisplayStringConverter();
}

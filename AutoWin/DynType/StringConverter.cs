using System;
using System.Collections;
using System.Linq;
using System.Reflection;

namespace AutoWin.DynType;

[Serializable()]
public class StringConverter
{
    public virtual string GetStr(object obj)
    {
        if (obj == null)
            return "";
        if (typeof(IList).IsAssignableFrom(obj.GetType()))
            return obj.GetType().Name + "[" + ((IList)obj).Count + "]";
        else if (typeof(IDictionary).IsAssignableFrom(obj.GetType()))
            return obj.GetType().Name + "[" + ((IDictionary)obj).Count + "]";
        else
        {
            string str1 = obj.ToString();
            if (str1 == obj.GetType().FullName)
                str1 = "(" + obj.GetType().Name + ")";
            return str1;
        }
    }
    public virtual object ParseStr(string objStr, System.Type targetType)
    {
        if (AW.TryParseAny(targetType, objStr, out object obj)) { return obj; }
        if (targetType == typeof(string))
            return objStr;
        if (targetType.IsEnum)
            return Enum.Parse(targetType, objStr);

        Type[] types = [typeof(string)];
        MethodInfo method = targetType.GetMethod("Parse", BindingFlags.FlattenHierarchy | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static, null, types, null);
        if (method != null)
        {
            return method.Invoke(null, new object[] { objStr });
        }

        throw new InvalidOperationException($"No parser available for type '{targetType.FullName}'.");
        //Type[] types;
        //MethodInfo method;
        //if (targetType.IsEnum)
        //    return Enum.Parse(targetType, objStr);
        //else if (targetType == typeof(string))
        //    return objStr;
        //else
        //{
        //    types = new Type[1];
        //    types[0] = typeof(string);
        //    method = targetType.GetMethod("Parse", BindingFlags.FlattenHierarchy | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static, null, types, null);
        //    if (method == null)
        //        throw new Exception("no parser found");
        //    return method.Invoke(null, new object[] { objStr });
        //}
    }
    public virtual bool IsParsable(System.Type targetType)
    {
        //return true;
        Type[] types;
        MethodInfo method;
        if (targetType.IsEnum)
            return true;
        else if (targetType == typeof(string))
            return true;
        else
        {
            types = new Type[1];
            types[0] = typeof(string);
            method = targetType.GetMethod("Parse", BindingFlags.FlattenHierarchy | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static, null, types, null);
            if (method == null)
                return false;
            else
                return true;
        }
    }
    public static readonly StringConverter Default = new StringConverter();
}

[Serializable]
public class DelegateStringConverter : StringConverter
{
    private Func<object, string> delConvertTo;
    private Func<string, Type, object> delConvertBack;
    public DelegateStringConverter(Func<object, string> dConvertTo, Func<string, Type, object> dConvertBack)
    {
        this.delConvertTo = dConvertTo;
        this.delConvertBack = dConvertBack;
    }
    public override string GetStr(object obj)
    {
        return delConvertTo(obj);
    }
    public override object ParseStr(string objStr, Type targetType)
    {
        return delConvertBack(objStr, targetType);
    }
    public override bool IsParsable(Type targetType)
    {
        return delConvertBack is not null;
    }
}

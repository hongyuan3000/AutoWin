using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text.RegularExpressions;

namespace AutoWin.Display;

public static class MemberPath
{
    public static Type GetMemberPathType(object headValue, Type headType, string memberPath)
    {
        object lastValue = headValue;
        Type lastType = headType;
        string[] memberNames = SplitMemberPath(memberPath);
        for (int i = 0; i < memberNames.Length; i++)
        {
            var result = SelectMemberAndConvertArgs(lastType, memberNames[i], null);
            if (result.Member is null)
            {
                return null;
            }

            switch (result.Member.MemberType)
            {
                case MemberTypes.Field:
                    FieldInfo field = (FieldInfo)result.Member;
                    try
                    {
                        lastValue = field.GetValue(lastValue);
                    }
                    catch
                    {
                        lastValue = null;
                    }

                    lastType = lastValue is null ? field.FieldType : lastValue.GetType();
                    break;
                case MemberTypes.Property:
                    PropertyInfo property = (PropertyInfo)result.Member;
                    try
                    {
                        lastValue = property.GetValue(lastValue, result.ConvertedArgs);
                    }
                    catch
                    {
                        lastValue = null;
                    }

                    lastType = lastValue is null ? property.PropertyType : lastValue.GetType();
                    break;
                case MemberTypes.Method:
                    MethodInfo method = (MethodInfo)result.Member;
                    try
                    {
                        lastValue = method.Invoke(lastValue, result.ConvertedArgs);
                    }
                    catch
                    {
                        lastValue = null;
                    }

                    lastType = lastValue is null ? method.ReturnType : lastValue.GetType();
                    break;
                default:
                    throw new InvalidOperationException("Unsupported member type.");
            }
        }

        return lastType ?? typeof(object);
    }

    public static object GetMemberPathValue(object headValue, Type headType, string memberPath, params object[] args)
    {
        object lastValue = headValue;
        Type lastType = headType;
        string[] memberNames = SplitMemberPath(memberPath);
        for (int i = 0; i < memberNames.Length - 1; i++)
        {
            var result = SelectMemberAndConvertArgs(lastType, memberNames[i], null);
            if (result.Member is null)
            {
                throw new InvalidOperationException("member not found");
            }

            switch (result.Member.MemberType)
            {
                case MemberTypes.Field:
                    FieldInfo field = (FieldInfo)result.Member;
                    lastValue = field.GetValue(lastValue);
                    lastType = lastValue is null ? field.FieldType : lastValue.GetType();
                    break;
                case MemberTypes.Property:
                    PropertyInfo property = (PropertyInfo)result.Member;
                    lastValue = property.GetValue(lastValue, result.ConvertedArgs);
                    lastType = lastValue is null ? property.PropertyType : lastValue.GetType();
                    break;
                case MemberTypes.Method:
                    MethodInfo method = (MethodInfo)result.Member;
                    lastValue = method.Invoke(lastValue, result.ConvertedArgs);
                    lastType = lastValue is null ? method.ReturnType : lastValue.GetType();
                    break;
                default:
                    throw new InvalidOperationException("Unsupported member type.");
            }
        }

        var finalResult = SelectMemberAndConvertArgs(lastType, memberNames[^1], args);
        if (finalResult.Member is null)
        {
            throw new InvalidOperationException("member not found");
        }

        if (lastValue is null && !IsStatic(finalResult.Member))
        {
            return null;
        }

        try
        {
            return finalResult.Member.MemberType switch
            {
                MemberTypes.Field => ((FieldInfo)finalResult.Member).GetValue(lastValue),
                MemberTypes.Method => ((MethodInfo)finalResult.Member).Invoke(lastValue, finalResult.ConvertedArgs),
                MemberTypes.Property => ((PropertyInfo)finalResult.Member).GetValue(lastValue, finalResult.ConvertedArgs),
                _ => throw new InvalidOperationException("Unsupported member type.")
            };
        }
        catch
        {
            return null;
        }
    }

    public static object SetMemberPathValue(object headValue, Type headType, string memberPath, object value, object[] args)
    {
        if (memberPath == "")
        {
            if (value is null)
            {
                return null;
            }

            if (headType is not null && !headType.IsAssignableFrom(value.GetType()))
            {
                value = ConvertValue(value, headType);
            }

            return value;
        }

        object lastValue = headValue;
        Type lastType = headType;
        string[] memberNames = SplitMemberPath(memberPath);
        List<object> objects = [lastValue];
        List<MemberInfo> members = [];

        for (int i = 0; i < memberNames.Length - 1; i++)
        {
            var result = SelectMemberAndConvertArgs(lastType, memberNames[i], null);
            if (result.Member is null)
            {
                throw new InvalidOperationException("member not found");
            }

            switch (result.Member.MemberType)
            {
                case MemberTypes.Field:
                    FieldInfo field = (FieldInfo)result.Member;
                    lastValue = field.GetValue(lastValue);
                    lastType = lastValue is null ? field.FieldType : lastValue.GetType();
                    objects.Add(lastValue);
                    members.Add(result.Member);
                    break;
                case MemberTypes.Property:
                    PropertyInfo property = (PropertyInfo)result.Member;
                    lastValue = property.GetValue(lastValue, result.ConvertedArgs);
                    lastType = lastValue is null ? property.PropertyType : lastValue.GetType();
                    objects.Add(lastValue);
                    members.Add(result.Member);
                    break;
                case MemberTypes.Method:
                    MethodInfo method = (MethodInfo)result.Member;
                    lastValue = method.Invoke(lastValue, result.ConvertedArgs);
                    lastType = lastValue is null ? method.ReturnType : lastValue.GetType();
                    objects.Add(lastValue);
                    members.Add(result.Member);
                    break;
                default:
                    throw new InvalidOperationException("Unsupported member type.");
            }
        }

        var finalResult = SelectMemberAndConvertArgs(lastType, memberNames[^1], args);
        if (finalResult.Member is null)
        {
            throw new InvalidOperationException("member not found");
        }

        members.Add(finalResult.Member);
        object[] setArgs = finalResult.ConvertedArgs;
        for (int i = members.Count - 1; i >= 0; i--)
        {
            switch (members[i].MemberType)
            {
                case MemberTypes.Field:
                    ((FieldInfo)members[i]).SetValue(objects[i], value);
                    value = objects[i];
                    break;
                case MemberTypes.Method:
                    return headValue;
                case MemberTypes.Property:
                    PropertyInfo property = (PropertyInfo)members[i];
                    if (!property.CanWrite)
                    {
                        return headValue;
                    }

                    property.SetValue(objects[i], value, setArgs);
                    value = objects[i];
                    break;
            }

            if (objects[i] is null)
            {
                return headValue;
            }

            setArgs = [];
        }

        return headValue;
    }

    private static (MemberInfo Member, object[] ConvertedArgs) SelectMemberAndConvertArgs(Type objectType, string memberName, object[] args)
    {
        var indexed = ParseIndexedMember(memberName);
        memberName = indexed.MemberName;
        if (indexed.Args is not null)
        {
            if (args is null || args.Length == 0)
            {
                args = indexed.Args;
            }
            else
            {
                throw new InvalidOperationException("Unknown memberPath pattern");
            }
        }

        if (args is null || args.Length == 0)
        {
            FieldInfo field = objectType.GetField(memberName);
            if (field is not null)
            {
                return (field, []);
            }

            PropertyInfo property = objectType.GetProperty(memberName);
            if (property is not null)
            {
                return (property, []);
            }

            MethodInfo method = objectType.GetMethod(memberName, []);
            return method is not null ? (method, []) : (null, null);
        }

        Type[] types = new Type[args.Length];
        for (int i = 0; i < types.Length; i++)
        {
            types[i] = args[i]?.GetType() ?? typeof(object);
        }

        try
        {
            MethodInfo method = objectType.GetMethod(memberName, types);
            if (method is not null)
            {
                return (method, args);
            }
        }
        catch
        {
        }

        try
        {
            PropertyInfo property = objectType.GetProperty(memberName, types);
            if (property is not null)
            {
                return (property, args);
            }
        }
        catch
        {
        }

        foreach (MethodInfo method in Array.FindAll(objectType.GetMethods(), candidate => candidate.Name == memberName))
        {
            object[] convertedArgs = ConvertArgs(method.GetParameters(), args);
            if (convertedArgs is not null)
            {
                return (method, convertedArgs);
            }
        }

        foreach (PropertyInfo property in Array.FindAll(objectType.GetProperties(), candidate => candidate.Name == memberName && candidate.CanRead))
        {
            object[] convertedArgs = ConvertArgs(property.GetIndexParameters(), args);
            if (convertedArgs is not null)
            {
                return (property, convertedArgs);
            }
        }

        return (null, null);
    }

    private static object[] ConvertArgs(ParameterInfo[] parameters, object[] args)
    {
        bool lastParameterIsParamArray = parameters.Length > 0
            && parameters[^1].GetCustomAttribute<ParamArrayAttribute>() is not null;
        if (!lastParameterIsParamArray)
        {
            if (parameters.Length != args.Length)
            {
                return null;
            }

            object[] converted = new object[args.Length];
            for (int i = 0; i < args.Length; i++)
            {
                if (!TryConvertArg(args[i], parameters[i].ParameterType, out converted[i]))
                {
                    return null;
                }
            }

            return converted;
        }

        if (args.Length < parameters.Length - 1)
        {
            return null;
        }

        object[] convertedWithParams = new object[parameters.Length];
        for (int i = 0; i < parameters.Length - 1; i++)
        {
            if (!TryConvertArg(args[i], parameters[i].ParameterType, out convertedWithParams[i]))
            {
                return null;
            }
        }

        Type elementType = parameters[^1].ParameterType.GetElementType();
        if (elementType is null)
        {
            return null;
        }

        if (args.Length == parameters.Length
            && args[^1]?.GetType().IsArray == true
            && elementType.IsAssignableFrom(args[^1].GetType().GetElementType()))
        {
            convertedWithParams[^1] = args[^1];
            return convertedWithParams;
        }

        Array paramArray = Array.CreateInstance(elementType, args.Length - parameters.Length + 1);
        for (int i = parameters.Length - 1; i < args.Length; i++)
        {
            if (!TryConvertArg(args[i], elementType, out object convertedItem))
            {
                return null;
            }

            paramArray.SetValue(convertedItem, i - parameters.Length + 1);
        }

        convertedWithParams[^1] = paramArray;
        return convertedWithParams;
    }

    private static bool TryConvertArg(object value, Type targetType, out object converted)
    {
        if (value is null || targetType.IsAssignableFrom(value.GetType()))
        {
            converted = value;
            return true;
        }

        try
        {
            converted = ConvertValue(value, targetType);
            return true;
        }
        catch
        {
            converted = null;
            return false;
        }
    }

    private static string[] SplitMemberPath(string memberPath)
    {
        List<string> parts = [];
        foreach (string memberName in (memberPath ?? "").Split('.'))
        {
            Match match = Regex.Match(memberName, "(.*)\\[(.*)\\]$");
            if (match.Success)
            {
                if (match.Groups[1].Value == "Item")
                {
                    parts.Add(memberName);
                }
                else
                {
                    parts.Add(match.Groups[1].Value);
                    parts.Add("Item[" + match.Groups[2].Value + "]");
                }
            }
            else
            {
                parts.Add(memberName);
            }
        }

        return parts.ToArray();
    }

    private static (string MemberName, object[] Args) ParseIndexedMember(string indexedMemberName)
    {
        Match match = Regex.Match(indexedMemberName, "(.*)\\[(.*)\\]$");
        if (!match.Success)
        {
            return (indexedMemberName, null);
        }

        List<object> args = [];
        foreach (string item in match.Groups[2].Value.Split(','))
        {
            args.Add(item);
        }

        return (match.Groups[1].Value, args.ToArray());
    }

    private static bool IsStatic(MemberInfo member)
    {
        return member switch
        {
            FieldInfo field => field.IsStatic,
            PropertyInfo property => property.GetAccessors(true)[0].IsStatic,
            MethodInfo method => method.IsStatic,
            _ => false
        };
    }

    private static object ConvertValue(object value, Type targetType)
    {
        return Microsoft.VisualBasic.Conversion.CTypeDynamic(value, targetType);
    }
}

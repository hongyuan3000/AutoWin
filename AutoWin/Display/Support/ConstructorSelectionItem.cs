using System;
using System.Globalization;
using System.Linq;
using System.Reflection;
using AutoWin.DynType;

namespace AutoWin.Display;

[Serializable]
[DisplayTypeDyn]
public class ConstructorSelectionItem
{
    public ConstructorSelectionItem(ConstructorInfo constructor)
    {
        this.Constructor = constructor ?? throw new ArgumentNullException(nameof(constructor));
    }

    [DisplayMemberDyn(DisplayOrder = 0)]
    public string Signature => BuildSignature(this.Constructor);

    [DisplayMemberDyn(DisplayOrder = 1)]
    public int ParameterCount => this.Constructor.GetParameters().Length;

    [DisplayMemberDyn(DisplayOrder = 2)]
    public string Parameters => string.Join(", ", this.Constructor.GetParameters().Select(FormatParameter));

    [DisplayMemberDyn(NotDisplayed = true)]
    public ConstructorInfo Constructor { get; }

    public override string ToString()
    {
        return this.Signature;
    }

    private static string BuildSignature(ConstructorInfo constructor)
    {
        string typeName = constructor.DeclaringType?.Name ?? constructor.Name;
        return typeName + "(" + string.Join(", ", constructor.GetParameters().Select(FormatParameter)) + ")";
    }

    private static string FormatParameter(ParameterInfo parameter)
    {
        string typeName = GetTypeDisplayName(parameter.ParameterType);
        string defaultText = parameter.HasDefaultValue ? " = " + FormatDefaultValue(parameter.DefaultValue) : "";
        return typeName + " " + parameter.Name + defaultText;
    }

    private static string GetTypeDisplayName(Type type)
    {
        if (type.IsGenericType)
        {
            string name = type.Name;
            int tickIndex = name.IndexOf('`');
            if (tickIndex >= 0) name = name[..tickIndex];
            return name + "<" + string.Join(", ", type.GetGenericArguments().Select(GetTypeDisplayName)) + ">";
        }

        if (type.IsArray)
        {
            return GetTypeDisplayName(type.GetElementType()) + "[]";
        }

        return type.Name;
    }

    private static string FormatDefaultValue(object value)
    {
        if (value is null) return "null";
        if (value is string s) return "\"" + s + "\"";
        if (value is char c) return "'" + c + "'";
        if (value is bool b) return b ? "true" : "false";
        return Convert.ToString(value, CultureInfo.InvariantCulture);
    }
}

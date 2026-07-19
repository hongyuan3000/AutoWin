using System;
using System.Reflection;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Collections;
using AutoWin.ExtensionMethods;
using System.Windows.Forms.VisualStyles;

namespace AutoWin.DynType;

[Serializable()]
public abstract class DynProperty : DynMember
{
    public DynProperty()
    {

    }
    public DynProperty(DynClass myClass, Type returnType, (string, Type)[] @params) : base(myClass, returnType, @params)
    {
    }

    public bool canRead = true;
    public bool canWrite = true;
    public abstract object GetValue(DynHost host, params object[] args);
    public abstract void SetValue(DynHost host, object value, params object[] args);
    public List<DynMethod> InLineMethods = new();
}

[Serializable]
public class AttachedValueDynProperty : DynProperty
{
    private string m_name;
    private object m_value;
    public AttachedValueDynProperty(string name, object value, Type typeOfValue=null): base(DynClass.GetClass(typeof(object) ), typeOfValue ?? value.GetType(), null)   {
        this.m_name = name;
        this.m_value = value;
    }

    public override string Name => this.m_name;

    public override object GetValue(DynHost host, params object[] args)
    {
        return this.m_value;
    }

    public override void SetValue(DynHost host, object value, params object[] args)
    {
        this.m_value=value;
    }
}


/// <summary>
/// do nothing except display a name
/// </summary>
[Serializable()]
public class NameDynProperty : DynProperty
{
    public NameDynProperty(string name, Type returnType = null) : base(DynClass.GetClass(typeof(object)), returnType ?? typeof(object), null)
    {
        this.Name = name;
    }

    public override string Name { get; }

    public override object GetValue(DynHost host, params object[] args)
    {
        return host.Data;
    }
    public override void SetValue(DynHost host, object value, params object[] args)
    {
        host.Data = value;
    }
}

[Serializable()]
public class RenamedDynProperty : DynProperty
{
    private readonly DynProperty innerProperty;

    public RenamedDynProperty(string name, DynProperty innerProperty)
    {
        this.Name = name;
        this.innerProperty = innerProperty;
        this.MyClass = innerProperty.MyClass;
        this.ReturnType = innerProperty.ReturnType;
        this.Params = innerProperty.Params;
        this.canRead = innerProperty.canRead;
        this.canWrite = innerProperty.canWrite;
        this.IsStatic = innerProperty.IsStatic;
        this.Attributes = innerProperty.Attributes;
        this.ArgDefaultValues = innerProperty.ArgDefaultValues;
        this.ParamAttributes = innerProperty.ParamAttributes;
        this.InLineMethods = innerProperty.InLineMethods;
    }

    public override string Name { get; }

    public override object GetValue(DynHost host, params object[] args)
    {
        return this.innerProperty.GetValue(host, args);
    }

    public override void SetValue(DynHost host, object value, params object[] args)
    {
        this.innerProperty.SetValue(host, value, args);
    }
}


[Serializable()]
public class ListItemDynProperty : DynProperty
{
    public ListItemDynProperty(Type listType, Type itemType) : base(DynClass.GetClass(listType), itemType, null)
    {
        this.Params = new (string, Type)[] { ("Index", typeof(int)) };
    }

    public override string Name => "ListItem";

    public override object GetValue(DynHost host, params object[] args)
    {
        int index = (int)args[0];
        return ((System.Collections.IList)host.Data)[index];
    }

    public override void SetValue(DynHost host, object value, params object[] args)
    {
        int index = (int)args[0];
        ((System.Collections.IList)host.Data)[index] = value;
    }
}

[Serializable()]
public class DictItemDynProperty : DynProperty
{
    public override string Name => "DictItem";

    public DictItemDynProperty(Type dictType, Type keyType = null, Type valueType = null)
    {
        keyType ??= dictType.GetGenericArguments()[0];
        valueType ??= dictType.GetGenericArguments()[1];
        this.MyClass = DynClass.GetClass(dictType);
        this.Params = new (string, Type)[] { ("Key", keyType) };
        this.ReturnType = valueType;
    }
    public override object GetValue(DynHost host, params object[] args)
    {
        IDictionary hostData = (IDictionary)host.Data;
        object key = args[0];
        return hostData[key];
    }

    public override void SetValue(DynHost host, object value, params object[] args)
    {
        IDictionary hostData = (IDictionary)host.Data;
        object key = args[0];
        hostData[key] = value;
    }
}





[Serializable()]
public class SelfDynProperty : DynProperty
{
    public SelfDynProperty(DynClass myClass, Type returnType) : base(myClass, returnType, null)
    {
    }

    public override string Name => "self";

    public override object GetValue(DynHost host, params object[] args)
    {
        return host.Data;
    }
    public override void SetValue(DynHost host, object value, params object[] args)
    {
        host.Data = value;
    }
}


[Serializable()]
public class FieldWrapperDynProperty : DynProperty
{
    protected FieldInfo fInfo;
    public FieldWrapperDynProperty(DynClass myClass, FieldInfo fInfo) : base(myClass, fInfo.FieldType, null)
    {
        this.fInfo = fInfo;
        if (fInfo.IsInitOnly || fInfo.IsLiteral)
            this.canWrite = false;
        if (fInfo.IsStatic)
            this.IsStatic = true;
        List<DynAttribute> attrs = new List<DynAttribute>();
        foreach(Attribute attr in this.fInfo.GetCustomAttributes(false))
        {
            if (attr is DynAttribute da)
            {
                attrs.Add(da);
            }
        }
        this.Attributes =attrs.ToArray();
    }

    public override string Name => fInfo.Name;

    public override object GetValue(DynHost host, params object[] args)
    {
        return fInfo.GetValue(host.m_data);
    }
    public override void SetValue(DynHost host, object value, params object[] args)
    {
        if (host.DataType.IsValueType)
        {
            ValueType vt = (ValueType)host.m_data;
            var fInfo1 = vt.GetType().GetField(fInfo.Name);
            fInfo1.SetValue(vt, value);
            //host.m_data = vt;
        }
        else
            fInfo.SetValue(host.m_data, value);
    }
    
}

[Serializable()]
public class PropertyWrapperDynProperty : DynProperty
{
    public readonly PropertyInfo pInfo;
    public PropertyWrapperDynProperty(DynClass myClass, PropertyInfo pInfo) : base(myClass, pInfo.PropertyType, Array.ConvertAll<ParameterInfo, (string, Type)>(pInfo.GetIndexParameters(), param => (param.Name, param.ParameterType)))
    {
        this.pInfo = pInfo;
        MethodInfo method = pInfo.GetGetMethod();
        if (method != null)
        {
            if (method.IsStatic)
                this.IsStatic = method.IsStatic;
        }
        else
        {
            method = pInfo.GetSetMethod();
            if (method.IsStatic)
                this.IsStatic = method.IsStatic;
        }
        this.canRead = pInfo.CanRead;
        this.canWrite = pInfo.CanWrite;
        List<DynAttribute> attrs = new List<DynAttribute>();
        foreach (Attribute attr in this.pInfo.GetCustomAttributes(false))
        {
            if (attr is DynAttribute da)
            {
                attrs.Add(da);
            }
        }
        this.Attributes = attrs.ToArray();

        ParameterInfo[] parameters = method.GetParameters();
        this.ArgDefaultValues = new object[parameters.Length];
        for (int i = 0; i < parameters.Length; i++)
        {
            if (parameters[i].HasDefaultValue)
            {
                this.ArgDefaultValues[i] = parameters[i].DefaultValue;
            }
            foreach (Attribute attr2 in parameters[i].GetCustomAttributes())
            {
                if (attr2 is DynAttribute)
                {
                    this.ParamAttributes.AddToList(parameters[i].Name, (DynAttribute)attr2);
                }
            }
        }

    }

    public override string Name => pInfo.Name;

    public override object GetValue(DynHost host, params object[] args)
    {
        if (!pInfo.CanRead) return null;
        return pInfo.GetValue(host.m_data, args);
    }

    public override void SetValue(DynHost host, object value, params object[] args)
    {
        if (!pInfo.CanWrite) return;
        if (host.DataType.IsValueType)
        {
            ValueType vt = (ValueType)host.m_data;
            PropertyInfo pInfo1 = vt.GetType().GetProperty(pInfo.Name, this.ParamTypes);
            pInfo1.SetValue(vt, value, args);
            //host.m_data = vt;
        }
        else
            pInfo.SetValue(host.m_data, value, args);
    }
}

[Serializable]
public class MemberPathDynProperty : DynProperty
{
    private string m_Name;
    public string MemberPath;
    public MemberPathDynProperty(Type objectType, string memberPath, Type returnType, (string, Type)[] @params = null) : base(DynClass.GetClass(objectType), returnType, @params)
    {
        this.m_Name = memberPath;
        this.MemberPath = memberPath;
        this.canWrite = false;
    }
    public MemberPathDynProperty(string name, Type objectType, string memberPath, Type returnType, (string, Type)[] @params = null) : base(DynClass.GetClass(objectType), returnType, @params)
    {
        this.m_Name = name;
        this.MemberPath = memberPath;
        this.canWrite = false;
    }

    public override string Name => this.m_Name ;

    public override object GetValue(DynHost host, params object[] args)
    {
        return AutoWin.Display.MemberPath.GetMemberPathValue(host, typeof(DynHost), this.MemberPath, args);
    }

    public override void SetValue(DynHost host, object value, params object[] args)
    {
        AutoWin.Display.MemberPath.SetMemberPathValue(host.Data, host.DefType, this.MemberPath, value, args);
    }
}

[Serializable()]
public class DelegateDynProperty : DynProperty
{
    private string m_Name;
    public override string Name => this.m_Name;
    public Func<object[], object> Getter;
    public Action<object[], object> Setter;
    public object[] PropertyArgs;

    public DelegateDynProperty(string name, Func<object[], object> getter, Action<object[], object> setter, object[] propertyArgs, Type propertyType)
    {
        this.MyClass = DynClass.GetClass(typeof(object));
        this.m_Name = name;
        this.Getter = getter;
        this.Setter = setter;
        this.PropertyArgs = propertyArgs;
        this.ReturnType = propertyType;
    }

    public override object GetValue(DynHost host, params object[] args)
    {
        return this.Getter?.Invoke(PropertyArgs);
    }

    public override void SetValue(DynHost host, object value, params object[] args)
    {
        this.Setter?.Invoke(PropertyArgs, value);
    }
}



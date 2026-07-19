using Microsoft.VisualBasic.CompilerServices;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Reflection;
using System.Runtime.Intrinsics.Arm;
using System.Text;
using System.Threading.Tasks;

namespace AutoWin.DynType;

[Serializable]
public abstract class DynClass
{
    //public static Dictionary<string, DynClass> ExtensionProtoTypes = new();
    public static Dictionary<string, DynClass> Classes = new();
    public abstract string Name { get; }
    protected DynProperty[] m_properties;
    public virtual DynProperty[] Properties
    {
        get
        {
            if (this.m_properties is null) GenerateMembers();
            return m_properties;
        }
    }
    protected DynMethod[] m_methods;
    public virtual DynMethod[] Methods
    {
        get
        {
            if (this.m_methods is null) GenerateMembers();
            return m_methods;
        }
    }
    public DynAttribute[] Attributes = Array.Empty<DynAttribute>();
    public readonly SortedList<string, DynProperty> ExtensionProperties = new();
    public readonly SortedList<string, DynMethod> ExtensionMethods = new();
    abstract public void GenerateMembers();
    abstract public Type UnderlyingType { get; }

    private StringConverter m_stringConverter;
    public StringConverter StringConverter
    {
        get
        {
            return m_stringConverter ?? new StringConverter();
        }
        set
        {
            m_stringConverter = value;
        }
    }

    public static DynClass GetClass(Type underlyingType)
    {
        //todo: needs to include extensions from extensionProtoTypes
        string classKey = string.IsNullOrEmpty(underlyingType.FullName) ? underlyingType.Name : underlyingType.FullName;

        lock (DynClass.Classes)
        {
            if (!DynClass.Classes.TryGetValue(classKey, out DynClass class1))
            {
                class1 = new WrapperDynClass(underlyingType);
                Classes.Add(classKey, class1);
            }

            return class1;
        }
    }
}

[Serializable]
public class WrapperDynClass : DynClass
{
    public BindingFlags FieldBinding = BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static;
    public BindingFlags MethodBinding = BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static;
    public BindingFlags PropertyBinding = BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static;

    public Type WrappedType;
    public override string Name => string.IsNullOrEmpty(WrappedType.FullName) ? WrappedType.Name : WrappedType.FullName;

    public override Type UnderlyingType => this.WrappedType;

    public WrapperDynClass(Type wrappedType)
    {
        this.WrappedType = wrappedType;
        List<DynAttribute> list1 = new();
        foreach(Attribute attr1 in wrappedType.GetCustomAttributes())
        {
            if (attr1 is DynAttribute da) { list1.Add(da); }
        }
        this.Attributes = list1.ToArray();
    }

    public override void GenerateMembers()
    {
        //todo: add code to wrap prototype dynMembers
        using IDisposable measure = AutoWin.PerformanceTrace.Measure($"Generate members: {this.Name}");
        List<DynProperty> dps = new();
        List<DynMethod> dms = new();

        FieldInfo[] fInfos = this.UnderlyingType.GetFields(FieldBinding);
        foreach (FieldInfo fInfo in fInfos)
        {
            var dp = new FieldWrapperDynProperty(this, fInfo);
            dp.Attributes = fInfo.GetCustomAttributes<DynAttribute>(true).ToArray();
            dps.Add(dp);
        }
        HashSet<MethodInfo> accessors = new();
        PropertyInfo[] pInfos = this.UnderlyingType.GetProperties(PropertyBinding);
        foreach (PropertyInfo pInfo in pInfos)
        {
            var dp = new PropertyWrapperDynProperty(this, pInfo);
            dp.Attributes = pInfo.GetCustomAttributes<DynAttribute>(true).ToArray();
            foreach (MethodInfo accessor in pInfo.GetAccessors())
            {
                accessors.Add(accessor);
            }
            dps.Add(dp);
        }
        MethodInfo[] methods = this.UnderlyingType.GetMethods(MethodBinding);
        foreach (MethodInfo method in methods)
        {
            if (!accessors.Contains(method))
            //if (!method.Name.StartsWith("get_") && !method.Name.StartsWith("set_"))
            {
                var dm = new MethodWrapperDynMethod(this, method);
                dm.Attributes = method.GetCustomAttributes<DynAttribute>(true).ToArray();
                dms.Add(dm);
            }
        }
        dps.Sort();
        dms.Sort();
        this.m_properties = dps.ToArray();
        this.m_methods = dms.ToArray();
    }
    public override string ToString()
    {
        return "{" + this.GetType().Name + "}" + this.Name;
    }
}


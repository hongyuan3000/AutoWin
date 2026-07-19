using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Runtime.Serialization;
using System.Text;
using System.Threading.Tasks;

namespace AutoWin.DynType;

[Serializable()]
public abstract class DynMember : IComparable<DynMember>
{
    [NonSerialized]
    public DynClass MyClass;
    [NonSerialized]
    public (string ParamName, Type ParamType)[] Params = Array.Empty<(string, Type)>();
    public object[] ArgDefaultValues;
    [NonSerialized]
    public Type ReturnType;
    public DynAttribute[] Attributes = Array.Empty<DynAttribute>();
    public bool IsStatic;
    private string m_classTypeName;
    private string m_returnTypeName;
    private SerializedParam[] m_serializedParams = Array.Empty<SerializedParam>();

    public Type[] ParamTypes => Array.ConvertAll(this.Params, p => p.ParamType);
    public SortedList<string, List<DynAttribute>> ParamAttributes = new();

    public DynMember()
    {

    }
    public DynMember(DynClass myClass, Type returnType, (string, Type)[] @params)
    {
        this.MyClass = myClass;
        this.Params = @params;
        if (this.Params is null) this.Params = Array.Empty<(string, Type)>();
        this.ReturnType = returnType;
    }
    //public DynMember(Type[] paramTypes, Type returnType)
    //{
    //    if (paramTypes == null)
    //        this.ParamTypes = new Type[0];
    //    else
    //        this.ParamTypes = paramTypes;
    //    this.ReturnType = returnType;
    //}

    public abstract string Name { get; }

    public int CompareTo(DynMember other)
    {
        int r;
        int compareType(Type t1, Type t2)
        {
            string n1 = string.IsNullOrEmpty(t1.FullName) ? t1.Name : t1.FullName;
            string n2 = string.IsNullOrEmpty(t2.FullName) ? t2.Name : t2.FullName;
            return n1.CompareTo(n2);
        }
        r = this.MyClass.Name.CompareTo(other.MyClass.Name);
        if (r != 0) return r;
        r = this.Name.CompareTo(other.Name);
        if (r != 0) return r;

        r = this.Params.Length.CompareTo(other.Params.Length);
        if (r != 0) return r;
        for (int i = 0; i < this.Params.Length; i++)
        {
            r = compareType(this.Params[i].ParamType, other.Params[i].ParamType);
            if (r != 0) return r;
        }
        return 0;
    }
    public virtual string signature
    {
        get
        {
            string sig = "{" + this.ReturnType.Name + "}" + this.Name;
            if (this.Params.Length == 0) return sig;
            return sig + "(" + string.Join(",", Array.ConvertAll(this.Params, p => p.ParamType.Name)) + ")";
        }
    }

    public override string ToString()
    {
        return "{" + this.GetType() + "}" + signature;
    }

    //public static int DisplayOrderComparison(DynMember m1, DynMember m2)
    //{
    //    MemberDisplayDynAttribute mda1= m1.Attributes.FirstOrDefault(da=>da is  MemberDisplayDynAttribute) as MemberDisplayDynAttribute;
    //    int order1 = mda1?.DisplayOrder ?? 0;
    //    MemberDisplayDynAttribute mda2 = m2.Attributes.FirstOrDefault(da => da is MemberDisplayDynAttribute) as MemberDisplayDynAttribute;
    //    int order2 = mda2?.DisplayOrder ?? 0;
    //    int r = order1.CompareTo(order2);
    //    if (r != 0) return r;
    //    string name1 = mda1?.DisplayName ?? m1.Name;
    //    string name2= mda2?.DisplayName ?? m2.Name;
    //    return StringComparer.OrdinalIgnoreCase.Compare(name1, name2);
    //}
    public bool IsNotDisplayed()
    {
        DisplayMemberDynAttribute mdp = this.Attributes.FirstOrDefault(dp => dp is DisplayMemberDynAttribute) as DisplayMemberDynAttribute;
        return mdp != null && mdp.NotDisplayed;
    }

    [OnSerializing]
    private void OnSerializing(StreamingContext context)
    {
        Type classType = this.MyClass?.UnderlyingType;
        this.m_classTypeName = classType?.AssemblyQualifiedName;
        this.m_returnTypeName = this.ReturnType?.AssemblyQualifiedName;
        this.m_serializedParams = this.Params?.Select(p => new SerializedParam
        {
            Name = p.ParamName,
            TypeName = p.ParamType?.AssemblyQualifiedName
        }).ToArray() ?? Array.Empty<SerializedParam>();
    }

    [OnDeserialized]
    private void OnDeserialized(StreamingContext context)
    {
        Type classType = GetSerializedType(this.m_classTypeName) ?? typeof(object);
        this.MyClass = DynClass.GetClass(classType);
        this.ReturnType = GetSerializedType(this.m_returnTypeName) ?? typeof(object);
        this.Params = this.m_serializedParams?.Select(p => (p.Name, GetSerializedType(p.TypeName) ?? typeof(object))).ToArray()
            ?? Array.Empty<(string, Type)>();
    }

    private static Type GetSerializedType(string typeName)
    {
        if (string.IsNullOrWhiteSpace(typeName))
        {
            return null;
        }

        return Type.GetType(typeName, throwOnError: false);
    }

    [Serializable]
    private struct SerializedParam
    {
        public string Name;
        public string TypeName;
    }

}

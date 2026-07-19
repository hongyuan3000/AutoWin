using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Security;
using System.Text;
using System.Threading.Tasks;
using AutoWin.ExtensionMethods;
using Microsoft.VisualBasic;

namespace AutoWin.DynType;

[Serializable()]
public abstract class DynMethod : DynMember
{
    public DynMethod()
    {

    }
    public DynMethod(DynClass myClass, Type returnType, (string, Type)[] @params) : base(myClass, returnType, @params)
    {

    }
    public abstract object invoke(DynHost host, params object[] args);
    public override string ToString()
    {
        return "{" + this.GetType() + "}" + this.Name;
    }
    public DynMethod PreRunHandler;
    public DynMethod PostRunHandler;
}

[Serializable()]
public class MethodWrapperDynMethod : DynMethod
{
    public readonly MethodInfo Method;
    public MethodWrapperDynMethod(DynClass myClass, MethodInfo method) : base(myClass, method.ReturnType, Array.ConvertAll<ParameterInfo, (string, Type)>(method.GetParameters(), param => (param.Name, param.ParameterType)))
    {
        this.Method = method;
        if (method.IsStatic)
            this.IsStatic = true;
        ParameterInfo[] parameters = method.GetParameters();
        this.ArgDefaultValues=new object[parameters.Length];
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
        List<DynAttribute> attrs = new List<DynAttribute>();
        foreach (Attribute attr in this.Method.GetCustomAttributes(false))
        {
            if (attr is DynAttribute da)
            {
                attrs.Add(da);
            }
        }
        this.Attributes = attrs.ToArray();
        InvocationHandlerDynAttribute mrh = attrs.FirstOrDefault(a=>a is InvocationHandlerDynAttribute) as InvocationHandlerDynAttribute;
        if (mrh != null)
        {
            string preRunHandlerName = mrh.PreRunHandlerName ?? "PreRunHandler_" + this.Method.Name;
            MethodInfo handlerMethod=this.Method.ReflectedType.GetMethod(preRunHandlerName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
            if (handlerMethod != null)
            {
                this.PreRunHandler = new MethodWrapperDynMethod(myClass, handlerMethod);
            }
            string postRunHandlerName = mrh.PostRunHandlerName ?? "PostRunHandler_" + this.Method.Name;
            handlerMethod = this.Method.ReflectedType.GetMethod(postRunHandlerName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
            if (handlerMethod != null)
            {
                this.PostRunHandler = new MethodWrapperDynMethod(myClass, handlerMethod);
            }
        }
    }

    public override string Name => this.Method.Name;

    public override object invoke(DynHost host, params object[] args)
    {
        return this.Method.Invoke(host.m_data, args);
    }
}

[Serializable()]
public class DelegateDynMethod : DynMethod
{
    private string m_Name;
    public override string Name => this.m_Name;
    public Delegate Del;
    public object[] MethodArgs;

    public DelegateDynMethod(string name, Delegate del, object[] methodArgs)
    {
        this.m_Name = name;
        this.Del = del;
        this.MethodArgs = methodArgs;
    }

    public override object invoke(DynHost host, params object[] args)
    {
        object[] invokeArgs = args is { Length: > 0 } ? args : this.MethodArgs;
        return this.Del.DynamicInvoke(invokeArgs);
    }
}

[Serializable()]
public class ConstructorDynMethod : DynMethod
{
    public readonly ConstructorInfo constructor;
    public ConstructorDynMethod(DynClass myClass, ConstructorInfo constructor) : base(myClass, constructor.DeclaringType, Array.ConvertAll<ParameterInfo, (string, Type)>(constructor.GetParameters(), param => (param.Name, param.ParameterType)))
    {
        this.constructor = constructor;
        this.IsStatic = true;
        ParameterInfo[] parameters = constructor.GetParameters();
        this.ArgDefaultValues = new object[parameters.Length];
        for (int i = 0; i < parameters.Length; i++)
        {
            if (parameters[i].HasDefaultValue)
            {
                this.ArgDefaultValues[i] = parameters[i].DefaultValue;
            }
        }
    }

    public override string Name => this.constructor.DeclaringType.Name;

    public override object invoke(DynHost host, params object[] args)
    {
        return Activator.CreateInstance(this.constructor.ReflectedType, args);
    }

}

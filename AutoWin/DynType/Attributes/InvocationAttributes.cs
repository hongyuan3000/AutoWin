using System;

namespace AutoWin.DynType;

/// <summary>
/// PreRunHandler has signature (string MethodName, object[]args) and is invoked just before the method is run by MethodRunner
/// PostRunHandler has signature (string MethodName, object ReturnValue, object[] args) and is invoked after the method is run by MethodRunner
/// If these two are not specified. The default will be PreRunHandler_MethodName(string MethodName, object[]args) and PostRunHandler_MethodName(string MethodName, object ReturnValue, object[] args)
/// </summary>
[Serializable]
[AttributeUsage(AttributeTargets.Method)]
public class InvocationHandlerDynAttribute : DynAttribute
{
    public string PreRunHandlerName;
    public string PostRunHandlerName;
}

[Serializable]
[AttributeUsage(AttributeTargets.Parameter, AllowMultiple = true)]
public class ParamSourceDynAttribute : DynAttribute
{
    private object constant;

    public string SourcePath = "ParamSource_$MethodName_$ParameterName";
    public string ActionName = "Select";
    public string Hint = null;
    public bool AutoSet = false;
    public bool HasConstant { get; private set; }
    public object Constant
    {
        get => this.constant;
        set
        {
            this.constant = value;
            this.HasConstant = true;
        }
    }
    public bool HideAction = false;
}

using AutoWin.DynType;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace AutoWin.Display;

[Serializable]
public class MethodRunner : IDynMemberProvider, IDataChanged
{

    public override string ToString()
    {
        return this.Method.signature;
    }

    [DisplayMemberDyn(DisplayName = "Host Type", DisplayOrder = 1)]
    public Type HostType;
    [DisplayMemberDyn(NotDisplayed = true)]
    public DynHost Host;
    //[MemberDisplayDyn(NotDisplayed = true)]
    [DisplayMemberDyn(DisplayName = "Host", DisplayOrder = 0)]
    public object HostData;
    [DisplayMemberDyn(NotDisplayed = true)]
    public DynMethod Method;
    [DisplayMemberDyn(NotDisplayed = true)]
    public string[] ArgNames;
    [DisplayMemberDyn(NotDisplayed = true)]
    public object[] Args;
    [DisplayMemberDyn(NotDisplayed = true)]
    private bool[] ArgHasValue;
    [DisplayMemberDyn(NotDisplayed = true)]
    private ParamSourceResolver ParamSources;

    [DisplayMemberDyn(DisplayName = "Run Options", DisplayOrder = 100)]
    public MethodRunnerOptions Options=new();
    [DisplayMemberDyn(DisplayOrder = 110)]
    public List<string> Instructions = ["Fill in the missing args and click Ok to run.", "Parallel only apply for batch running.", "If new thread, do not involve Dispather."];
    [DisplayMemberDyn(DisplayOrder = 120)]
    public List<MethodRunnerIssue> Issues { get; } = new();
    [DisplayMemberDyn(NotDisplayed = true)]
    public List<string> Errors => this.Issues
        .Where(issue => issue.Severity == MethodRunnerIssueSeverity.Error)
        .Select(issue => issue.Message)
        .ToList();

    public event DataChangedEventHandler DataChanged;

    public MethodRunner(DynMethod method, object hostData)
        : this(method, CreateHost(method, hostData))
    {
    }

    public MethodRunner(DynMethod method, DynHost host)
    {
        this.Method = method;
        this.Host = host ?? CreateHost(method, null);
        this.HostData = this.Host.Data;
        this.HostType = this.HostData?.GetType() ?? this.Method.MyClass?.UnderlyingType ?? this.Host.DefType;
        this.Args = new object[method.Params.Length];
        this.ArgHasValue = new bool[method.Params.Length];
        this.ArgNames = new string[method.Params.Length];
        for (int i = 0; i < method.Params.Length; i++)
        {
            this.ArgNames[i] = method.Params[i].ParamName;
        }
        this.ParamSources = new ParamSourceResolver(this.Host, this.Method, this.ArgNames, this.Args);

        for (int i = 0; i < this.Args.Length; i++)
        {
            try
            {
                ParamSourceCandidate autoSetCandidate = this.ParamSources.GetAutoSetCandidate(this.ArgNames[i]);
                if (autoSetCandidate != null)
                {
                    try
                    {
                        if (autoSetCandidate.IsConstant)
                        {
                            this.SetArgValue(this.ArgNames[i], autoSetCandidate.Constant, autoSetCandidate.SourcePath);
                        }
                        else
                        {
                            this.SetParamSourceArg(autoSetCandidate.SourcePath, ArgNames[i]);
                        }
                    }
                    catch (Exception ex)
                    {
                        this.AddIssue(
                            MethodRunnerIssueSeverity.Error,
                            this.ArgNames[i],
                            autoSetCandidate.SourcePath,
                            $"ParamSource failed for argument '{this.ArgNames[i]}': {GetErrorMessage(ex)}",
                            ex);
                    }

                }
                if (!this.ArgHasValue[i])
                {
                    object defaultValue = method.ArgDefaultValues is not null && i < method.ArgDefaultValues.Length
                        ? method.ArgDefaultValues[i]
                        : null;
                    if (defaultValue is not null)
                    {
                        this.Args[i] = Convert.ChangeType(defaultValue, method.Params[i].ParamType);
                    }
                    else if (method.Params[i].ParamType.IsValueType)
                    {
                        this.Args[i] = Activator.CreateInstance(method.Params[i].ParamType);
                    }
                    else
                    {
                        this.Args[i] = null;
                    }
                    this.ArgHasValue[i] = true;
                }
            }
            catch (Exception ex)
            {
                this.Instructions.Add($"Err arg {i}: {ex.Message}");
            }
        }
        this.Options.PreRunHandler = method.PreRunHandler;
        this.Options.PostRunHandler = method.PostRunHandler;
        foreach (var attr2 in this.Method.Attributes)
        {
            if (attr2 is DisplayMemberDynAttribute dAttr)
            {
                if (!string.IsNullOrEmpty( dAttr.Tooltip)) this.Instructions.Add("Tip: " + dAttr.Tooltip);
            } else if (attr2 is InlineActionDynAttribute cAttr)
            {
                if (!string.IsNullOrEmpty( cAttr.ToolTip)) this.Instructions.Add($"Tip: {cAttr.ToolTip}");
            }
        }
    }

    private static DynHost CreateHost(DynMethod method, object hostData)
    {
        Type hostType = hostData?.GetType() ?? method?.MyClass?.UnderlyingType ?? typeof(object);
        return new DynHost(hostData, hostType);
    }

    public List<DynMethod> ProvideMethods()
    {
        return new List<DynMethod>();
    }

    public List<DynProperty> ProvideProperties()
    {
        List<DynProperty> list1 = new();
        for (int i = 0; i < Args.Length; i++)
        {
            object[] pas = new object[] { i };
            DelegateDynProperty dp1 = new("Arg" + i + "_" + this.ArgNames[i], pas1 => this.Args[(int)pas1[0]], (pas2, v) => this.Args[(int)pas2[0]] = v, pas, this.Method.ParamTypes[i]);
            dp1.Attributes = dp1.Attributes
                .Append(new DisplayMemberDynAttribute()
                {
                    DisplayName = dp1.Name,
                    DisplayOrder = 10 + i,
                    Tooltip = "Method argument. Opens in editor mode by default; use the MethodRunner View/Edit button to toggle all args."
                })
                .ToArray();
            foreach (ParamSourceCandidate candidate in this.ParamSources.GetActionCandidates(this.ArgNames[i]))
            {
                if (candidate.Hint != null)
                {
                    string hint = $"Arg {i} - {this.ArgNames[i]} hint: {candidate.Hint}";
                    if (!this.Instructions.Contains(hint)) this.Instructions.Add(hint);
                }

                if (candidate.HideAction || candidate.ActionName == null)
                {
                    continue;
                }

                DelegateDynMethod action = candidate.IsConstant
                    ? new DelegateDynMethod(candidate.ActionName, this.SetArgToValue, new object[] { candidate.Constant, this.ArgNames[i] })
                    : new DelegateDynMethod(candidate.ActionName, this.SetParamSourceArg, new object[] { candidate.SourcePath, this.ArgNames[i] }) { IsStatic = candidate.IsStatic };
                dp1.InLineMethods.Add(action);
            }
            if (HeaderFrameResultHelper.GetCompatibleResults(this.Method.ParamTypes[i], allowNullResult: false).Count > 0)
            {
                dp1.InLineMethods.Add(new DelegateDynMethod("Use Result", this.SetArgFromResultHistory, new object[] { this.ArgNames[i] }));
            }
            list1.Add(dp1);
        }
        return list1;
    }
    public object[] GetArgs()
    {
        return this.Args;
    }

    public void SetArgToValue(object value, string argName)
    {
        try
        {
            this.SetArgValue(argName, value, null);
        }
        catch (Exception ex)
        {
            this.AddIssue(
                MethodRunnerIssueSeverity.Error,
                argName,
                null,
                $"Constant ParamSource failed for argument '{argName}': {GetErrorMessage(ex)}",
                ex);
        }
    }

    public void SetParamSourceArg(string sourcePath, string argName)
    {
        try
        {
            if (this.ParamSources.TryGetValue(sourcePath, out object argvalue))
            {
                this.SetArgValue(argName, argvalue, sourcePath);
                return;
            }

            this.AddIssue(
                MethodRunnerIssueSeverity.Error,
                argName,
                sourcePath,
                $"ParamSource not found: '{sourcePath}' for argument '{argName}'.");
        }
        catch (Exception ex)
        {
            this.AddIssue(
                MethodRunnerIssueSeverity.Error,
                argName,
                sourcePath,
                $"ParamSource '{sourcePath}' failed for argument '{argName}': {GetErrorMessage(ex)}",
                ex);
        }
    }

    public void SetArgFromResultHistory(string argName)
    {
        int index = GetArgIndex(argName);
        List<RunResult> choices = HeaderFrameResultHelper.GetCompatibleResults(this.Method.ParamTypes[index], allowNullResult: false);
        if (choices.Count == 0)
        {
            AW.PromptChoice("No result fits argument " + argName + ".");
            return;
        }

        RunResult selected = AW.SelectOne<RunResult>("Select result for " + argName, choices);
        if (selected is null)
        {
            return;
        }

        SetArgFromResult(selected, argName);
    }

    public void SetArgFromResult(RunResult result, string argName)
    {
        if (result is null)
        {
            return;
        }

        try
        {
            this.SetArgValue(argName, result.Result, "ResultHistory:" + result.ResultId);
        }
        catch (Exception ex)
        {
            this.AddIssue(
                MethodRunnerIssueSeverity.Error,
                argName,
                "ResultHistory:" + result.ResultId,
                $"Result history value failed for argument '{argName}': {GetErrorMessage(ex)}",
                ex);
        }
    }

    private void SetArgValue(string argName, object value, string sourcePath)
    {
        int index = GetArgIndex(argName);
        this.Args[index] = ConvertArgValue(value, this.Method.ParamTypes[index], argName, sourcePath);
        this.ArgHasValue[index] = true;
        this.DataChanged?.Invoke(this, null);
    }

    private int GetArgIndex(string argName)
    {
        int index = Array.IndexOf(this.ArgNames, argName);
        if (index < 0)
        {
            throw new InvalidOperationException($"Target argument '{argName}' was not found.");
        }

        return index;
    }

    private static object ConvertArgValue(object value, Type targetType, string argName, string sourcePath)
    {
        Type nullableType = Nullable.GetUnderlyingType(targetType);
        Type conversionType = nullableType ?? targetType;
        if (value is null)
        {
            if (targetType.IsValueType && nullableType is null)
            {
                string sourceInfo = string.IsNullOrEmpty(sourcePath) ? string.Empty : $" from ParamSource '{sourcePath}'";
                throw new InvalidOperationException($"Cannot assign null{sourceInfo} to non-nullable value argument '{argName}' of type '{targetType.Name}'.");
            }

            return null;
        }

        if (targetType.IsInstanceOfType(value))
        {
            return value;
        }

        return Convert.ChangeType(value, conversionType);
    }

    private void AddIssue(MethodRunnerIssueSeverity severity, string argName, string sourcePath, string message, Exception exception = null)
    {
        this.Issues.Add(new MethodRunnerIssue()
        {
            Severity = severity,
            ArgName = argName,
            SourcePath = sourcePath,
            Message = message,
            Exception = UnwrapInvocationException(exception)
        });
        this.DataChanged?.Invoke(this, null);
    }

    private static string GetErrorMessage(Exception exception)
    {
        return UnwrapInvocationException(exception)?.Message ?? "Unknown error";
    }

    private static Exception UnwrapInvocationException(Exception exception)
    {
        return exception is TargetInvocationException { InnerException: not null }
            ? exception.InnerException
            : exception;
    }

    [DisplayMemberDyn(NotDisplayed = true)]
    public IndexedProperty<string, object> PropertyByName
    {
        get
        {
            object argvalueFromName(string name)
            {
                name = name.Substring(3);
                int pos = name.IndexOf('_');
                name = name.Substring(0, pos);
                int index = int.Parse(name);
                if (index >= this.Args.Length) return null;
                return this.Args[index];
            }
            return new IndexedProperty<string, object>(argvalueFromName, null);
        }
    }

    [InlineActionDyn(DisplayName = "Run method")]
    public void Run()
    {
        Run(this.Options.ShowResult);
    }

    [InlineActionDyn(DisplayName = "Run quiet", ToolTip = "Run this method without opening the return value window.")]
    public void RunQuiet()
    {
        Run(showResult: false);
    }

    private void Run(bool showResult)
    {
        DynHost host0 = this.Host ?? new(this.HostData);
        void runMethod()
        {
            try
            {
                object lastReturn = InvocationService.Invoke(host0, this.Method, this.GetArgs(), this.Options);
                if (showResult && lastReturn != null)
                {
                    System.Windows.Application.Current.Dispatcher.BeginInvoke(() => AW.ShowObject(lastReturn));
                }
            }
            catch (Exception ex)
            {
                AW.ShowObject(ex);
                if (!this.Options.CatchError)
                {
                    throw;
                }
            }
        }
        if (this.Options.UseNewThread)
        {
            System.Threading.Thread t = new(() => runMethod());
            t.Start();
        }
        else
        {
            if (this.Options.DoEventsIfNotNewThread) AW.DoEvents();
            runMethod();
        }

    }
}

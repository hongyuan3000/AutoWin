using System;
using System.Collections.Generic;
using System.Linq;
using AutoWin.Display;
using AutoWin.DynType;

namespace AutoWin.ReflectionScript;

[PeerAccessibleDyn]
public sealed class ReflectionScriptRunResultClipboard
{
    private readonly DynHost host;
    private readonly ReflectionScriptAccessPolicy accessPolicy;

    public ReflectionScriptRunResultClipboard()
        : this(null, null)
    {
    }

    public ReflectionScriptRunResultClipboard(DynHost host, ReflectionScriptAccessPolicy accessPolicy)
    {
        this.host = host;
        this.accessPolicy = accessPolicy ?? new ReflectionScriptAccessPolicy();
    }

    [PeerAccessibleDyn]
    public int Count
    {
        get
        {
            Require(ReflectionScriptForeignHelperAccess.ResultsRead, nameof(Count));
            return ResultHistoryService.Current.GetSnapshot().Count;
        }
    }

    [PeerAccessibleDyn]
    public int MaxResults
    {
        get
        {
            Require(ReflectionScriptForeignHelperAccess.ResultsRead, nameof(MaxResults));
            return ResultHistoryService.Current.MaxResults;
        }

        set
        {
            Require(ReflectionScriptForeignHelperAccess.ResultsWrite, nameof(MaxResults));
            ResultHistoryService.Current.MaxResults = value;
        }
    }

    [PeerAccessibleDyn]
    public RunResult Latest
    {
        get
        {
            Require(ReflectionScriptForeignHelperAccess.ResultsRead, nameof(Latest));
            return ResultHistoryService.Current.GetSnapshot().LastOrDefault();
        }
    }

    [PeerAccessibleDyn]
    public List<RunResult> All
    {
        get
        {
            Require(ReflectionScriptForeignHelperAccess.ResultsRead, nameof(All));
            return ResultHistoryService.Current.GetSnapshot();
        }
    }

    [PeerAccessibleDyn]
    public RunResult this[int index] => Get(index);

    [PeerAccessibleDyn]
    public RunResult Get(int index)
    {
        Require(ReflectionScriptForeignHelperAccess.ResultsRead, nameof(Get));
        return ResultHistoryService.Current.GetSnapshot()[index];
    }

    [PeerAccessibleDyn]
    public object GetValue(int index)
    {
        return Get(index).Result;
    }

    [PeerAccessibleDyn]
    public object GetLatestValue()
    {
        return this.Latest?.Result;
    }

    [PeerAccessibleDyn]
    public List<RunResult> FindByType(Type type)
    {
        Require(ReflectionScriptForeignHelperAccess.ResultsRead, nameof(FindByType));
        if (type is null)
        {
            return [];
        }

        return ResultHistoryService.Current.GetSnapshot()
            .Where(result => result.Result is not null && type.IsAssignableFrom(result.Result.GetType()))
            .ToList();
    }

    [PeerAccessibleDyn]
    public List<object> FindValuesByType(Type type)
    {
        return FindByType(type)
            .Select(result => result.Result)
            .ToList();
    }

    [PeerAccessibleDyn]
    public RunResult Add(object value)
    {
        return Add(value, null, "ReflectionScript manual add");
    }

    [PeerAccessibleDyn]
    public RunResult Add(object value, string name)
    {
        return Add(value, name, "ReflectionScript manual add");
    }

    [PeerAccessibleDyn]
    public RunResult Add(object value, string name, string note)
    {
        Require(ReflectionScriptForeignHelperAccess.ResultsWrite, nameof(Add));
        RunResult result = new(null, value, name, note);
        ResultHistoryService.Current.Add(result);
        return result;
    }

    [PeerAccessibleDyn]
    public void Clear()
    {
        Require(ReflectionScriptForeignHelperAccess.ResultsWrite, nameof(Clear));
        ResultHistoryService.Current.Clear();
    }

    private void Require(ReflectionScriptForeignHelperAccess capability, string memberName)
    {
        if (!this.accessPolicy.CanUseForeignHelper(this.host, capability))
        {
            throw new InvalidOperationException("Access denied: host.results." + memberName);
        }
    }
}

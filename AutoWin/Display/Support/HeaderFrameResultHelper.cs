using AutoWin.DynType;
using System;
using System.Collections.Generic;

namespace AutoWin.Display;

internal static class HeaderFrameResultHelper
{
    public static void AddCurrentDataToHistory(DynHost host)
    {
        AddToHistory(host.Data, note: "Manual add", insertAtFront: true);
    }

    public static void AddCurrentMemberDataToHistory(DynHost host)
    {
        AddToHistory(host.Data, host.DefDp.Name, "copy to result", insertAtFront: true);
    }

    public static void AddToHistory(object data, string name = null, string note = null, bool insertAtFront = false)
    {
        RunResult result = new(null, data, name, note);
        if (insertAtFront)
        {
            ResultHistoryService.Current.Insert(0, result);
        }
        else
        {
            ResultHistoryService.Current.Add(result);
        }
    }

    public static bool TrySelectDataFromHistoryIntoHost(DynHost host)
    {
        List<RunResult> choices = GetCompatibleResults(host.DefType, allowNullResult: true);
        if (choices.Count == 0)
        {
            AW.PromptChoice("No result fits base data type.");
            return false;
        }

        RunResult choice = AW.SelectOne<RunResult>("Select a result", choices);
        if (choice is null) return false;
        host.Data = choice.Result;
        return true;
    }

    public static bool TryCopyDataFromHistoryIntoHost(DynHost host)
    {
        RunResult selected = SelectCompatibleResult(host.DefType, allowNullResult: false);
        if (selected is null) return false;
        host.Data = selected.Result;
        return true;
    }

    public static bool TryCloneDataFromHistoryIntoHost(DynHost host)
    {
        RunResult selected = SelectCompatibleResult(host.DefType, allowNullResult: false);
        if (selected is null) return false;
        host.Data = SerializeExt.DeepClone(selected.Result);
        return true;
    }

    public static bool TryCopySameNameFieldsFromHistoryIntoHost(DynHost host)
    {
        RunResult selected = SelectCompatibleResult(host.DefType, allowNullResult: false);
        if (selected is null) return false;
        SerializeExt.CopyFields(host.Data, selected.Result);
        return true;
    }

    public static List<RunResult> GetCompatibleResults(Type baseType, bool allowNullResult = false)
    {
        return ResultHistoryService.Current
            .GetSnapshot()
            .FindAll(r => (allowNullResult && r.Result is null) || baseType.IsAssignableFrom(r.ResultType));
    }

    public static bool TryCopyFromHistory(DynHost host)
    {
        return TryCopyDataFromHistoryIntoHost(host);
    }

    public static bool TryCloneFromHistory(DynHost host)
    {
        return TryCloneDataFromHistoryIntoHost(host);
    }

    public static bool TryCopySameNameFieldsFromHistory(DynHost host)
    {
        return TryCopySameNameFieldsFromHistoryIntoHost(host);
    }

    public static bool TrySelectDataFromHistory(DynHost host)
    {
        return TrySelectDataFromHistoryIntoHost(host);
    }

    private static RunResult SelectCompatibleResult(Type baseType, bool allowNullResult)
    {
        List<RunResult> choices = GetCompatibleResults(baseType, allowNullResult);
        if (choices.Count == 0)
        {
            AW.PromptChoice("No result fits base data type.");
            return null;
        }
        return AW.SelectOne<RunResult>("Select one to copy from", choices);
    }
}

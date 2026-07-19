using AutoWin.DynType;
using System;
using System.Collections.Generic;

namespace AutoWin.Display;

public static class ResultHistoryRootHostFactory
{
    public static DynHost Create()
    {
        List<RunResult> resultSnapshot = ResultHistoryService.Current.GetSnapshot();
        DynHost host = CreateNamedRootHost(resultSnapshot, resultSnapshot.GetType(), nameof(ResultHistoryService));
        host.AttachedMethods.Add(CreateRefreshMethod(host, resultSnapshot));
        return host;
    }

    private static DynHost CreateNamedRootHost(object data, Type defType, string name)
    {
        DynHost host = new(data, defType);
        host.DefDp = new NameDynProperty(name, defType);
        return host;
    }

    private static DynMethod CreateRefreshMethod(DynHost host, List<RunResult> results)
    {
        void refreshResults()
        {
            List<RunResult> refreshedResults = ResultHistoryService.Current.GetSnapshot();
            results.Clear();
            results.AddRange(refreshedResults);
            host.RaiseHostDataUpdatedEvent(host, new HostDataUpdatedEventArgs());
        }

        DelegateDynMethod method = new("Refresh", new Action(refreshResults), Array.Empty<object>())
        {
            MyClass = host.MyDataClass,
            ReturnType = typeof(void),
            Attributes = [new InlineActionDynAttribute() { DisplayName = "Refresh Results" }]
        };
        return method;
    }
}

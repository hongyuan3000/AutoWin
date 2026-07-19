using AutoWin.DynType;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace AutoWin.Display;

public static class InvocationService
{
    public static object Invoke(
        DynHost host,
        DynMethod method,
        object[] args,
        MethodRunnerOptions options = null,
        bool publishResult = true,
        string resultName = null,
        string resultNote = null)
    {
        args ??= Array.Empty<object>();
        options ??= new MethodRunnerOptions();

        if (options.PreRunHandler is not null)
        {
            options.PreRunHandler.invoke(host, method.Name, args);
        }

        object lastReturn = method.invoke(host, args);

        if (publishResult)
        {
            ResultHistoryService.Current.Add(new RunResult(method, lastReturn, resultName, resultNote));
        }

        if (options.PostRunHandler is not null)
        {
            options.PostRunHandler.invoke(host, method.Name, lastReturn, args);
        }

        return lastReturn;
    }

    public static List<object> InvokeBatch(
        IReadOnlyList<DynHost> hosts,
        DynMethod method,
        object[] args,
        MethodRunnerOptions options = null,
        string resultName = null,
        string resultNote = null)
    {
        args ??= Array.Empty<object>();
        options ??= new MethodRunnerOptions();

        List<object> returns;
        if (options.MaxParallel < 2)
        {
            returns = new List<object>(hosts.Count);
            foreach (DynHost host in hosts)
            {
                returns.Add(Invoke(host, method, args, options, publishResult: false));
            }
        }
        else
        {
            object[] results = new object[hosts.Count];
            ParallelOptions parallelOptions = new()
            {
                MaxDegreeOfParallelism = options.MaxParallel
            };
            Parallel.For(0, hosts.Count, parallelOptions, i =>
            {
                results[i] = Invoke(hosts[i], method, args, options, publishResult: false);
            });
            returns = new List<object>(results);
        }

        ResultHistoryService.Current.Add(new RunResult(method, returns, resultName, resultNote));
        return returns;
    }
}

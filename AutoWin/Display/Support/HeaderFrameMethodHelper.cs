using AutoWin.DynType;
using System;
using System.Windows.Threading;

namespace AutoWin.Display;

internal static class HeaderFrameMethodHelper
{
    public static void InvokeAndShowFromMenu(HeaderFrame frame, DynHost host, DynMethod method)
    {
        if (method.Params.Length == 0)
        {
            object lastReturn = InvocationService.Invoke(host, method, Array.Empty<object>());
            if (lastReturn != null) AW.ShowObject(lastReturn);
            return;
        }

        MethodRunner runner = new(method, host);
        string reply = AW.ShowObjectDialog(runner, "Ok", "Cancel");
        if (reply != "Ok") return;

        void runMethod()
        {
            object lastReturn = InvocationService.Invoke(host, method, runner.GetArgs(), runner.Options);
            if (runner.Options.ShowResult && lastReturn != null)
            {
                frame.Dispatcher.BeginInvoke(() => AW.ShowObject(lastReturn));
            }
        }

        RunWithRunnerOptions(runner.Options, runMethod);
    }

    public static void InvokeAndShowFromToolbar(DynHost host, DynMethod method)
    {
        if (method.Params.Length == 0)
        {
            object lastReturn = InvocationService.Invoke(host, method, Array.Empty<object>());
            if (lastReturn != null) AW.ShowObjectDialog(lastReturn);
            return;
        }

        MethodRunner runner = new(method, host);
        string reply = AW.ShowObjectDialog(runner, "Ok", "Cancel");
        if (reply != "Ok") return;

        object result = InvocationService.Invoke(host, method, runner.GetArgs(), runner.Options);
        if (runner.Options.ShowResult && result != null)
        {
            AW.ShowObjectDialog(result);
        }
    }

    private static void RunWithRunnerOptions(MethodRunnerOptions options, Action action)
    {
        if (options.UseNewThread)
        {
            System.Threading.Thread t = new(action.Invoke);
            t.Start();
        }
        else
        {
            if (options.DoEventsIfNotNewThread) AW.DoEvents();
            action();
        }
    }
}

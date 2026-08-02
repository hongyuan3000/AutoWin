using AutoWin.Display;
using AutoWin.DynType;
using AutoWin.ReflectionScript;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;

namespace AutoWin;

public class AW
{
    public static SortedList<string, object> SharedVars { get; } = new();

    public static SortedList<string, object> PersistedVars { get; } = new();

    public static ReflectionScriptResult RunScript(
        string script,
        IReadOnlyDictionary<string, object> variables = null,
        IEnumerable<ReflectionScriptGlobalFunction> globalFunctions = null,
        ReflectionScriptAccessPolicy accessPolicy = null,
        ReflectionScriptExecutionBudget executionBudget = null)
    {
        ReflectionScriptExecutionRequest request = ReflectionScriptExecutionRequestFactory.Create(
            host: null,
            source: script,
            memberName: "AW.RunScript",
            executionBudget: executionBudget,
            accessPolicy: accessPolicy);
        foreach (KeyValuePair<string, object> variable in variables ?? new Dictionary<string, object>())
        {
            if (!string.IsNullOrWhiteSpace(variable.Key))
            {
                request.Context.Variables[variable.Key] = variable.Value;
            }
        }

        foreach (ReflectionScriptGlobalFunction function in globalFunctions ?? [])
        {
            if (function is not null)
            {
                request.Context.AddGlobalFunction(function);
            }
        }

        return ReflectionScriptRuntime.Execute(request);
    }

    /// <summary>
    /// return null if canceled
    /// </summary>
    public static string PromptText(string prompt, string defaultInput = "", string tips = "", bool multipleLine = true, params string[] choices)
    {
        string doit()
        {
            AutoWin.Display.WinInputBox win1 = new(prompt, defaultInput, tips, multipleLine, choices);
            Window main1 = Application.Current.MainWindow;
            if (main1 is not null && main1.WindowState != WindowState.Minimized)
            {
                win1.Left = main1.Left + 100;
                win1.Top = main1.Top + 100;
            }
            if (win1.ShowDialog() == true)
            {
                return win1.input;
            }
            else
            {
                return null;
            }
        }
        if (Application.Current.Dispatcher.CheckAccess())
        {
            return doit();
        }
        else
        {
            return Application.Current.Dispatcher.Invoke(() => doit());
        }
    }
    /// <summary>
    /// return null if canceled
    /// </summary>
    public static string PromptChoice(string prompt, params string[] buttonTexts)
    {
        string doit()
        {
            AutoWin.Display.WinMsgBox win1 = new(prompt, buttonTexts);
            Window main1 = Application.Current.MainWindow;
            if (main1 is not null && main1.WindowState != WindowState.Minimized)
            {
                win1.Left = main1.Left + 100;
                win1.Top = main1.Top + 100;
            }
            if (win1.ShowDialog() == true)
            {
                return win1.Reply;
            }
            else
            {
                return null;
            }
        }
        if (Application.Current.Dispatcher.CheckAccess())
        {
            return doit();
        }
        else
        {
            return Application.Current.Dispatcher.Invoke(() => doit());
        }
    }
    public static string ShowObjectDialog(object obj, params string[] buttonTexts)
    {
        string doit()
        {
            AutoWin.Display.WinTreeDisplayer win1 = new Display.WinTreeDisplayer(new object[] { obj }, buttonTexts);
            if (win1.ShowDialog() == true)
            {
                return win1.Reply;
            }
            else
            {
                return null;
            }
        }
        if (Application.Current.Dispatcher.CheckAccess())
        {
            return doit();
        }
        else
        {
            return Application.Current.Dispatcher.Invoke(() => doit());
        }
    }
    public static string ShowObjectDialog(string winTitle, ObjectRootSpec objectRoot, params string[] buttonTexts)
    {
        return ShowObjectDialog(winTitle, [objectRoot], buttonTexts);
    }

    public static string ShowObjectDialog(string winTitle, ObjectRootSpec[] objectRoots, params string[] buttonTexts)
    {
        string doit()
        {
            AutoWin.Display.WinTreeDisplayer win1 = new Display.WinTreeDisplayer([], buttonTexts);
            win1.Title = winTitle;
            win1.AddNamedRoots(objectRoots);
            if (win1.ShowDialog() == true)
            {
                return win1.Reply;
            }
            else
            {
                return null;
            }
        }
        if (Application.Current.Dispatcher.CheckAccess())
        {
            return doit();
        }
        else
        {
            return Application.Current.Dispatcher.Invoke(() => doit());
        }
    }


    public static void ShowObject(object obj, string title = null, (string buttonText, Action<object> actionOnObj)[] buttonActions = null)
    {
        void doit()
        {
            AutoWin.Display.WinTreeDisplayer win1 = new Display.WinTreeDisplayer(new object[] { obj });
            if (title != null) { win1.Title = title; }
            if (buttonActions != null) { win1.AddButtonActions(buttonActions); }
            win1.Show();
        }
        if (Application.Current.Dispatcher.CheckAccess())
        {
            doit();
        }
        else
        {
            Application.Current.Dispatcher.Invoke(() => doit());
        }

    }

    public static void ShowList(IList list, string prompt = null, string title = null, string hostName = null, params string[] buttonTexts)
    {
        void doit()
        {
            WinListDisplayer win1 = new(list, prompt, title, hostName, buttonTexts);
            win1.Show();
        }
        if (Application.Current.Dispatcher.CheckAccess())
        {
            doit();
        }
        else
        {
            Application.Current.Dispatcher.Invoke(() => doit());
        }
    }

    public static void ShowStaticMethodRunner(Type hostClassType, Type excludedBaseType = null, bool dialogRun = false)
    {
        void doit()
        {
            DynHost host0 = new(null, hostClassType);
            List<DynMethod> dms = [.. host0.GetDataMethods()];
            if (excludedBaseType != null)
            {
                List<string> excludedMethodNames = excludedBaseType.GetMethods(BindingFlags.Static  | BindingFlags.Public).ToList().ConvertAll(m=>m.Name);
                dms.RemoveAll(dm => excludedMethodNames.Contains(dm.Name));
            }
            List<MethodRunner> runners = dms.ConvertAll(m => new MethodRunner(m, host0));
            if (!dialogRun)
            {
                WinListDisplayer win1 = new(runners, "Select static method, edit args and run", "Static methods runner", hostClassType.Name);
                win1.ShowButtons = false;
                win1.ListDisplayer.DisplaySettings.List_ExpandItemMembers = false;
                win1.ListDisplayer.DisplaySettings.ApplySettings();
                win1.ListDisplayer.gridData.ColumnDefinitions[0].Width = new GridLength(1, GridUnitType.Star);
                win1.ListDisplayer.gridData.ColumnDefinitions[1].Width = new GridLength(3);
                win1.ListDisplayer.gridData.ColumnDefinitions[2].Width = new GridLength(3, GridUnitType.Star);
                win1.Show();
               
            }
            else
            {
                WinListDisplayer win1 = new(runners, "Select static method, edit args and run", "Static methods runner", hostClassType.Name, "run and close");
                if (win1.ShowDialog() == true && win1.SelectedItem != null)
                {
                    MethodRunner mr = win1.SelectedItem as MethodRunner;
                    mr.Run();
                }

            }
        }
        if (Application.Current.Dispatcher.CheckAccess())
        {
            doit();
        }
        else
        {
            Application.Current.Dispatcher.Invoke(() => doit());
        }
    }


    public static void ShowMethodRunner(object data, Type excludedBaseType = null, bool dialogRun = false)
    {
        ShowMethodRunner(new DynHost(data), excludedBaseType, dialogRun);
    }

    public static void ShowMethodRunner(DynHost host, Type excludedBaseType = null, bool dialogRun = false)
    {
        ArgumentNullException.ThrowIfNull(host);

        void doit()
        {
            host.RebuildAttachedExtensionMembers();
            List<DynMethod> dms = [.. host.GetDataMethods()];
            if (excludedBaseType != null)
            {
                List<string> excludedMethodNames = excludedBaseType.GetMethods(BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public).ToList().ConvertAll(m => m.Name);
                dms.RemoveAll(dm => excludedMethodNames.Contains(dm.Name));
            }
            List<MethodRunner> runners = dms.ConvertAll(m => new MethodRunner(m, host));
            string hostName = host.Data?.GetType().Name ?? host.DataType?.Name ?? host.DefType?.Name ?? "Object";
            if (!dialogRun)
            {
                WinListDisplayer win1 = new(runners, "Select method, edit args and run", "Object methods runner", hostName);
                win1.ShowButtons = false;
                win1.ListDisplayer.DisplaySettings.List_ExpandItemMembers = false;
                win1.ListDisplayer.DisplaySettings.ApplySettings();
                win1.ListDisplayer.gridData.ColumnDefinitions[0].Width = new GridLength(1, GridUnitType.Star);
                win1.ListDisplayer.gridData.ColumnDefinitions[1].Width = new GridLength(3);
                win1.ListDisplayer.gridData.ColumnDefinitions[2].Width = new GridLength(3, GridUnitType.Star);
                win1.Show();
            }
            else
            {
                WinListDisplayer win1 = new(runners, "Select method, edit args and run", "Object methods runner", hostName, "run and close");
                if (win1.ShowDialog() == true && win1.SelectedItem != null)
                {
                    MethodRunner mr = win1.SelectedItem as MethodRunner;
                    mr.Run();
                }

            }
        }
        if (Application.Current.Dispatcher.CheckAccess())
        {
            doit();
        }
        else
        {
            Application.Current.Dispatcher.Invoke(() => doit());
        }
    }

    public static void RunHosts(
        IEnumerable<DynHost> hosts,
        string title = null,
        IEnumerable<string> excludedMethodNames = null,
        bool continueWithResult = false,
        bool showExecutionOverlay = false)
    {
        ArgumentNullException.ThrowIfNull(hosts);

        void doit()
        {
            WinHostsMethodRunner win = new(hosts, excludedMethodNames: excludedMethodNames);
            win.ContinueWithResult = continueWithResult;
            win.ShowExecutionOverlay = showExecutionOverlay;
            if (title != null) { win.Title = title; }
            win.Show();
        }

        if (Application.Current.Dispatcher.CheckAccess())
        {
            doit();
        }
        else
        {
            Application.Current.Dispatcher.Invoke(() => doit());
        }
    }

    public static void RunHosts(params DynHost[] hosts)
    {
        RunHosts((IEnumerable<DynHost>)hosts);
    }

    public static void runHosts(
        IEnumerable<DynHost> hosts,
        string title = null,
        IEnumerable<string> excludedMethodNames = null)
    {
        RunHosts(hosts, title, excludedMethodNames);
    }

    public static void ShowOverlayMessage(string message, int durationMilliseconds = -1)
    {
        AutomationOverlayService.ShowMessage(message, durationMilliseconds);
    }

    public static void HideOverlayMessage()
    {
        AutomationOverlayService.Hide();
    }

    public static void runHosts(params DynHost[] hosts)
    {
        RunHosts(hosts);
    }

    public static void ShowDict(IDictionary dict, string prompt = null, string title = null, string hostName = null, params string[] buttonTexts)
    {
        void doit()
        {
            WinDictDisplayer win1 = new(dict, prompt, title, hostName, buttonTexts);
            win1.Show();
        }
        if (Application.Current.Dispatcher.CheckAccess())
        {
            doit();
        }
        else
        {
            Application.Current.Dispatcher.Invoke(() => doit());
        }
    }
    public static void ShowObject(ObjectRootSpec objectRoot, string title = null)
    {
        ShowObjects([objectRoot], title);
    }

    public static void ShowType(Type type, string objectName = "NoName", string title = null)
    {
        ShowObject(ObjectRootSpec.ForStatic(type, objectName), title);
    }

    public static void ShowObjects(ObjectRootSpec[] objectRoots, string title = null, (string buttonText, Action<object> actionOnObj)[] buttonActions = null)
    {
        void doit()
        {
            AutoWin.Display.WinTreeDisplayer win1 = new Display.WinTreeDisplayer();
            win1.AddNamedRoots(objectRoots);
            if (title != null) { win1.Title = title; }
            if (buttonActions != null) { win1.AddButtonActions(buttonActions); }
            win1.Show();
        }
        if (Application.Current.Dispatcher.CheckAccess())
        {
            doit();
        }
        else
        {
            Application.Current.Dispatcher.Invoke(() => doit());
        }
    }


    public static object SelectOne(string prompt, IList list)
    {
        object doit()
        {
            AutoWin.Display.WinListDisplayer win1 = new(list, prompt);
            win1.ListDisplayer.DisplaySettings = new Display.DisplaySettings() { List_ShowHeader = false, List_ShowCollectionMenu = false, List_ExpandItemMembers = false };
            win1.ListDisplayer.ShowFilterNodeInDetails();
            win1.ListDisplayer.PreferFilterColumn("Item");
            if (win1.ShowDialog() == true)
            {
                return win1.SelectedItem;
            }
            else
            {
                return null;
            }
        }
        if (Application.Current.Dispatcher.CheckAccess())
        {
            return doit();
        }
        else
        {
            return Application.Current.Dispatcher.Invoke(() => doit());
        }
    }


    public static T SelectOne<T>(string prompt, IList<T> list)
    {
        T doit()
        {
            AutoWin.Display.WinListDisplayer win1 = new((IList)list, prompt);
            win1.ListDisplayer.DisplaySettings = new Display.DisplaySettings() { List_ShowHeader = false, List_ShowCollectionMenu = false, List_ExpandItemMembers = false };
            win1.ListDisplayer.ShowFilterNodeInDetails();
            win1.ListDisplayer.PreferFilterColumn("Item");
            if (win1.ShowDialog() == true)
            {
                return (T)(win1.SelectedItem ?? default(T));
            }
            else
            {
                return default(T);
            }
        }
        if (Application.Current.Dispatcher.CheckAccess())
        {
            return doit();
        }
        else
        {
            return Application.Current.Dispatcher.Invoke(() => doit());
        }
    }
    public static List<object> SelectMany(string prompt, IList list)
    {
        List<object> doit()
        {
            AutoWin.Display.WinListDisplayer win1 = new((IList)list, prompt);
            win1.ListDisplayer.ShowFilterNodeInDetails();
            win1.ListDisplayer.PreferFilterColumn("Item");
            if (win1.ShowDialog() == true)
            {
                List<object> list1 = new();
                foreach (var item in win1.SelectedItems)
                {
                    list1.Add(item);
                }
                return list1;
            }
            else
            {
                return null;
            }
        }
        if (Application.Current.Dispatcher.CheckAccess())
        {
            return doit();
        }
        else
        {
            return Application.Current.Dispatcher.Invoke(() => doit());
        }
    }
    public static List<T> SelectMany<T>(string prompt, IList<T> list)
    {
        List<T> doit()
        {
            AutoWin.Display.WinListDisplayer win1 = new((IList)list, prompt);
            win1.ListDisplayer.ShowFilterNodeInDetails();
            win1.ListDisplayer.PreferFilterColumn("Item");
            if (win1.ShowDialog() == true)
            {
                List<T> list1 = new();
                foreach (var item in win1.SelectedItems)
                {
                    T item1 = (T)item ?? default(T);
                    list1.Add(item1);
                }
                return list1;
            }
            else
            {
                return null;
            } }
        if (Application.Current.Dispatcher.CheckAccess())
        {
            return doit();
        }
        else
        {
            return Application.Current.Dispatcher.Invoke(() => doit());
        }
    }

    public static List<(object, object)> MapObjects(IEnumerable objs1, IEnumerable objs2, string name1 = null, string name2 = null, string title = null)
    {
        List<(object, object)> doit()
        {
            WinObjectMapper win1 = new(objs1, objs2, name1, name2);
            if (title != null) { win1.Title = title; }
            if (win1.ShowDialog().GetValueOrDefault() == true)
            {
                return win1.Mapped;
            }
            else
            { return null; }
        }
        if (Application.Current.Dispatcher.CheckAccess())
        {
            return doit();
        }
        else
        {
            return Application.Current.Dispatcher.Invoke(() => doit());
        }

    }

    public static void Swap<T>(ref T a, ref T b)
    {
        T temp = a;
        a = b;
        b = temp;
    }

    public static Assembly LoadAssembly(string path)
    {
        return RuntimeAssemblyCatalog.LoadAssembly(path);
    }

    public static RuntimeAssemblyLoadResult TryLoadAssembly(string path)
    {
        return RuntimeAssemblyCatalog.TryLoadAssembly(path);
    }

    public static RuntimeAssemblyLoadResult LoadAssemblyFromDialog(string title = "Load assembly", string filter = "Assemblies|*.dll|All Files|*.*")
    {
        RuntimeAssemblyLoadResult doit()
        {
            Microsoft.Win32.OpenFileDialog dialog = new()
            {
                Title = title,
                Filter = filter,
                CheckFileExists = true
            };

            if (dialog.ShowDialog() != true)
            {
                return new RuntimeAssemblyLoadResult("", null, "Canceled.");
            }

            RuntimeAssemblyLoadResult result = TryLoadAssembly(dialog.FileName);
            if (result.Success)
            {
                AddLog("Loaded assembly", "RuntimeAssembly", result.AssemblyPath, result.Assembly.GetName().Name);
            }

            return result;
        }

        if (Application.Current is null || Application.Current.Dispatcher.CheckAccess())
        {
            return doit();
        }

        return Application.Current.Dispatcher.Invoke(doit);
    }

    internal static WinLogViewer m_logViewer;
    public static WinLogViewer LogViewer 
    {
        get
        {
            if (m_logViewer == null) m_logViewer = new WinLogViewer();
            m_logViewer.Show();
            return m_logViewer;
        }
    }
    public static void AddLog(string logEvent, string category = null, string note = null, string logFile = null)
    {
        void add()
        {
            LogViewer.Show();
            LogViewer.AddLog(logEvent, category, note, logFile);
        }
        Application.Current.Dispatcher.BeginInvoke(add, System.Windows.Threading.DispatcherPriority.Background);
    }

    public static T DeepClone<T>(T obj)
    {
        if (obj is IDeepClonable dc) return (T)dc.DeepClone();
        return (T)SerializeExt.DeepClone(obj);
    }
    public static void DeepCopyFields(object src, object dst) => SerializeExt.DeepCloneFields(src, dst);
    public static void ShallowCopyFields(object src, object dst) => SerializeExt.CopyFields(src, dst);
    public static T MemberwiseClone<T>(T src)
    {
        MethodInfo method = src.GetType().GetMethod("MemberwiseClone", BindingFlags.NonPublic | BindingFlags.Instance);
        return (T)method.Invoke(src, null);
    }


    public static List<string> SplitProtectedString(string str1, char[] delimiters, char openProtection = '"', char closeProtection = '"', bool keepDelimiter = false, bool escapeBackSlash = false, bool trim = false, bool removeEmpty = false)
    {
        StringBuilder sb = new();
        List<string> alist = new();
        int pos = 0, protectionLevel = 0;
        char prevChar = new char();

        while (pos < str1.Length)
        {
            string str2 = str1[pos..];
            char c = str1[pos];
            if (protectionLevel == 0 && !(escapeBackSlash && prevChar == '\\'))
            {
                foreach (char delimiter in delimiters)
                {
                    if (str2.StartsWith(delimiter))
                    {
                        alist.Add(sb.ToString());
                        sb = new();
                        if (keepDelimiter) alist.Add(delimiter.ToString());
                        pos += 1;
                        prevChar = delimiter;
                        goto nextWhile;
                    }
                }
            }
            if (protectionLevel > 0) //closeProtection takes precedence
            {
                if (c == closeProtection && !(escapeBackSlash && prevChar == '\\'))
                {
                    protectionLevel -= 1;
                }
                else if (c == openProtection && !(escapeBackSlash && prevChar == '\\'))
                {
                    protectionLevel += 1;
                }
            }
            else //openProtection takes precedence
            {
                if (c == openProtection && !(escapeBackSlash && prevChar == '\\'))
                {
                    protectionLevel += 1;
                }
                else if (c == closeProtection && !(escapeBackSlash && prevChar == '\\'))
                {
                    protectionLevel -= 1;
                    if (protectionLevel < 0) { throw new Exception("unmatched close protection " + closeProtection); }
                }
            }
            sb.Append(c);
            pos += 1;
        nextWhile:;
        }
        if (protectionLevel != 0) { throw new Exception("unmatched protection"); }
        alist.Add(sb.ToString());
        if (trim)
        {
            for (int i = 0; i < alist.Count; i++)
            {
                alist[i] = alist[i].Trim();
            }
        }
        if (removeEmpty)
        {
            for (int i = alist.Count - 1; i >= 0; i--)
            {
                if (alist[i].Trim() == "") { alist.RemoveAt(i); }
            }
        }
        return alist;
    }
    public static bool TryParseAny(Type targetType, string text, out object value)
    {
        value = null;

        // -------- 1) If the type implements IParsable<TSelf> --------
        Type iparsable;
        try
        {
            iparsable = typeof(IParsable<>).MakeGenericType(targetType);
        }
        catch (ArgumentException)
        {
            return false;
        }
        if (iparsable.IsAssignableFrom(targetType))
        {
            // static bool TryParse(string, IFormatProvider, out TSelf)
            var tryParse = targetType.GetMethod(
                "TryParse",
                BindingFlags.Public | BindingFlags.Static,
                new[] { typeof(string), typeof(IFormatProvider), targetType.MakeByRefType() });

            if (tryParse != null)
            {
                var args = new object[] { text, CultureInfo.InvariantCulture, null };
                var ok = (bool)tryParse.Invoke(null, args)!;
                if (ok) value = args[2];
                return ok;
            }
        }
        return false;
    }
    public static void DoEvents()
    {
        var frame = new DispatcherFrame();
        Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.Background, new DispatcherOperationCallback(_ =>
        {
            frame.Continue = false;
            return null;
        }), null);
        Dispatcher.PushFrame(frame);
    }

    public static void ThrowIfActionInterruptionRequested()
    {
        ActionInterruptionService.ThrowIfCapsLockSuspensionRequested();
    }

    public static void Sleep(int milliseconds, int checkIntervalMilliseconds = 100)
    {
        if (milliseconds < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(milliseconds), "Sleep milliseconds must be 0 or greater.");
        }

        if (checkIntervalMilliseconds <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(checkIntervalMilliseconds), "Check interval must be greater than 0.");
        }

        ThrowIfActionInterruptionRequested();
        int remaining = milliseconds;
        while (remaining > 0)
        {
            int interval = Math.Min(remaining, checkIntervalMilliseconds);
            Thread.Sleep(interval);
            remaining -= interval;
            ThrowIfActionInterruptionRequested();
        }
    }
}

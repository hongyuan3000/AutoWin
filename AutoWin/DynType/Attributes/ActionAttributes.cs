using System;
using System.Collections;
using System.Reflection;

namespace AutoWin.DynType;

[Serializable]
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property, AllowMultiple = true, Inherited = true)]
public abstract class MemberActionDynAttribute : DynAttribute
{
    private string m_displayName;

    public string DisplayName
    {
        get
        {
            if (this.m_displayName == null)
            {
                string tmp = this.GetType().Name;
                if (tmp.EndsWith("DynAttribute")) tmp = tmp.Substring(0, tmp.Length - "DynAttribute".Length);
                return tmp;
            }
            return this.m_displayName;
        }
        set
        {
            this.m_displayName = value;
        }
    }

    public string ToolTip;

    public abstract void run(DynHost host);
}

[Serializable]
public class SelectMemberActionDynAttribute : MemberActionDynAttribute
{
    public string[] Choices;
    public string ChoicesMemberName;
    public bool IsSelectMethod;

    public SelectMemberActionDynAttribute(string[] choices)
    {
        this.Choices = choices;
    }

    public SelectMemberActionDynAttribute(string choicesMemberName, bool isSelectMethod = false)
    {
        this.ChoicesMemberName = choicesMemberName;
        this.IsSelectMethod = isSelectMethod;
    }

    public void SelectFromChoices(DynHost host)
    {
        BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
        if (this.IsSelectMethod)
        {
            MethodInfo method2 = host.ParentHost.Data.GetType().GetMethod(ChoicesMemberName, flags);
            host.Data = method2.Invoke(host.ParentHost.Data, Array.Empty<object>());
            return;
        }

        IList list = this.Choices;
        if (list != null) goto selectstep;

        FieldInfo fInfo = host.ParentHost.Data.GetType().GetField(this.ChoicesMemberName, flags);
        if (fInfo != null) list = fInfo.GetValue(host.ParentHost.Data) as IList;
        if (list != null) goto selectstep;

        MethodInfo method1 = host.ParentHost.Data.GetType().GetMethod(ChoicesMemberName, flags);
        if (method1 != null) list = method1.Invoke(host.ParentHost.Data, Array.Empty<object>()) as IList;
        if (list != null) goto selectstep;

        PropertyInfo pInfo = host.ParentHost.Data.GetType().GetProperty(ChoicesMemberName, flags);
        list = pInfo.GetValue(host.ParentHost.Data, Array.Empty<object>()) as IList;
        if (list == null) return;

selectstep:
        object choice = AW.SelectOne("Select from the following list", list);
        choice = Microsoft.VisualBasic.Conversion.CTypeDynamic(choice, host.DefType);
        if (choice != null)
        {
            host.Data = choice;
        }
    }

    public override void run(DynHost host)
    {
        this.SelectFromChoices(host);
    }
}

[Serializable]
public class RunMemberActionDynAttribute : MemberActionDynAttribute
{
    public bool UpdatesHost = true;
    public bool UpdateParentHost = false;
    public string MethodName;

    public RunMemberActionDynAttribute(string methodName, string displayName = null)
    {
        this.MethodName = methodName;
        this.DisplayName = string.IsNullOrEmpty(displayName) ? this.MethodName : displayName;
    }

    public override void run(DynHost host)
    {
        BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
        MethodInfo method1 = host?.ParentHost?.Data?.GetType().GetMethod(this.MethodName, flags);
        if (method1 != null)
        {
            method1.Invoke(host.ParentHost.Data, Array.Empty<object>());
            RefreshHostData(host);
            if (UpdatesHost) host.RaiseHostDataUpdatedEvent(null, new HostDataUpdatedEventArgs());
            if (UpdateParentHost) host.ParentHost.RaiseHostDataUpdatedEvent(null, new HostDataUpdatedEventArgs());
        }
    }

    private static void RefreshHostData(DynHost host)
    {
        if (host?.ParentHost is null || host.DefDp is null || !host.DefDp.canRead) return;

        object[] args = new object[host.DefDp.Params.Length];
        for (int i = 0; i < args.Length; i++)
        {
            args[i] = host.DefArgs[i];
        }

        host.m_data = host.DefDp.GetValue(host.ParentHost, args);
    }
}

[Serializable]
public class AutoSetMemberActionDynAttribute : MemberActionDynAttribute
{
    public string AutoSetMemberName;

    public AutoSetMemberActionDynAttribute(string autoSetMemberName)
    {
        this.AutoSetMemberName = autoSetMemberName;
        this.DisplayName = this.AutoSetMemberName;
    }

    public void AutoSet(DynHost host)
    {
        BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
        FieldInfo fInfo = host.ParentHost.Data.GetType().GetField(this.AutoSetMemberName, flags);
        if (fInfo != null)
        {
            host.Data = fInfo.GetValue(host.ParentHost.Data);
            return;
        }

        MethodInfo method1 = host.ParentHost.Data.GetType().GetMethod(AutoSetMemberName, flags);
        if (method1 != null)
        {
            host.Data = method1.Invoke(host.ParentHost.Data, Array.Empty<object>());
            return;
        }

        PropertyInfo pInfo = host.ParentHost.Data.GetType().GetProperty(AutoSetMemberName, flags);
        if (pInfo != null)
        {
            host.Data = pInfo.GetValue(host.ParentHost.Data, Array.Empty<object>());
        }
    }

    public override void run(DynHost host)
    {
        AutoSet(host);
    }
}

[Serializable]
[AttributeUsage(AttributeTargets.Method)]
public class InlineActionDynAttribute : DynAttribute
{
    public string DisplayName;
    public string ToolTip;
}

using System;
using System.Linq;
using System.Reflection;
using AutoWin.DynType;

namespace AutoWin.ReflectionScript;

public sealed class ReflectionScriptAccessPolicyBuilder
{
    private readonly DynHost host;
    private readonly ReflectionScriptAccessPolicy policy;

    private ReflectionScriptAccessPolicyBuilder(DynHost host, ReflectionScriptAccessPolicy policy)
    {
        this.host = host ?? throw new ArgumentNullException(nameof(host));
        this.policy = policy ?? throw new ArgumentNullException(nameof(policy));
    }

    public static ReflectionScriptAccessPolicyBuilder ForForeignHost(DynHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        ReflectionScriptAccessPolicy.SetForeignHost(host);
        return new ReflectionScriptAccessPolicyBuilder(
            host,
            ReflectionScriptExecutionRequestFactory.CreateForeignAccessPolicy());
    }

    public static ReflectionScriptAccessPolicyBuilder ForHost(DynHost host)
    {
        return new ReflectionScriptAccessPolicyBuilder(host, new ReflectionScriptAccessPolicy());
    }

    public ReflectionScriptAccessPolicyBuilder ApproveHostDataPublicRead()
    {
        Type dataType = GetHostPolicyType();
        foreach (DynProperty property in this.host.MyDataClass.Properties)
        {
            if (property.canRead && !property.IsNotDisplayed())
            {
                this.policy.AllowDynMember(dataType, property.Name, ReflectionScriptAccessCapability.Read);
            }
        }

        return this;
    }

    public ReflectionScriptAccessPolicyBuilder ApproveHostDataPublicWrite()
    {
        Type dataType = GetHostPolicyType();
        foreach (DynProperty property in this.host.MyDataClass.Properties)
        {
            if (property.canWrite && !property.IsNotDisplayed())
            {
                this.policy.AllowDynMember(dataType, property.Name, ReflectionScriptAccessCapability.Write);
            }
        }

        return this;
    }

    public ReflectionScriptAccessPolicyBuilder ApproveHostDataPublicReadWrite()
    {
        return ApproveHostDataPublicRead()
            .ApproveHostDataPublicWrite();
    }

    public ReflectionScriptAccessPolicyBuilder ApproveHostDataMethods()
    {
        Type dataType = GetHostPolicyType();
        foreach (DynMethod method in this.host.MyDataClass.Methods)
        {
            if (!method.IsNotDisplayed())
            {
                this.policy.AllowDynMember(dataType, method.Name, ReflectionScriptAccessCapability.Execute);
            }
        }

        return this;
    }

    public ReflectionScriptAccessPolicyBuilder ApprovePeerAccessibleExtensionMembers()
    {
        Type dataType = GetHostPolicyType();
        foreach (DynMember member in this.host.ExtensionMembers.Values)
        {
            if (member.Attributes?.Any(attribute => attribute is PeerAccessibleDynAttribute) == true)
            {
                this.policy.AllowDynExtensionMember(dataType, member.Name, GetDefaultDynMemberCapabilities(member));
            }
        }

        return this;
    }

    public ReflectionScriptAccessPolicyBuilder ApproveExtensionMember(string memberName, ReflectionScriptAccessCapability capabilities)
    {
        this.policy.AllowDynExtensionMember(GetHostPolicyType(), memberName, capabilities);
        return this;
    }

    public ReflectionScriptAccessPolicyBuilder ApproveDynMember(string memberName, ReflectionScriptAccessCapability capabilities)
    {
        this.policy.AllowDynMember(GetHostPolicyType(), memberName, capabilities);
        return this;
    }

    public ReflectionScriptAccessPolicyBuilder ApproveClrMember(MemberInfo member, ReflectionScriptAccessCapability capabilities)
    {
        this.policy.AllowClrMember(member, capabilities);
        return this;
    }

    public ReflectionScriptAccessPolicyBuilder ApproveClrType(Type type, ReflectionScriptAccessCapability capabilities)
    {
        this.policy.AllowClrType(type, capabilities);
        return this;
    }

    public ReflectionScriptAccessPolicyBuilder ApproveAssembly(Assembly assembly)
    {
        this.policy.ApproveAssembly(assembly);
        return this;
    }

    public ReflectionScriptAccessPolicyBuilder ApproveAssemblyName(string assemblyName)
    {
        this.policy.ApproveAssemblyName(assemblyName);
        return this;
    }

    public ReflectionScriptAccessPolicyBuilder ApproveAppLaunch(string appPathOrName)
    {
        this.policy.AllowAppLaunch(appPathOrName);
        return this;
    }

    public ReflectionScriptAccessPolicyBuilder ApproveAppLaunch(
        string appPathOrName,
        ReflectionScriptAppLaunchArgumentMode argumentMode,
        string argumentPrefix = "")
    {
        this.policy.AllowAppLaunch(appPathOrName, argumentMode, argumentPrefix);
        return this;
    }

    public ReflectionScriptAccessPolicyBuilder SetForeignHelperAccess(ReflectionScriptForeignHelperAccess access)
    {
        this.policy.ForeignHelperAccess = access;
        return this;
    }

    public ReflectionScriptAccessPolicyBuilder ApproveForeignHelperAccess(ReflectionScriptForeignHelperAccess access)
    {
        this.policy.ForeignHelperAccess |= access;
        return this;
    }

    public ReflectionScriptAccessPolicy AttachToHost()
    {
        ReflectionScriptAccessPolicy.SetHostAccessPolicy(this.host, this.policy);
        return this.policy;
    }

    public ReflectionScriptAccessPolicy Build()
    {
        return this.policy;
    }

    private Type GetHostPolicyType()
    {
        return this.host.DataType ?? this.host.DefType ?? typeof(object);
    }

    private static ReflectionScriptAccessCapability GetDefaultDynMemberCapabilities(DynMember member)
    {
        return member switch
        {
            DynMethod => ReflectionScriptAccessCapability.Execute | ReflectionScriptAccessCapability.PeerShare,
            DynProperty property when property.canRead && property.canWrite => ReflectionScriptAccessCapability.Read | ReflectionScriptAccessCapability.Write | ReflectionScriptAccessCapability.PeerShare,
            DynProperty property when property.canWrite => ReflectionScriptAccessCapability.Write | ReflectionScriptAccessCapability.PeerShare,
            _ => ReflectionScriptAccessCapability.Read | ReflectionScriptAccessCapability.PeerShare
        };
    }
}


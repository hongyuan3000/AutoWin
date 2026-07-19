using System;
using AutoWin.DynType;

namespace AutoWin.ReflectionScript;

[PeerAccessibleDyn]
public sealed class ReflectionScriptPolicyHelper
{
    private readonly DynHost host;
    private readonly ReflectionScriptContext context;

    public ReflectionScriptPolicyHelper(DynHost host, ReflectionScriptContext context)
    {
        this.host = host ?? new DynHost(new object(), typeof(object));
        this.context = context ?? new ReflectionScriptContext(this.host);
    }

    [PeerAccessibleDyn]
    public bool IsForeignHost
    {
        get
        {
            Require(ReflectionScriptForeignHelperAccess.PolicyInspect, nameof(IsForeignHost));
            return ReflectionScriptAccessPolicy.IsForeignHost(this.host);
        }
    }

    [PeerAccessibleDyn]
    public bool RequireSafeReflectionScriptForForeignExtensionMembers
    {
        get
        {
            Require(ReflectionScriptForeignHelperAccess.PolicyInspect, nameof(RequireSafeReflectionScriptForForeignExtensionMembers));
            return this.context.AccessPolicy.RequireSafeReflectionScriptForForeignExtensionMembers;
        }
    }

    [PeerAccessibleDyn]
    public string ForeignHelperAccess
    {
        get
        {
            Require(ReflectionScriptForeignHelperAccess.PolicyInspect, nameof(ForeignHelperAccess));
            return this.context.AccessPolicy.ForeignHelperAccess.ToString();
        }
    }

    [PeerAccessibleDyn]
    public string ApplyForeignEmExchangeStrict()
    {
        Require(ReflectionScriptForeignHelperAccess.PolicyApply, nameof(ApplyForeignEmExchangeStrict));
        ReflectionScriptAccessPolicy policy = ReflectionScriptExecutionRequestFactory.CreateForeignExtensionMemberExchangeAccessPolicy();
        ReflectionScriptAccessPolicy.SetForeignHost(this.host, isForeign: true);
        ReflectionScriptAccessPolicy.SetHostAccessPolicy(this.host, policy);
        this.context.AccessPolicy = policy;
        return "Applied policy preset: foreign EM exchange strict.";
    }

    internal bool CanUse(ReflectionScriptForeignHelperAccess capability)
    {
        return this.context.AccessPolicy.CanUseForeignHelper(this.host, capability);
    }

    private void Require(ReflectionScriptForeignHelperAccess capability, string memberName)
    {
        if (!this.context.AccessPolicy.CanUseForeignHelper(this.host, capability))
        {
            throw new InvalidOperationException("Access denied: host.policy." + memberName);
        }
    }
}

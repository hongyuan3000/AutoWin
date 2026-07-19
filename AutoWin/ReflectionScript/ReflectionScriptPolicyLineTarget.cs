namespace AutoWin.ReflectionScript;

public sealed class ReflectionScriptPolicyLineTarget
{
    public ReflectionScriptPolicyLineTarget(ReflectionScriptAccessPolicyDynRuleScope scope, string memberName)
    {
        this.Scope = scope;
        this.MemberName = memberName;
    }

    public ReflectionScriptAccessPolicyDynRuleScope Scope { get; }

    public string MemberName { get; }
}

using System;
using System.Collections.Generic;
using System.Linq;

namespace AutoWin.ReflectionScript;

public static class ReflectionScriptPolicyEditorSelectionService
{
    public static ReflectionScriptPolicyLineTarget GetSelectedPolicyLineTarget(IReadOnlyList<string> lines, int lineIndex)
    {
        if (lines is null || lineIndex < 0 || lineIndex >= lines.Count)
        {
            throw new InvalidOperationException("Select a Dyn member line in the Policy view.");
        }

        ReflectionScriptAccessPolicyDynRuleScope scope = GetPolicyLineScope(lines, lineIndex);
        string memberName = ExtractPolicyLineMemberName(lines[lineIndex]);
        return new ReflectionScriptPolicyLineTarget(scope, memberName);
    }

    public static string ExtractPolicyLineMemberName(string line)
    {
        line = line?.Trim() ?? "";
        if (!line.StartsWith("[", StringComparison.Ordinal))
        {
            throw new InvalidOperationException("Select a policy member line, not a section header.");
        }

        if (line.StartsWith("[allowed class]", StringComparison.Ordinal)
            || line.StartsWith("[denied class]", StringComparison.Ordinal))
        {
            throw new InvalidOperationException("Class policy lines are not editable here yet.");
        }

        int markerEnd = line.IndexOf(']');
        if (markerEnd < 0 || markerEnd + 1 >= line.Length)
        {
            throw new InvalidOperationException("Could not read selected policy line.");
        }

        string afterMarker = line[(markerEnd + 1)..].TrimStart();
        int reasonIndex = afterMarker.IndexOf(" - ", StringComparison.Ordinal);
        string memberPart = reasonIndex >= 0 ? afterMarker[..reasonIndex] : afterMarker;
        int returnTypeSeparator = memberPart.LastIndexOf(" : ", StringComparison.Ordinal);
        if (returnTypeSeparator >= 0)
        {
            memberPart = memberPart[..returnTypeSeparator];
        }

        int parameterStart = memberPart.IndexOf('(');
        if (parameterStart >= 0)
        {
            memberPart = memberPart[..parameterStart];
        }

        memberPart = memberPart.Trim();
        if (string.IsNullOrWhiteSpace(memberPart))
        {
            throw new InvalidOperationException("Could not read selected policy member name.");
        }

        return memberPart;
    }

    public static string GetSelectedAppLaunchRule(IReadOnlyList<string> lines, int lineIndex)
    {
        if (lines is null || lineIndex < 0 || lineIndex >= lines.Count)
        {
            throw new InvalidOperationException("Enter an app rule, or select an app launch rule line in the Policy view.");
        }

        string line = lines[lineIndex].Trim();
        const string marker = "[allowed launch]";
        if (!line.StartsWith(marker, StringComparison.Ordinal))
        {
            throw new InvalidOperationException("Enter an app rule, or select an [allowed launch] line in the Policy view.");
        }

        string rule = line[marker.Length..].Trim();
        int argMarkerIndex = rule.IndexOf(" | args:", StringComparison.Ordinal);
        if (argMarkerIndex >= 0)
        {
            rule = rule[..argMarkerIndex].Trim();
        }

        if (string.IsNullOrWhiteSpace(rule))
        {
            throw new InvalidOperationException("Could not read selected app launch rule.");
        }

        return rule;
    }

    private static ReflectionScriptAccessPolicyDynRuleScope GetPolicyLineScope(IReadOnlyList<string> lines, int lineIndex)
    {
        foreach (string rawHeader in lines.Take(lineIndex).Reverse())
        {
            string header = rawHeader.Trim();
            if (header == "this data members")
            {
                return ReflectionScriptAccessPolicyDynRuleScope.DataMember;
            }

            if (header == "host extension members" || header == "host attached/projection members")
            {
                return ReflectionScriptAccessPolicyDynRuleScope.ExtensionMember;
            }

            if (header == "CLR classes")
            {
                break;
            }
        }

        throw new InvalidOperationException("Select a Dyn data, extension, or attached member line in the Policy view.");
    }
}

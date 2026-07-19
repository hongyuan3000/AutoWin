using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace AutoWin.ReflectionScript;

public static class ReflectionScriptReceptorPresenter
{
    public static string FormatOfferHeader(ReflectionScriptExtensionMemberOffer offer)
    {
        if (offer is null)
        {
            return "EM receptor offer not found.";
        }

        return "Offer: " + offer.OfferId
            + Environment.NewLine
            + "Status: " + offer.Status
            + Environment.NewLine
            + "Trials: " + offer.TrialCount
            + " | Last trial: " + FormatOfferTrialSummary(offer)
            + Environment.NewLine
            + "Last decision: " + EmptyAsNone(offer.LastDecisionSummary)
            + Environment.NewLine
            + "Received: " + offer.ReceivedAt.ToLocalTime().ToString("g", CultureInfo.CurrentCulture)
            + Environment.NewLine
            + "Source host id: " + EmptyAsNone(offer.SourceHostId)
            + Environment.NewLine
            + "Source host type: " + EmptyAsNone(offer.SourceHostTypeName)
            + Environment.NewLine
            + "Note: " + EmptyAsNone(offer.Note)
            + Environment.NewLine
            + "Members: " + (offer.Members is null || offer.Members.Count == 0
                ? "(none)"
                : string.Join(", ", offer.Members.Select(member => member.Key)));
    }

    public static string FormatTrialResult(ReflectionScriptExtensionMemberTrialResult result)
    {
        result ??= new ReflectionScriptExtensionMemberTrialResult();
        List<string> lines = new()
        {
            "Trial status: " + (result.Success ? "OK" : "Error"),
            "Imported temporarily: " + result.ImportedCount,
            "Compatibility overrides: " + result.CompatibilityOverrideCount,
            "Skipped incompatible data type: " + result.SkippedIncompatibleDataTypeCount
        };
        if (result.Success)
        {
            lines.Add("Return type: " + result.ReturnTypeName);
            lines.Add("Return value: " + FormatResult(result.ReturnValue));
        }
        else
        {
            lines.Add("Error: " + result.ErrorMessage);
        }

        lines.Add("Host EMs restored after trial.");
        return string.Join(Environment.NewLine, lines);
    }

    private static string FormatOfferTrialSummary(ReflectionScriptExtensionMemberOffer offer)
    {
        if (offer is null)
        {
            return "(none)";
        }

        if (offer.LastTrial is not null)
        {
            return offer.LastTrial.Success
                ? "OK: " + FormatResult(offer.LastTrial.ReturnValue)
                : "Error: " + EmptyAsNone(offer.LastTrial.ErrorMessage);
        }

        return string.IsNullOrWhiteSpace(offer.LastTrialSummary)
            ? "(none)"
            : offer.LastTrialSummary;
    }

    private static string EmptyAsNone(string value)
    {
        return string.IsNullOrWhiteSpace(value) ? "(none)" : value.Trim();
    }

    private static string FormatResult(object value)
    {
        return value is null ? "null" : value.ToString();
    }
}

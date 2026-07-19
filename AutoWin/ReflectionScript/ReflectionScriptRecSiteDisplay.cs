using System;
using System.Globalization;
using System.Linq;
using AutoWin.DynType;

namespace AutoWin.ReflectionScript;

public static class ReflectionScriptRecSiteDisplay
{
    public static string ShortHex(string hex, int length = 16)
    {
        if (string.IsNullOrWhiteSpace(hex))
        {
            return "";
        }

        string normalized = hex.Trim();
        return normalized.Length <= length ? normalized : normalized[..length];
    }

    public static string FormatChangeRatio(double changeRatio)
    {
        if (double.IsNaN(changeRatio) || double.IsInfinity(changeRatio) || changeRatio <= 0)
        {
            return "0%";
        }

        return changeRatio.ToString("P6", CultureInfo.InvariantCulture);
    }

    public static RecSiteDynAttribute GetMemberRecSite(DynMember member)
    {
        return member?.Attributes?
            .OfType<RecSiteDynAttribute>()
            .FirstOrDefault();
    }

    public static RecSiteHistoryEntry[] GetMemberHistory(DynMember member)
    {
        return member?.Attributes?
            .OfType<RecSiteHistoryDynAttribute>()
            .FirstOrDefault()
            ?.Entries ?? [];
    }

    public static string FormatMemberSummary(DynMember member)
    {
        return FormatAttributeSummary(GetMemberRecSite(member));
    }

    public static string FormatAttributeSummary(RecSiteDynAttribute recSite)
    {
        if (recSite is null || string.IsNullOrWhiteSpace(recSite.RecSite))
        {
            return "recsite: none";
        }

        string text = "recsite: " + ShortHex(recSite.RecSite);
        if (!string.IsNullOrWhiteSpace(recSite.ParentRecSite))
        {
            text += " <- " + ShortHex(recSite.ParentRecSite);
        }

        if (!string.IsNullOrWhiteSpace(recSite.ChangeKind))
        {
            text += " | " + recSite.ChangeKind;
        }

        if (recSite.ChangeRatio > 0)
        {
            text += " | " + FormatChangeRatio(recSite.ChangeRatio);
        }

        return text;
    }

    public static string FormatHostSummary(DynHost host)
    {
        return host is null || string.IsNullOrWhiteSpace(host.RecSiteHex)
            ? "host recsite: none"
            : "host recsite: " + ShortHex(host.RecSiteHex);
    }

    public static string FormatHistorySummary(RecSiteHistoryEntry[] entries, int maxEntries = 5)
    {
        RecSiteHistoryEntry[] history = (entries ?? [])
            .Where(entry => entry is not null && !string.IsNullOrWhiteSpace(entry.RecSite))
            .ToArray();
        if (history.Length == 0)
        {
            return "history: none";
        }

        RecSiteHistoryEntry[] visible = history
            .Skip(Math.Max(0, history.Length - Math.Max(1, maxEntries)))
            .ToArray();
        string text = "history: " + history.Length + " step" + (history.Length == 1 ? "" : "s");
        foreach (RecSiteHistoryEntry entry in visible)
        {
            text += Environment.NewLine
                + "- "
                + ShortHex(entry.RecSite)
                + (string.IsNullOrWhiteSpace(entry.ParentRecSite) ? "" : " <- " + ShortHex(entry.ParentRecSite))
                + (string.IsNullOrWhiteSpace(entry.ChangeKind) ? "" : " | " + entry.ChangeKind)
                + (entry.ChangeRatio > 0 ? " | " + FormatChangeRatio(entry.ChangeRatio) : "");
        }

        return text;
    }
}

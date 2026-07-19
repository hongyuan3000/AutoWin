using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using AutoWin.DynType;

namespace AutoWin.ReflectionScript;

public static class ReflectionScriptRecSite
{
    public const int RecSiteLength = 16;

    public const int MutableByteLength = 8;

    public const int LineageByteOffset = 8;

    public const string DefaultChangeKind = "Unknown";

    public const int DefaultHistoryLimit = 64;

    private const double MovedContentWeight = 0.25;

    private const double MovedContentDetectionThreshold = 1.0 / 64.0;

    private const int MaxMovedContentDetectionSpanLength = 250_000;

    public static byte[] CreateNew()
    {
        byte[] recSite = new byte[RecSiteLength];
        RandomNumberGenerator.Fill(recSite);
        return recSite;
    }

    public static RecSiteDynAttribute CreateNewAttribute()
    {
        return new RecSiteDynAttribute(FormatHex(CreateNew()), changeKind: "Create");
    }

    public static RecSiteDynAttribute CreateNewAttribute(string seed)
    {
        return new RecSiteDynAttribute(FormatHex(CreateNewFromSeed(seed)), changeKind: "Create");
    }

    public static RecSiteDynAttribute DeriveAttribute(
        RecSiteDynAttribute existing,
        string oldSource,
        string newSource,
        string oldHashHex,
        string newHashHex,
        string changeKind)
    {
        if (existing is null)
        {
            return CreateNewAttribute();
        }

        byte[] parent = ParseHex(existing.RecSite);
        double changeRatio = EstimateNormalizedSourceChangeRatio(oldSource, newSource);
        byte[] child = Derive(
            parent,
            oldHashHex,
            newHashHex,
            changeRatio,
            string.IsNullOrWhiteSpace(changeKind) ? "ScriptCodeEdit" : changeKind);

        return new RecSiteDynAttribute(
            FormatHex(child),
            FormatHex(parent),
            changeRatio,
            string.IsNullOrWhiteSpace(changeKind) ? "ScriptCodeEdit" : changeKind);
    }

    public static RecSiteHistoryEntry CreateHistoryEntry(RecSiteDynAttribute recSite)
    {
        return recSite is null
            ? null
            : new RecSiteHistoryEntry(
                recSite.RecSite,
                recSite.ParentRecSite,
                recSite.ChangeRatio,
                recSite.ChangeKind);
    }

    public static RecSiteHistoryDynAttribute AppendHistory(
        IEnumerable<RecSiteHistoryEntry> existingEntries,
        RecSiteDynAttribute recSite,
        int historyLimit = DefaultHistoryLimit)
    {
        List<RecSiteHistoryEntry> entries = (existingEntries ?? [])
            .Where(entry => entry is not null && !string.IsNullOrWhiteSpace(entry.RecSite))
            .ToList();
        RecSiteHistoryEntry next = CreateHistoryEntry(recSite);
        if (next is not null
            && !entries.Any(entry => string.Equals(entry.RecSite, next.RecSite, StringComparison.OrdinalIgnoreCase)))
        {
            entries.Add(next);
        }

        int limit = Math.Max(1, historyLimit);
        if (entries.Count > limit)
        {
            entries = entries.Skip(entries.Count - limit).ToList();
        }

        return new RecSiteHistoryDynAttribute(entries.ToArray());
    }

    public static byte[] Derive(
        byte[] parentRecSite,
        string oldIdentity,
        string newIdentity,
        double changeRatio,
        string changeKind)
    {
        byte[] parent = Normalize(parentRecSite);
        byte[] child = parent.ToArray();
        double ratio = Math.Clamp(double.IsNaN(changeRatio) || double.IsInfinity(changeRatio) ? 1 : changeRatio, 0, 1);
        if (ratio <= 0 && string.Equals(oldIdentity ?? "", newIdentity ?? "", StringComparison.Ordinal))
        {
            return child;
        }

        byte[] seed = CreateSeed(parent, oldIdentity, newIdentity, changeKind, ratio);
        ApplyBaseEightCascade(child, seed, ratio);
        return child;
    }

    public static byte[] DeriveHostRecSite(
        byte[] parentRecSite,
        string oldInventorySnapshot,
        string newInventorySnapshot,
        string changeKind)
    {
        double changeRatio = EstimateTextChangeRatio(oldInventorySnapshot, newInventorySnapshot);
        return Derive(parentRecSite, oldInventorySnapshot, newInventorySnapshot, changeRatio, changeKind);
    }

    public static bool TryUpdateHostRecSiteForExtensionMemberChange(
        DynHost host,
        string oldInventorySnapshot,
        string changeKind)
    {
        if (host is null)
        {
            return false;
        }

        string newInventorySnapshot = CreateHostInventorySnapshot(host);
        if (string.Equals(oldInventorySnapshot ?? "", newInventorySnapshot, StringComparison.Ordinal))
        {
            return false;
        }

        string kind = string.IsNullOrWhiteSpace(changeKind) ? "HostExtensionMemberInventory" : changeKind;
        double changeRatio = EstimateTextChangeRatio(oldInventorySnapshot, newInventorySnapshot);
        byte[] parent = host.RecSite;
        byte[] next = Derive(
            parent,
            oldInventorySnapshot ?? "",
            newInventorySnapshot,
            changeRatio,
            kind);
        host.SetRecSite(next, FormatHex(parent), changeRatio, kind);
        return true;
    }

    public static string CreateHostInventorySnapshot(DynHost host)
    {
        if (host?.ExtensionMembers is null)
        {
            return "";
        }

        StringBuilder text = new();
        foreach (KeyValuePair<string, DynMember> item in host.ExtensionMembers.OrderBy(item => item.Key, StringComparer.Ordinal))
        {
            string kind = item.Value switch
            {
                ReflectionScriptDynProperty property when property.IsStored => "stored-property",
                ReflectionScriptDynProperty => "property",
                ReflectionScriptDynMethod => "method",
                DynProperty => "dyn-property",
                DynMethod => "dyn-method",
                _ => "member"
            };
            string fingerprint = item.Value is ReflectionScriptDynProperty or ReflectionScriptDynMethod
                ? ReflectionScriptFingerprint.GetOrCreate(item.Value).CombinedFingerprintHex
                : "";
            string signature = item.Value is null
                ? ""
                : ReflectionScriptDynMemberFormatter.FormatSignature(item.Value, type => type.FullName ?? type.Name);
            string recSite = item.Value?.Attributes?.OfType<RecSiteDynAttribute>().FirstOrDefault()?.RecSite ?? "";
            string storedValue = item.Value is ReflectionScriptDynProperty { IsStored: true } storedProperty
                ? Convert.ToString(storedProperty.Value, CultureInfo.InvariantCulture) ?? ""
                : "";
            text.Append(item.Key)
                .Append('|')
                .Append(kind)
                .Append('|')
                .Append(signature)
                .Append('|')
                .Append(fingerprint)
                .Append('|')
                .Append(storedValue)
                .Append('|')
                .Append(recSite)
                .AppendLine();
        }

        return text.ToString();
    }

    public static double EstimateNormalizedSourceChangeRatio(string oldSource, string newSource)
    {
        return EstimateTextChangeRatio(
            ReflectionScriptFingerprint.NormalizeSource(oldSource),
            ReflectionScriptFingerprint.NormalizeSource(newSource));
    }

    public static double EstimateTextChangeRatio(string oldText, string newText)
    {
        string oldValue = oldText ?? "";
        string newValue = newText ?? "";
        if (string.Equals(oldValue, newValue, StringComparison.Ordinal))
        {
            return 0;
        }

        int commonPrefix = 0;
        int maxPrefix = Math.Min(oldValue.Length, newValue.Length);
        while (commonPrefix < maxPrefix && oldValue[commonPrefix] == newValue[commonPrefix])
        {
            commonPrefix++;
        }

        int oldSuffix = oldValue.Length - 1;
        int newSuffix = newValue.Length - 1;
        int commonSuffix = 0;
        while (oldSuffix >= commonPrefix
            && newSuffix >= commonPrefix
            && oldValue[oldSuffix] == newValue[newSuffix])
        {
            oldSuffix--;
            newSuffix--;
            commonSuffix++;
        }

        int oldChangedLength = Math.Max(0, oldValue.Length - commonPrefix - commonSuffix);
        int newChangedLength = Math.Max(0, newValue.Length - commonPrefix - commonSuffix);
        int changedLength = Math.Max(1, Math.Max(oldChangedLength, newChangedLength));
        changedLength = EstimateMovedAwareChangedLength(
            oldValue,
            newValue,
            commonPrefix,
            oldChangedLength,
            newChangedLength,
            changedLength);
        int denominator = Math.Max(1, Math.Max(oldValue.Length, newValue.Length));
        return Math.Min(1, (double)changedLength / denominator);
    }

    private static int EstimateMovedAwareChangedLength(
        string oldValue,
        string newValue,
        int commonPrefix,
        int oldChangedLength,
        int newChangedLength,
        int fallbackChangedLength)
    {
        int denominator = Math.Max(1, Math.Max(oldValue.Length, newValue.Length));
        if ((double)fallbackChangedLength / denominator < MovedContentDetectionThreshold
            || oldChangedLength <= 0
            || newChangedLength <= 0
            || Math.Max(oldChangedLength, newChangedLength) > MaxMovedContentDetectionSpanLength)
        {
            return fallbackChangedLength;
        }

        string oldChanged = oldValue.Substring(commonPrefix, oldChangedLength);
        string newChanged = newValue.Substring(commonPrefix, newChangedLength);
        int oldInformativeLength = CountInformativeLineLength(oldChanged);
        int newInformativeLength = CountInformativeLineLength(newChanged);
        if (oldInformativeLength == 0 || newInformativeLength == 0)
        {
            return fallbackChangedLength;
        }

        int commonInformativeLength = CountCommonInformativeLineLength(oldChanged, newChanged);
        if (commonInformativeLength == 0)
        {
            return fallbackChangedLength;
        }

        int unmatchedLength = Math.Max(
            0,
            Math.Max(oldInformativeLength, newInformativeLength) - commonInformativeLength);
        int movedWeightedLength = (int)Math.Ceiling(commonInformativeLength * MovedContentWeight);
        int movedAwareLength = Math.Max(1, unmatchedLength + movedWeightedLength);
        return Math.Min(fallbackChangedLength, movedAwareLength);
    }

    private static int CountCommonInformativeLineLength(string oldChanged, string newChanged)
    {
        Dictionary<string, (int Count, int WeightedLength)> oldLines = BuildInformativeLineCounts(oldChanged);
        if (oldLines.Count == 0)
        {
            return 0;
        }

        int commonLength = 0;
        foreach (KeyValuePair<string, (int Count, int WeightedLength)> item in BuildInformativeLineCounts(newChanged))
        {
            if (!oldLines.TryGetValue(item.Key, out (int Count, int WeightedLength) oldItem))
            {
                continue;
            }

            int commonCount = Math.Min(oldItem.Count, item.Value.Count);
            if (commonCount > 0)
            {
                commonLength += commonCount * item.Value.WeightedLength;
            }
        }

        return commonLength;
    }

    private static int CountInformativeLineLength(string text)
    {
        return BuildInformativeLineCounts(text)
            .Sum(item => item.Value.Count * item.Value.WeightedLength);
    }

    private static Dictionary<string, (int Count, int WeightedLength)> BuildInformativeLineCounts(string text)
    {
        Dictionary<string, (int Count, int WeightedLength)> counts = new(StringComparer.Ordinal);
        foreach (string rawLine in (text ?? "").Replace("\r\n", "\n").Replace('\r', '\n').Split('\n'))
        {
            string line = rawLine.Trim();
            if (!IsInformativeLine(line))
            {
                continue;
            }

            int weightedLength = Math.Max(1, line.Length + 1);
            if (counts.TryGetValue(line, out (int Count, int WeightedLength) existing))
            {
                counts[line] = (existing.Count + 1, existing.WeightedLength);
            }
            else
            {
                counts[line] = (1, weightedLength);
            }
        }

        return counts;
    }

    private static bool IsInformativeLine(string line)
    {
        if (line.Length < 3)
        {
            return false;
        }

        return line.Any(char.IsLetterOrDigit);
    }

    public static string FormatHex(byte[] recSite)
    {
        return Convert.ToHexString(Normalize(recSite));
    }

    public static byte[] ParseHex(string hex)
    {
        if (string.IsNullOrWhiteSpace(hex))
        {
            return new byte[RecSiteLength];
        }

        try
        {
            return Normalize(Convert.FromHexString(hex.Trim()));
        }
        catch (FormatException)
        {
            return new byte[RecSiteLength];
        }
    }

    private static byte[] CreateNewFromSeed(string seed)
    {
        return Normalize(SHA256.HashData(Encoding.UTF8.GetBytes(seed ?? "")));
    }

    private static byte[] Normalize(byte[] recSite)
    {
        byte[] normalized = new byte[RecSiteLength];
        if (recSite is not null)
        {
            Array.Copy(recSite, normalized, Math.Min(recSite.Length, RecSiteLength));
        }

        return normalized;
    }

    private static void ApplyBaseEightCascade(byte[] recSite, byte[] seed, double changeRatio)
    {
        if (changeRatio <= 0)
        {
            return;
        }

        for (int exponent = 1; exponent <= MutableByteLength; exponent++)
        {
            double scaled = changeRatio * Math.Pow(8, exponent);
            if (scaled < 1)
            {
                continue;
            }

            int bitCount = Math.Clamp((int)Math.Floor(scaled), 1, 8);
            int pivotByte = MutableByteLength - exponent;
            for (int byteIndex = 0; byteIndex < pivotByte; byteIndex++)
            {
                MutateWholeByte(recSite, byteIndex, seed, exponent, byteIndex);
            }

            MutateBits(recSite, pivotByte, bitCount, seed, exponent);
            CascadeHigherBytes(recSite, pivotByte + 1, bitCount, seed, exponent);
            return;
        }

        MutateBits(recSite, 0, 1, seed, MutableByteLength + 1);
    }

    private static void CascadeHigherBytes(byte[] recSite, int startByte, int numerator, byte[] seed, int exponent)
    {
        int chanceNumerator = Math.Clamp(numerator, 1, 8);
        for (int byteIndex = startByte; byteIndex < MutableByteLength; byteIndex++)
        {
            if (!DeterministicChance(seed, exponent, byteIndex, chanceNumerator, 8))
            {
                return;
            }

            MutateBits(recSite, byteIndex, 1, seed, exponent + byteIndex + 17);
            chanceNumerator = 1;
        }
    }

    private static void MutateWholeByte(byte[] recSite, int byteIndex, byte[] seed, int exponent, int salt)
    {
        byte delta = RandomByte(seed, exponent, salt);
        if (delta == 0)
        {
            delta = 1;
        }

        recSite[byteIndex] ^= delta;
    }

    private static void MutateBits(byte[] recSite, int byteIndex, int bitCount, byte[] seed, int exponent)
    {
        bool[] selected = new bool[8];
        int selectedCount = 0;
        int offset = 0;
        while (selectedCount < bitCount && selectedCount < 8)
        {
            int bit = RandomByte(seed, exponent, byteIndex * 31 + offset) % 8;
            offset++;
            if (selected[bit])
            {
                continue;
            }

            selected[bit] = true;
            recSite[byteIndex] ^= (byte)(1 << bit);
            selectedCount++;
        }
    }

    private static bool DeterministicChance(byte[] seed, int exponent, int byteIndex, int numerator, int denominator)
    {
        int roll = RandomByte(seed, exponent, byteIndex * 67 + 11) % denominator;
        return roll < numerator;
    }

    private static byte RandomByte(byte[] seed, int exponent, int salt)
    {
        byte[] saltBytes = Encoding.UTF8.GetBytes(exponent.ToString(CultureInfo.InvariantCulture) + ":" + salt.ToString(CultureInfo.InvariantCulture));
        byte[] input = new byte[seed.Length + saltBytes.Length];
        Array.Copy(seed, input, seed.Length);
        Array.Copy(saltBytes, 0, input, seed.Length, saltBytes.Length);
        return SHA256.HashData(input)[0];
    }

    private static byte[] CreateSeed(
        byte[] parentRecSite,
        string oldIdentity,
        string newIdentity,
        string changeKind,
        double changeRatio)
    {
        string text = FormatHex(parentRecSite)
            + "|"
            + (oldIdentity ?? "")
            + "|"
            + (newIdentity ?? "")
            + "|"
            + (changeKind ?? DefaultChangeKind)
            + "|"
            + changeRatio.ToString("R", CultureInfo.InvariantCulture);
        return SHA256.HashData(Encoding.UTF8.GetBytes(text));
    }
}

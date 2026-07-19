using System;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using AutoWin.DynType;

namespace AutoWin.ReflectionScript;

public static class ReflectionScriptFingerprint
{
    public const string DefaultNormalizationVersion = "rs-source-sha256-v2";

    public static ReflectionScriptFingerprintDynAttribute Create(string source)
    {
        string normalizedSource = NormalizeSource(source);
        byte[] sourceHash = SHA256.HashData(Encoding.UTF8.GetBytes(normalizedSource));
        return new ReflectionScriptFingerprintDynAttribute(
            sourceHash,
            DefaultNormalizationVersion);
    }

    public static ReflectionScriptFingerprintDynAttribute GetOrCreate(DynMember member)
    {
        ReflectionScriptFingerprintDynAttribute existing = member?.Attributes?
            .OfType<ReflectionScriptFingerprintDynAttribute>()
            .FirstOrDefault();
        if (existing is not null)
        {
            return existing;
        }

        return Create(GetSource(member));
    }

    public static bool SameFingerprint(DynMember first, DynMember second)
    {
        ReflectionScriptFingerprintDynAttribute firstFingerprint = GetOrCreate(first);
        ReflectionScriptFingerprintDynAttribute secondFingerprint = GetOrCreate(second);
        return firstFingerprint.CombinedFingerprint.SequenceEqual(secondFingerprint.CombinedFingerprint);
    }

    public static string FormatShort(DynMember member)
    {
        ReflectionScriptFingerprintDynAttribute fingerprint = GetOrCreate(member);
        string hex = fingerprint.CombinedFingerprintHex;
        return hex.Length <= 16 ? hex : hex[..16];
    }

    public static string NormalizeSource(string source)
    {
        string text = (source ?? "").Replace("\r\n", "\n").Replace('\r', '\n').Trim();
        text = Regex.Replace(text, @"[ \t]+", " ");
        text = Regex.Replace(text, @" *\n *", "\n");
        return text;
    }

    private static string GetSource(DynMember member)
    {
        return member switch
        {
            ReflectionScriptDynProperty property => property.IsStored ? "" : property.Source,
            ReflectionScriptDynMethod method => method.Source,
            _ => member?.Attributes?.OfType<ReflectionScriptSourceDynAttribute>().FirstOrDefault()?.Source ?? ""
        };
    }
}

using System;
using System.Collections.Generic;
using System.Linq;

namespace AutoWin.ReflectionScript;

public sealed class ReflectionScriptExtensionMemberMainForkAmbiguity
{
    public ReflectionScriptExtensionMemberMainForkAmbiguity(string rootName, string[] matches)
    {
        this.RootName = rootName ?? "";
        this.Matches = matches ?? [];
    }

    public string RootName { get; }

    public string[] Matches { get; }
}

public sealed class ReflectionScriptExtensionMemberIdentity
{
    public const string MinorSeparator = "__";

    private ReflectionScriptExtensionMemberIdentity(
        string key,
        string rootName,
        string minor,
        bool hasMinorPart)
    {
        this.Key = key ?? "";
        this.RootName = rootName ?? "";
        this.Minor = minor ?? "";
        this.HasMinorPart = hasMinorPart;
    }

    public string Key { get; }

    public string RootName { get; }

    public string Minor { get; }

    public bool HasMinorPart { get; }

    public string MinorKey => this.HasMinorPart
        ? this.RootName + MinorSeparator + this.Minor
        : this.RootName;

    public string DependencyStem => this.MinorKey;

    public bool IsRootOnly => !this.HasMinorPart;

    public bool IsMainFork => !this.HasMinorPart;

    public bool IsMinorStem => this.HasMinorPart;

    public static ReflectionScriptExtensionMemberIdentity Parse(string key)
    {
        key ??= "";
        string root = key;
        string minor = "";
        bool hasMinorPart = false;
        int minorIndex = key.IndexOf(MinorSeparator, StringComparison.Ordinal);
        if (minorIndex >= 0)
        {
            hasMinorPart = true;
            root = key[..minorIndex];
            minor = key[(minorIndex + MinorSeparator.Length)..];
        }

        return new ReflectionScriptExtensionMemberIdentity(
            key,
            root,
            minor,
            hasMinorPart);
    }

    public static bool TryParse(string key, out ReflectionScriptExtensionMemberIdentity identity, out string errorMessage)
    {
        identity = null;
        if (!TryValidateMemberName(key, out errorMessage))
        {
            return false;
        }

        identity = Parse(key);
        return true;
    }

    public static bool TryResolveSingle(
        IEnumerable<string> keys,
        string dependencyName,
        out string resolvedKey,
        out string[] matches)
    {
        resolvedKey = "";
        string[] keyArray = (keys ?? []).Where(key => !string.IsNullOrWhiteSpace(key)).ToArray();
        if (keyArray.Any(key => string.Equals(key, dependencyName, StringComparison.Ordinal)))
        {
            resolvedKey = dependencyName ?? "";
            matches = [resolvedKey];
            return true;
        }

        matches = keyArray
            .Where(key => Parse(key).MatchesDependency(dependencyName))
            .OrderBy(key => key, StringComparer.Ordinal)
            .ToArray();
        if (matches.Length == 1)
        {
            resolvedKey = matches[0];
            return true;
        }

        return false;
    }

    public static ReflectionScriptExtensionMemberMainForkAmbiguity[] FindAmbiguousMainForks(IEnumerable<string> keys)
    {
        string[] keyArray = (keys ?? [])
            .Where(key => !string.IsNullOrWhiteSpace(key))
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        return keyArray
            .Select(Parse)
            .Where(identity => identity.IsMainFork)
            .GroupBy(identity => identity.RootName, StringComparer.Ordinal)
            .Select(group =>
            {
                string rootName = group.Key;
                TryResolveSingle(keyArray, rootName, out _, out string[] matches);
                return new ReflectionScriptExtensionMemberMainForkAmbiguity(rootName, matches);
            })
            .Where(group => group.Matches.Length > 1)
            .OrderBy(group => group.RootName, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    public static bool TryCreateForkName(
        string key,
        string forkName,
        out string newName,
        out string errorMessage)
    {
        newName = "";
        errorMessage = null;
        ReflectionScriptExtensionMemberIdentity identity = Parse(key);
        if (!identity.IsMainFork)
        {
            errorMessage = "Only main-fork EM names can be reclassified to a fork.";
            return false;
        }

        string normalizedForkName = (forkName ?? "").Trim();
        if (normalizedForkName.Length == 0)
        {
            errorMessage = "Fork name is required.";
            return false;
        }

        if (normalizedForkName.Contains(MinorSeparator, StringComparison.Ordinal)
            || normalizedForkName.Contains('.')
            || normalizedForkName.Contains('[')
            || normalizedForkName.Contains(']')
            || normalizedForkName.Any(char.IsWhiteSpace))
        {
            errorMessage = "Fork name cannot contain whitespace, '.', '[', ']', or '__'.";
            return false;
        }

        newName = identity.RootName + MinorSeparator + normalizedForkName;
        return true;
    }

    public static bool TryValidateMemberName(string name, out string errorMessage)
    {
        errorMessage = null;
        string trimmed = (name ?? "").Trim();
        if (trimmed.Length == 0)
        {
            errorMessage = "Member name is required.";
            return false;
        }

        if (!string.Equals(trimmed, name, StringComparison.Ordinal))
        {
            errorMessage = "Member name cannot start or end with whitespace.";
            return false;
        }

        if (trimmed.Contains('.')
            || trimmed.Contains('[')
            || trimmed.Contains(']')
            || trimmed.Any(char.IsWhiteSpace))
        {
            errorMessage = "Member name cannot contain whitespace, '.', '[', or ']'.";
            return false;
        }

        ReflectionScriptExtensionMemberIdentity identity = Parse(trimmed);
        if (string.IsNullOrWhiteSpace(identity.RootName))
        {
            errorMessage = "Member identity root name is required.";
            return false;
        }

        if (identity.HasMinorPart && string.IsNullOrWhiteSpace(identity.Minor))
        {
            errorMessage = "Member identity fork name after '__' is required.";
            return false;
        }

        if (identity.Minor.Contains(MinorSeparator, StringComparison.Ordinal))
        {
            errorMessage = "Member identity fork name cannot contain '__'.";
            return false;
        }

        return true;
    }

    public bool MatchesDependency(string dependencyName)
    {
        ReflectionScriptExtensionMemberIdentity dependency = Parse(dependencyName);
        if (string.Equals(this.Key, dependency.Key, StringComparison.Ordinal))
        {
            return true;
        }

        if (dependency.HasMinorPart)
        {
            return string.Equals(this.MinorKey, dependency.MinorKey, StringComparison.Ordinal);
        }

        return this.IsMainFork
            && string.Equals(this.RootName, dependency.RootName, StringComparison.Ordinal);
    }
}

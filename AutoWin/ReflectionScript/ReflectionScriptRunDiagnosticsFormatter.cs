using System;
using System.Collections.Generic;
using System.Linq;
using AutoWin.DynType;

namespace AutoWin.ReflectionScript;

public sealed class ReflectionScriptRunDiagnosticsInput
{
    public ReflectionScriptResult Result { get; init; }

    public long ElapsedMilliseconds { get; init; }

    public long SetupElapsedMilliseconds { get; init; }

    public ReflectionScriptExecutionBudget ExecutionBudget { get; init; }

    public DynHost Host { get; init; }

    public string ExecutionMode { get; init; }

    public string CurrentExtensionMemberKey { get; init; }

    public IReadOnlyDictionary<string, object> VariablesBefore { get; init; } = new Dictionary<string, object>();

    public IReadOnlyDictionary<string, object> VariablesAfter { get; init; } = new Dictionary<string, object>();

    public IReadOnlyDictionary<string, string> ExtensionMembersBefore { get; init; } = new Dictionary<string, string>();

    public IReadOnlyDictionary<string, string> ExtensionMembersAfter { get; init; } = new Dictionary<string, string>();

    public IReadOnlyDictionary<Guid, ReflectionScriptReceptorOfferSnapshot> ReceptorOffersBefore { get; init; } =
        new Dictionary<Guid, ReflectionScriptReceptorOfferSnapshot>();

    public IReadOnlyDictionary<Guid, ReflectionScriptReceptorOfferSnapshot> ReceptorOffersAfter { get; init; } =
        new Dictionary<Guid, ReflectionScriptReceptorOfferSnapshot>();

    public IReadOnlyList<string> PrintOutput { get; init; } = Array.Empty<string>();

    public int ReceptorImportableCount { get; init; }

    public int ReceptorTrialableCount { get; init; }

    public int ReceptorTrialableWithOverrideCount { get; init; }

    public int RunResultCount { get; init; }

    public int RunResultMaxResults { get; init; }

    public bool AddReturnToRunResult { get; init; }

    public bool AddedRunResult { get; init; }

    public bool IsTestValueError { get; init; }
}

public static class ReflectionScriptRunDiagnosticsFormatter
{
    public static string Format(ReflectionScriptRunDiagnosticsInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        ReflectionScriptResult result = input.Result ?? new ReflectionScriptResult { Success = false, ErrorMessage = "No result." };
        IReadOnlyDictionary<string, object> variablesBefore = input.VariablesBefore ?? new Dictionary<string, object>();
        IReadOnlyDictionary<string, object> variablesAfter = input.VariablesAfter ?? new Dictionary<string, object>();
        IReadOnlyDictionary<string, string> extensionMembersBefore = input.ExtensionMembersBefore ?? new Dictionary<string, string>();
        IReadOnlyDictionary<string, string> extensionMembersAfter = input.ExtensionMembersAfter ?? new Dictionary<string, string>();
        IReadOnlyDictionary<Guid, ReflectionScriptReceptorOfferSnapshot> receptorOffersBefore =
            input.ReceptorOffersBefore ?? new Dictionary<Guid, ReflectionScriptReceptorOfferSnapshot>();
        IReadOnlyDictionary<Guid, ReflectionScriptReceptorOfferSnapshot> receptorOffersAfter =
            input.ReceptorOffersAfter ?? new Dictionary<Guid, ReflectionScriptReceptorOfferSnapshot>();

        string[] createdVariables = variablesAfter.Keys
            .Where(name => !variablesBefore.ContainsKey(name))
            .OrderBy(name => name, StringComparer.OrdinalIgnoreCase)
            .ToArray();
        string[] updatedVariables = variablesAfter
            .Where(variable => variablesBefore.TryGetValue(variable.Key, out object beforeValue)
                && !Equals(beforeValue, variable.Value))
            .Select(variable => variable.Key)
            .OrderBy(name => name, StringComparer.OrdinalIgnoreCase)
            .ToArray();
        string[] createdExtensionMembers = GetCreatedExtensionMemberKeys(extensionMembersBefore, extensionMembersAfter);
        string[] updatedExtensionMembers = extensionMembersAfter
            .Where(member => extensionMembersBefore.TryGetValue(member.Key, out string beforeFingerprint)
                && !string.Equals(beforeFingerprint, member.Value, StringComparison.Ordinal))
            .Select(member => member.Key)
            .OrderBy(name => name, StringComparer.OrdinalIgnoreCase)
            .ToArray();
        string[] removedExtensionMembers = extensionMembersBefore.Keys
            .Where(name => !extensionMembersAfter.ContainsKey(name))
            .OrderBy(name => name, StringComparer.OrdinalIgnoreCase)
            .ToArray();
        Guid[] receivedReceptorOffers = receptorOffersAfter.Keys
            .Where(id => !receptorOffersBefore.ContainsKey(id))
            .OrderBy(id => id)
            .ToArray();
        Guid[] updatedReceptorOffers = receptorOffersAfter
            .Where(pair => receptorOffersBefore.TryGetValue(pair.Key, out ReflectionScriptReceptorOfferSnapshot before)
                && !before.Equals(pair.Value))
            .Select(pair => pair.Key)
            .OrderBy(id => id)
            .ToArray();
        Guid[] acceptedReceptorOffers = updatedReceptorOffers
            .Where(id => receptorOffersAfter[id].Status == ReflectionScriptExtensionMemberOfferStatus.Accepted)
            .ToArray();
        Guid[] rejectedReceptorOffers = updatedReceptorOffers
            .Where(id => receptorOffersAfter[id].Status == ReflectionScriptExtensionMemberOfferStatus.Rejected)
            .ToArray();
        Guid[] removedReceptorOffers = receptorOffersBefore.Keys
            .Where(id => !receptorOffersAfter.ContainsKey(id))
            .OrderBy(id => id)
            .ToArray();

        List<string> lines = new()
        {
            "Status: " + (result.Success ? "OK" : input.IsTestValueError ? "Test values error" : "Error"),
            "Time: " + input.ElapsedMilliseconds + " ms"
                + (input.SetupElapsedMilliseconds > 0 && !input.IsTestValueError ? " (+ test values " + input.SetupElapsedMilliseconds + " ms)" : ""),
            "Mode: " + (string.IsNullOrWhiteSpace(input.ExecutionMode) ? "local" : input.ExecutionMode),
            "Budget: " + FormatExecutionBudget(input.ExecutionBudget),
            "Host: " + FormatTypeName(input.Host?.DataType),
            "EM: " + (string.IsNullOrWhiteSpace(input.CurrentExtensionMemberKey) ? "(none)" : input.CurrentExtensionMemberKey),
            "RunResult: " + FormatRunResultPublishStatus(input, result)
        };

        if (result.Success)
        {
            lines.Add("Return type: " + FormatTypeName(result.ReturnValue?.GetType()));
            lines.Add("Return value: " + FormatResult(result.ReturnValue));
        }
        else
        {
            ReflectionScriptError error = ReflectionScriptError.FromResult(result, input.Host);
            lines.Add("Error kind: " + error.Kind + " (" + error.Code + ")");
            if (!string.IsNullOrWhiteSpace(error.MemberName))
            {
                lines.Add("Error member: " + error.MemberName);
            }

            if (!string.IsNullOrWhiteSpace(result.ErrorLocation))
            {
                lines.Add("Error location: " + result.ErrorLocation);
            }

            lines.Add("Error: " + result.ErrorMessage);
        }

        if (input.PrintOutput?.Count > 0)
        {
            lines.Add("Print:");
            lines.AddRange(input.PrintOutput);
        }

        lines.Add("Variables created: " + FormatNameList(createdVariables));
        lines.Add("Variables updated: " + FormatNameList(updatedVariables));
        lines.Add("EMs created: " + FormatNameList(createdExtensionMembers));
        lines.Add("EMs updated: " + FormatNameList(updatedExtensionMembers));
        lines.Add("EMs removed: " + FormatNameList(removedExtensionMembers));
        lines.Add(
            "Receptor pending usable: importable="
            + input.ReceptorImportableCount
            + ", trialable="
            + input.ReceptorTrialableCount
            + ", trialable with override="
            + input.ReceptorTrialableWithOverrideCount);
        lines.Add("Receptor offers received: " + FormatOfferSnapshotList(receivedReceptorOffers, receptorOffersAfter));
        lines.Add("Receptor offers updated: " + FormatOfferSnapshotList(updatedReceptorOffers, receptorOffersAfter));
        lines.Add("Receptor offers accepted: " + FormatOfferSnapshotList(acceptedReceptorOffers, receptorOffersAfter));
        lines.Add("Receptor offers rejected: " + FormatOfferSnapshotList(rejectedReceptorOffers, receptorOffersAfter));
        lines.Add("Receptor offers removed: " + FormatOfferSnapshotList(removedReceptorOffers, receptorOffersBefore));
        if (createdExtensionMembers.Length == 1)
        {
            lines.Add("Selected EM: " + createdExtensionMembers[0]);
        }

        return string.Join(Environment.NewLine, lines);
    }

    public static string FormatExecutionBudget(ReflectionScriptExecutionBudget budget)
    {
        budget ??= ReflectionScriptExecutionBudget.Default;
        string time = budget.MaxRunTime is TimeSpan maxRunTime
            ? maxRunTime.TotalMilliseconds.ToString("0", System.Globalization.CultureInfo.InvariantCulture) + " ms"
            : "unlimited time";
        string instructions = budget.MaxInstructionCount is int maxInstructionCount
            ? maxInstructionCount + " steps"
            : "unlimited steps";
        string prompts = budget.AllowUserPrompt ? "prompts allowed" : "prompts blocked";
        string capsLock = budget.CapsLockSuspension ? "CapsLock suspension" : "no CapsLock suspension";
        return time + ", " + instructions + ", " + prompts + ", " + capsLock;
    }

    public static string[] GetCreatedExtensionMemberKeys(
        IReadOnlyDictionary<string, string> extensionMembersBefore,
        IReadOnlyDictionary<string, string> extensionMembersAfter)
    {
        extensionMembersBefore ??= new Dictionary<string, string>();
        extensionMembersAfter ??= new Dictionary<string, string>();
        return extensionMembersAfter.Keys
            .Where(name => !extensionMembersBefore.ContainsKey(name))
            .OrderBy(name => name, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    private static string FormatRunResultPublishStatus(ReflectionScriptRunDiagnosticsInput input, ReflectionScriptResult result)
    {
        string countText = input.RunResultCount
            + " / "
            + input.RunResultMaxResults;
        if (input.AddedRunResult)
        {
            return "added to shared clipboard (" + countText + ")";
        }

        if (input.IsTestValueError)
        {
            return "not added; test values failed (" + countText + ")";
        }

        if (result?.Success != true)
        {
            return "not added; run failed (" + countText + ")";
        }

        if (!input.AddReturnToRunResult)
        {
            return "not added; disabled (" + countText + ")";
        }

        return "not added (" + countText + ")";
    }

    private static string FormatNameList(string[] names)
    {
        return names.Length == 0 ? "(none)" : string.Join(", ", names);
    }

    private static string FormatOfferSnapshotList(
        Guid[] ids,
        IReadOnlyDictionary<Guid, ReflectionScriptReceptorOfferSnapshot> snapshots)
    {
        if (ids.Length == 0)
        {
            return "(none)";
        }

        return string.Join(
            ", ",
            ids.Select(id =>
            {
                string shortId = id.ToString("N")[..8];
                if (!snapshots.TryGetValue(id, out ReflectionScriptReceptorOfferSnapshot snapshot))
                {
                    return shortId;
                }

                string members = string.IsNullOrWhiteSpace(snapshot.MemberKeys)
                    ? "(no members)"
                    : snapshot.MemberKeys;
                string note = string.IsNullOrWhiteSpace(snapshot.Note)
                    ? ""
                    : " | " + snapshot.Note;
                return shortId + " [" + snapshot.Status + "] " + members + note;
            }));
    }

    private static string FormatResult(object value)
    {
        return value is null ? "null" : value.ToString();
    }

    private static string FormatTypeName(Type type)
    {
        return type?.FullName ?? "null";
    }
}

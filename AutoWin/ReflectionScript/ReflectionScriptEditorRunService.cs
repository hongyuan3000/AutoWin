using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using AutoWin.Display;
using AutoWin.DynType;

namespace AutoWin.ReflectionScript;

public sealed class ReflectionScriptEditorRunRequest
{
    public DynHost Host { get; init; }

    public ReflectionScriptContext Context { get; init; }

    public string Source { get; init; }

    public string TestAssignments { get; init; }

    public string CurrentExtensionMemberKey { get; init; }

    public bool AddReturnToRunResult { get; init; }
}

public sealed class ReflectionScriptEditorRunResult
{
    public ReflectionScriptResult Result { get; init; }

    public string DiagnosticsText { get; init; }

    public ReflectionScriptEditorRunErrorTarget ErrorTarget { get; init; }

    public string SelectedCreatedExtensionMemberKey { get; init; }
}

public enum ReflectionScriptEditorRunErrorTarget
{
    None,
    Script,
    TestAssignments
}

public sealed class ReflectionScriptEditorRunService
{
    public ReflectionScriptEditorRunResult Run(ReflectionScriptEditorRunRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(request.Host);
        ArgumentNullException.ThrowIfNull(request.Context);

        Dictionary<string, object> variablesBefore = SnapshotVariables(request.Context);
        Dictionary<string, string> extensionMembersBefore = SnapshotExtensionMembers(request.Host);
        Dictionary<Guid, ReflectionScriptReceptorOfferSnapshot> receptorOffersBefore = SnapshotReceptorOffers(request.Host, request.Context);
        int printOutputStart = request.Context.PrintOutput.Count;
        long setupElapsedMilliseconds = 0;

        if (!string.IsNullOrWhiteSpace(request.TestAssignments))
        {
            Stopwatch setupWatch = Stopwatch.StartNew();
            ReflectionScriptExecutionRequest setupRequest = CreateEditorExecutionRequest(
                request.Host,
                request.Context,
                "EditorTestValues",
                request.TestAssignments);
            ReflectionScriptResult setupResult = ReflectionScriptRuntime.Execute(setupRequest);
            setupWatch.Stop();
            setupElapsedMilliseconds = setupWatch.ElapsedMilliseconds;

            if (!setupResult.Success)
            {
                return CreateResult(
                    request,
                    setupResult,
                    setupElapsedMilliseconds,
                    variablesBefore,
                    extensionMembersBefore,
                    receptorOffersBefore,
                    setupElapsedMilliseconds,
                    setupRequest.ExecutionBudget,
                    printOutputStart,
                    addedRunResult: false,
                    isTestValueError: true,
                    errorTarget: ReflectionScriptEditorRunErrorTarget.TestAssignments);
            }
        }

        Stopwatch executionWatch = Stopwatch.StartNew();
        ReflectionScriptExecutionRequest scriptRequest = CreateEditorExecutionRequest(
            request.Host,
            request.Context,
            "Editor",
            request.Source);
        ReflectionScriptResult result = ReflectionScriptRuntime.Execute(scriptRequest);
        executionWatch.Stop();

        bool addedRunResult = AddRunResultIfEnabled(
            request,
            result,
            executionWatch.ElapsedMilliseconds);

        return CreateResult(
            request,
            result,
            executionWatch.ElapsedMilliseconds,
            variablesBefore,
            extensionMembersBefore,
            receptorOffersBefore,
            setupElapsedMilliseconds,
            scriptRequest.ExecutionBudget,
            printOutputStart,
            addedRunResult,
            isTestValueError: false,
            errorTarget: result.Success ? ReflectionScriptEditorRunErrorTarget.None : ReflectionScriptEditorRunErrorTarget.Script);
    }

    public ReflectionScriptExecutionBudget ResolveCurrentExecutionBudget(DynHost host, ReflectionScriptContext context)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(context);
        return CreateEditorExecutionRequest(host, context, "Editor", "").ExecutionBudget;
    }

    public static Dictionary<string, string> SnapshotExtensionMembers(DynHost host)
    {
        return (host?.ExtensionMembers ?? [])
            .ToDictionary(
                member => member.Key,
                member => CreateExtensionMemberFingerprint(member.Value),
                StringComparer.Ordinal);
    }

    private static ReflectionScriptEditorRunResult CreateResult(
        ReflectionScriptEditorRunRequest request,
        ReflectionScriptResult result,
        long elapsedMilliseconds,
        Dictionary<string, object> variablesBefore,
        Dictionary<string, string> extensionMembersBefore,
        Dictionary<Guid, ReflectionScriptReceptorOfferSnapshot> receptorOffersBefore,
        long setupElapsedMilliseconds,
        ReflectionScriptExecutionBudget executionBudget,
        int printOutputStart,
        bool addedRunResult,
        bool isTestValueError,
        ReflectionScriptEditorRunErrorTarget errorTarget)
    {
        Dictionary<string, string> extensionMembersAfter = SnapshotExtensionMembers(request.Host);
        return new ReflectionScriptEditorRunResult
        {
            Result = result,
            ErrorTarget = errorTarget,
            SelectedCreatedExtensionMemberKey = GetSingleCreatedExtensionMemberKey(extensionMembersBefore, extensionMembersAfter),
            DiagnosticsText = FormatRunDiagnostics(
                request,
                result,
                elapsedMilliseconds,
                variablesBefore,
                extensionMembersBefore,
                extensionMembersAfter,
                receptorOffersBefore,
                setupElapsedMilliseconds,
                executionBudget,
                printOutputStart,
                addedRunResult,
                isTestValueError)
        };
    }

    private static string FormatRunDiagnostics(
        ReflectionScriptEditorRunRequest request,
        ReflectionScriptResult result,
        long elapsedMilliseconds,
        Dictionary<string, object> variablesBefore,
        Dictionary<string, string> extensionMembersBefore,
        Dictionary<string, string> extensionMembersAfter,
        Dictionary<Guid, ReflectionScriptReceptorOfferSnapshot> receptorOffersBefore,
        long setupElapsedMilliseconds,
        ReflectionScriptExecutionBudget executionBudget,
        int printOutputStart,
        bool addedRunResult,
        bool isTestValueError)
    {
        ReflectionScriptExtensionMemberReceptor receptorAfter = CreateEmReceptor(request.Host, request.Context);
        return ReflectionScriptRunDiagnosticsFormatter.Format(new ReflectionScriptRunDiagnosticsInput
        {
            Result = result,
            ElapsedMilliseconds = elapsedMilliseconds,
            SetupElapsedMilliseconds = setupElapsedMilliseconds,
            ExecutionBudget = executionBudget,
            Host = request.Host,
            ExecutionMode = FormatExecutionMode(request.Host, request.Context),
            CurrentExtensionMemberKey = request.CurrentExtensionMemberKey,
            VariablesBefore = variablesBefore,
            VariablesAfter = SnapshotVariables(request.Context),
            ExtensionMembersBefore = extensionMembersBefore,
            ExtensionMembersAfter = extensionMembersAfter,
            ReceptorOffersBefore = receptorOffersBefore,
            ReceptorOffersAfter = SnapshotReceptorOffers(request.Host, request.Context),
            PrintOutput = request.Context.PrintOutput.Skip(printOutputStart).ToArray(),
            ReceptorImportableCount = receptorAfter.GetImportableOffers().Length,
            ReceptorTrialableCount = receptorAfter.GetTrialableOffers().Length,
            ReceptorTrialableWithOverrideCount = receptorAfter.GetTrialableOffers(allowCompatibilityOverride: true).Length,
            RunResultCount = ResultHistoryService.Current.GetSnapshot().Count,
            RunResultMaxResults = ResultHistoryService.Current.MaxResults,
            AddReturnToRunResult = request.AddReturnToRunResult,
            AddedRunResult = addedRunResult,
            IsTestValueError = isTestValueError
        });
    }

    private static ReflectionScriptExecutionRequest CreateEditorExecutionRequest(
        DynHost host,
        ReflectionScriptContext context,
        string memberName,
        string source)
    {
        return ReflectionScriptExecutionRequestFactory.Create(
            host,
            source,
            memberName,
            context: context,
            accessPolicy: context.AccessPolicy);
    }

    private static Dictionary<string, object> SnapshotVariables(ReflectionScriptContext context)
    {
        return context.Variables
            .Where(variable => !variable.Key.StartsWith(" ReflectionScript.", StringComparison.Ordinal))
            .ToDictionary(variable => variable.Key, variable => variable.Value, StringComparer.Ordinal);
    }

    private static Dictionary<Guid, ReflectionScriptReceptorOfferSnapshot> SnapshotReceptorOffers(
        DynHost host,
        ReflectionScriptContext context)
    {
        return CreateEmReceptor(host, context).Offers
            .ToDictionary(
                offer => offer.OfferId,
                offer => new ReflectionScriptReceptorOfferSnapshot(
                    offer.Status,
                    offer.MemberCount,
                    offer.Note ?? "",
                    string.Join(",", (offer.Members ?? []).Select(member => member.Key).OrderBy(name => name, StringComparer.Ordinal))),
                EqualityComparer<Guid>.Default);
    }

    private static string CreateExtensionMemberFingerprint(DynMember member)
    {
        if (member is null)
        {
            return "";
        }

        string parameterText = string.Join(
            ",",
            (member.Params ?? []).Select(parameter =>
                (parameter.ParamName ?? "") + ":" + (parameter.ParamType?.FullName ?? "")));
        string attributeText = string.Join(
            ",",
            (member.Attributes ?? []).Select(attribute => attribute?.GetType().FullName ?? "")
                .OrderBy(name => name, StringComparer.Ordinal));

        string scriptText = member switch
        {
            ReflectionScriptDynMethod method => method.Source ?? "",
            ReflectionScriptDynProperty scriptProperty => scriptProperty.Source ?? "",
            _ => ""
        };
        string storedText = member is ReflectionScriptDynProperty { IsStored: true } property
            ? "stored:" + (property.Value?.GetType().FullName ?? "null") + ":" + Convert.ToString(property.Value, System.Globalization.CultureInfo.InvariantCulture)
            : "";

        return string.Join(
            "|",
            member.GetType().FullName,
            member.Name,
            member.ReturnType?.FullName ?? "",
            member.IsStatic.ToString(System.Globalization.CultureInfo.InvariantCulture),
            parameterText,
            attributeText,
            scriptText,
            storedText);
    }

    private static bool AddRunResultIfEnabled(
        ReflectionScriptEditorRunRequest request,
        ReflectionScriptResult result,
        long elapsedMilliseconds)
    {
        if (!request.AddReturnToRunResult || result?.Success != true)
        {
            return false;
        }

        object value = result.ReturnValue;
        string emName = string.IsNullOrWhiteSpace(request.CurrentExtensionMemberKey)
            ? "(none)"
            : request.CurrentExtensionMemberKey;
        string resultName = "ReflectionScript " + DateTime.Now.ToLongTimeString();
        string resultNote = "Host: " + FormatTypeName(request.Host?.DefType)
            + "; EM: " + emName
            + "; Time: " + elapsedMilliseconds + " ms";

        ResultHistoryService.Current.Add(new RunResult(null, value, resultName, resultNote));
        return true;
    }

    private static string GetSingleCreatedExtensionMemberKey(
        Dictionary<string, string> extensionMembersBefore,
        Dictionary<string, string> extensionMembersAfter)
    {
        string[] createdExtensionMembers = ReflectionScriptRunDiagnosticsFormatter.GetCreatedExtensionMemberKeys(
            extensionMembersBefore,
            extensionMembersAfter);
        return createdExtensionMembers.Length == 1 ? createdExtensionMembers[0] : null;
    }

    public static string FormatExecutionMode(DynHost host, ReflectionScriptContext context)
    {
        bool isForeign = ReflectionScriptAccessPolicy.IsForeignHost(host);
        bool isStrict = context.AccessPolicy.RequireExplicitDynAllowRulesForForeignHosts
            || context.AccessPolicy.RequireExplicitClrAllowRulesForForeignHosts
            || context.AccessPolicy.RequireApprovedAssemblyForForeignClrAccess
            || context.AccessPolicy.RequireSafeReflectionScriptForForeignExtensionMembers;
        if (!isForeign && !isStrict)
        {
            return "local";
        }

        if (isForeign && isStrict)
        {
            return "foreign strict";
        }

        if (isForeign)
        {
            return "foreign";
        }

        return "local policy";
    }

    private static ReflectionScriptExtensionMemberReceptor CreateEmReceptor(
        DynHost host,
        ReflectionScriptContext context)
    {
        return new ReflectionScriptExtensionMemberReceptor(host, context.AccessPolicy);
    }

    private static string FormatTypeName(Type type)
    {
        return type?.FullName ?? "null";
    }
}

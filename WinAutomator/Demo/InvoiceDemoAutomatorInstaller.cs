namespace WinAutomator.Demo;

using AutoWin.DynType;
using AutoWin.ReflectionScript;
using WinAutomator.Recording;

public sealed record InvoiceDemoInstallResult(
    Automator Automator,
    bool CreatedAutomator,
    int AddedMethods,
    int ReplacedMethods,
    bool AddedContext,
    bool UpdatedOptions)
{
    public bool Changed => this.CreatedAutomator
        || this.AddedMethods > 0
        || this.ReplacedMethods > 0
        || this.AddedContext
        || this.UpdatedOptions;
}

public static class InvoiceDemoAutomatorInstaller
{
    public const string AutomatorName = "Invoice Desk";

    private static readonly IReadOnlyDictionary<string, string> LegacyBuiltInSources =
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["LaunchDemoEnvironment"] =
                "return {WinAutomator.Demo.InvoiceDemoApi}.LaunchEnvironment()",
            ["ResetDemoEnvironment"] =
                "return {WinAutomator.Demo.InvoiceDemoApi}.ResetEnvironment()",
            ["CaptureInvoice"] =
                "return {WinAutomator.Demo.InvoiceDemoApi}.CaptureInvoice()"
        };

    public static InvoiceDemoInstallResult EnsureInstalled(
        AutomatorRegistry registry,
        bool replaceExistingMethods = false)
    {
        ArgumentNullException.ThrowIfNull(registry);
        Automator? automator = registry.Find(AutomatorName);
        bool created = automator is null;
        automator ??= registry.Add(AutomatorName);

        int added = 0;
        int replaced = 0;
        foreach (ReflectionScriptDynMethod method in CreateMethods())
        {
            bool exists = automator.Host.ExtensionMembers.TryGetValue(
                method.Name,
                out DynMember? existingMember);
            bool isKnownLegacyBuiltIn = existingMember is ReflectionScriptDynMethod existingScript
                && LegacyBuiltInSources.TryGetValue(method.Name, out string? legacySource)
                && string.Equals(existingScript.Source, legacySource, StringComparison.Ordinal);
            if (exists && !replaceExistingMethods && !isKnownLegacyBuiltIn)
            {
                continue;
            }

            automator.Host.AddExtensionMember(DynHost.CurrentHostExtensionPath, method);
            if (exists)
            {
                replaced++;
            }
            else
            {
                added++;
            }
        }

        bool addedContext = false;
        if (!automator.Contexts.Any(context =>
            string.Equals(context.WindowText, "Northstar", StringComparison.OrdinalIgnoreCase)
            && context.WindowTextMatchMode == TextMatchMode.Partial))
        {
            WindowContextDefinition context = automator.AddContext("Northstar demo tools");
            context.WindowText = "Northstar";
            context.WindowTextMatchMode = TextMatchMode.Partial;
            context.ClassNameMatchMode = TextMatchMode.Ignore;
            context.Priority = 100;
            addedContext = true;
        }

        bool shouldEnableWorkflowOptions = created || added > 0 || replaceExistingMethods;
        bool updatedOptions = shouldEnableWorkflowOptions
            && (!automator.ContinueWithResults || !automator.ShowExecutionOverlay);
        if (shouldEnableWorkflowOptions)
        {
            automator.ContinueWithResults = true;
            automator.ShowExecutionOverlay = true;
        }

        return new InvoiceDemoInstallResult(automator, created, added, replaced, addedContext, updatedOptions);
    }

    private static IReadOnlyList<ReflectionScriptDynMethod> CreateMethods() =>
    [
        CreateMethod(
            "LaunchDemoEnvironment",
            typeof(InvoiceDemoSession),
            [],
            "{AutoWin.AW}.ShowOverlayMessage(\"Launching the six independent Northstar applications...\", -1)\nreturn {WinAutomator.Demo.InvoiceDemoApi}.LaunchEnvironment()",
            "Launch six demo tools",
            1,
            "Start or restore the six synthetic Northstar office tools."),
        CreateMethod(
            "ResetDemoEnvironment",
            typeof(InvoiceDemoSession),
            [],
            "{AutoWin.AW}.ShowOverlayMessage(\"Resetting the synthetic office environment...\", -1)\nreturn {WinAutomator.Demo.InvoiceDemoApi}.ResetEnvironment()",
            "Reset demo data",
            2,
            "Restore INV-1042 and remove prior synthetic demo output."),
        CreateMethod(
            "CaptureInvoice",
            typeof(InvoiceCase),
            [("session", typeof(InvoiceDemoSession))],
            "{AutoWin.AW}.ShowOverlayMessage(\"Searching and reading the Inbox...\", -1)\nreturn {WinAutomator.Demo.InvoiceDemoApi}.CaptureInvoice(session)",
            "Capture invoice from Inbox",
            3,
            "Create a typed InvoiceCase from the current synthetic Inbox item."),
        CreateMethod(
            "FindPurchaseOrderAndReceipt",
            typeof(InvoiceEvidence),
            [("invoiceCase", typeof(InvoiceCase))],
            "return {WinAutomator.Demo.InvoiceDemoApi}.FindPurchaseOrderAndReceipt(invoiceCase)",
            "Find purchase order and receipt",
            10,
            "Use a selected InvoiceCase result to collect purchasing and receiving evidence."),
        CreateMethod(
            "CompareInvoiceToEvidence",
            typeof(InvoiceMatchResult),
            [("evidence", typeof(InvoiceEvidence))],
            "return {WinAutomator.Demo.InvoiceDemoApi}.CompareInvoiceToEvidence(evidence)",
            "Compare invoice to evidence",
            20,
            "Use selected evidence to produce the exception shown for human review."),
        CreateMethod(
            "ApproveSurcharge",
            typeof(InvoiceReviewDecision),
            [("match", typeof(InvoiceMatchResult))],
            "return {WinAutomator.Demo.InvoiceDemoApi}.ApproveSurcharge(match)",
            "Approve delivery surcharge",
            30,
            "Human-controlled decision: accept the explained $50 delivery surcharge."),
        CreateMethod(
            "RequestCorrection",
            typeof(InvoiceReviewDecision),
            [("match", typeof(InvoiceMatchResult))],
            "return {WinAutomator.Demo.InvoiceDemoApi}.RequestCorrection(match)",
            "Request vendor correction",
            31,
            "Human-controlled decision: request a corrected invoice."),
        CreateMethod(
            "EscalateException",
            typeof(InvoiceReviewDecision),
            [("match", typeof(InvoiceMatchResult))],
            "return {WinAutomator.Demo.InvoiceDemoApi}.Escalate(match)",
            "Escalate exception",
            32,
            "Human-controlled decision: escalate for additional domain review."),
        CreateMethod(
            "ArchiveResolution",
            typeof(InvoiceResolutionPackage),
            [("decision", typeof(InvoiceReviewDecision))],
            "return {WinAutomator.Demo.InvoiceDemoApi}.ArchiveResolution(decision)",
            "Archive resolution package",
            40,
            "Use the selected decision to create the synthetic audit package.")
    ];

    private static ReflectionScriptDynMethod CreateMethod(
        string name,
        Type returnType,
        (string, Type)[] parameters,
        string source,
        string displayName,
        double displayOrder,
        string tooltip)
        => new(
            name,
            typeof(Automator),
            returnType,
            parameters,
            source,
            [new DisplayMemberDynAttribute
            {
                DisplayName = displayName,
                DisplayOrder = displayOrder,
                Tooltip = tooltip
            }]);
}

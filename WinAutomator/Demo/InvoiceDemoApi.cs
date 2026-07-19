namespace WinAutomator.Demo;

using System.Globalization;

public static class InvoiceDemoApi
{
    private static InvoiceDemoEnvironmentController Environment => InvoiceDemoEnvironmentController.Current;

    public static InvoiceDemoSession LaunchEnvironment()
    {
        InvoiceDemoSession session = Environment.LaunchEnvironment();
        AutoWin.AW.ShowOverlayMessage(
            "Six independent Northstar applications are ready. WinAutomator will foreground each application as it works.",
            -1);
        return session;
    }

    public static InvoiceDemoSession ResetEnvironment()
    {
        InvoiceDemoSession session = Environment.Workflow.Reset();
        _ = Environment.LaunchEnvironment();
        AutoWin.AW.ShowOverlayMessage("Demo data reset. INV-1042 is waiting in the Inbox.", -1);
        return session;
    }

    public static InvoiceCase CaptureInvoice(InvoiceDemoSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        _ = Environment.LaunchEnvironment();
        AutoWin.AW.ShowOverlayMessage("Searching the Inbox for INV-1042, then copying its invoice number.", -1);
        string invoiceNumber = Environment.AutomateSearchAndCopy(InvoiceDemoToolKind.Inbox, "INV-1042");
        InvoiceCase result = Environment.Workflow.CaptureInvoice(invoiceNumber);
        AutoWin.AW.ShowOverlayMessage("Captured " + invoiceNumber + " from the selected Inbox message.", -1);
        Environment.ActivateTool(InvoiceDemoToolKind.InvoiceViewer);
        return result;
    }

    // Keeps Invoice Desk scripts installed by the first demo revision runnable long
    // enough for the installer to migrate them to the typed-session workflow.
    public static InvoiceCase CaptureInvoice()
        => CaptureInvoice(Environment.LaunchEnvironment());

    public static InvoiceEvidence FindPurchaseOrderAndReceipt(InvoiceCase invoiceCase)
    {
        AutoWin.AW.ShowOverlayMessage("Typing PO-7718 into the Purchasing Portal and copying the displayed total.", -1);
        string purchaseOrderTotalText = Environment.AutomateSearchAndCopy(
            InvoiceDemoToolKind.PurchasingPortal,
            invoiceCase.PurchaseOrderNumber);
        decimal purchaseOrderTotal = decimal.Parse(purchaseOrderTotalText, CultureInfo.InvariantCulture);

        AutoWin.AW.ShowOverlayMessage("Searching the Receiving Register and copying the received quantity.", -1);
        string receivedQuantityText = Environment.AutomateSearchAndCopy(
            InvoiceDemoToolKind.ReceivingRegister,
            invoiceCase.PurchaseOrderNumber);
        int receivedQuantity = int.Parse(receivedQuantityText, CultureInfo.InvariantCulture);

        InvoiceEvidence result = Environment.Workflow.FindPurchaseOrderAndReceipt(
            invoiceCase,
            purchaseOrderTotal,
            receivedQuantity);
        AutoWin.AW.ShowOverlayMessage(
            "Evidence collected through visible searches and clipboard transfer: PO total $"
            + purchaseOrderTotal.ToString("0.00", CultureInfo.InvariantCulture)
            + ", received quantity " + receivedQuantity + ".",
            -1);
        return result;
    }

    public static InvoiceMatchResult CompareInvoiceToEvidence(InvoiceEvidence evidence)
    {
        AutoWin.AW.ShowOverlayMessage("Reading the invoice total from the Invoice Viewer through the clipboard.", -1);
        string invoiceTotalText = Environment.CopyDisplayedValue(InvoiceDemoToolKind.InvoiceViewer);
        decimal invoiceTotal = decimal.Parse(invoiceTotalText, CultureInfo.InvariantCulture);
        InvoiceMatchResult result = Environment.Workflow.CompareInvoiceToEvidence(evidence, invoiceTotal);
        Environment.ActivateTool(InvoiceDemoToolKind.ApprovalPortal);
        AutoWin.AW.ShowOverlayMessage(
            "Comparison found a $50.00 delivery surcharge. A human must choose the resolution.",
            -1);
        return result;
    }

    public static InvoiceReviewDecision ApproveSurcharge(InvoiceMatchResult match)
        => CompleteDecision(Environment.Workflow.ApproveSurcharge(match));

    public static InvoiceReviewDecision RequestCorrection(InvoiceMatchResult match)
        => CompleteDecision(Environment.Workflow.RequestCorrection(match));

    public static InvoiceReviewDecision Escalate(InvoiceMatchResult match)
        => CompleteDecision(Environment.Workflow.Escalate(match));

    public static InvoiceResolutionPackage ArchiveResolution(InvoiceReviewDecision decision)
    {
        InvoiceResolutionPackage result = Environment.Workflow.ArchiveResolution(decision);
        Environment.ActivateTool(InvoiceDemoToolKind.CaseArchive);
        AutoWin.AW.ShowOverlayMessage(
            "Workflow finished. The invoice copy and decision audit note are in the Case Archive.",
            5000);
        return result;
    }

    private static InvoiceReviewDecision CompleteDecision(InvoiceReviewDecision decision)
    {
        Environment.AutomateDecision(decision.Decision);
        Environment.RefreshAll();
        Environment.ActivateTool(InvoiceDemoToolKind.CaseArchive);
        AutoWin.AW.ShowOverlayMessage("Human decision entered in the Approval Portal: " + decision.Decision + ".", -1);
        return decision;
    }
}

namespace WinAutomator.Demo;

using System.Globalization;
using System.IO;
using System.Text;

public sealed class InvoiceDemoWorkflow
{
    private readonly object syncRoot = new();

    public InvoiceDemoWorkflow(string rootPath)
    {
        if (string.IsNullOrWhiteSpace(rootPath))
        {
            throw new ArgumentException("A demo workspace path is required.", nameof(rootPath));
        }

        this.RootPath = Path.GetFullPath(rootPath);
        if (string.Equals(this.RootPath.TrimEnd(Path.DirectorySeparatorChar), Path.GetPathRoot(this.RootPath)?.TrimEnd(Path.DirectorySeparatorChar), StringComparison.OrdinalIgnoreCase))
        {
            throw new ArgumentException("The demo workspace cannot be a file-system root.", nameof(rootPath));
        }
    }

    public event EventHandler? Changed;

    public string RootPath { get; }

    public string InboxPath => Path.Combine(this.RootPath, "Inbox");

    public string DataPath => Path.Combine(this.RootPath, "Data");

    public string ArchivePath => Path.Combine(this.RootPath, "Archive");

    public InvoiceCase? CurrentCase { get; private set; }

    public InvoiceEvidence? CurrentEvidence { get; private set; }

    public InvoiceMatchResult? CurrentMatch { get; private set; }

    public InvoiceReviewDecision? CurrentDecision { get; private set; }

    public InvoiceResolutionPackage? CurrentPackage { get; private set; }

    public string Status { get; private set; } = "Not started";

    public InvoiceDemoSession EnsureInitialized()
    {
        lock (this.syncRoot)
        {
            if (!File.Exists(GetInvoiceFilePath()))
            {
                ResetCore();
            }

            return CreateSession();
        }
    }

    public InvoiceDemoSession Reset()
    {
        InvoiceDemoSession session;
        lock (this.syncRoot)
        {
            ResetCore();
            session = CreateSession();
        }

        OnChanged();
        return session;
    }

    public InvoiceCase CaptureInvoice(string? observedInvoiceNumber = null)
    {
        InvoiceCase result;
        lock (this.syncRoot)
        {
            EnsureInitializedCore();
            result = new InvoiceCase
            {
                InvoiceNumber = string.IsNullOrWhiteSpace(observedInvoiceNumber)
                    ? "INV-1042"
                    : observedInvoiceNumber.Trim(),
                InvoiceFilePath = GetInvoiceFilePath()
            };
            this.CurrentCase = result;
            this.CurrentEvidence = null;
            this.CurrentMatch = null;
            this.CurrentDecision = null;
            this.CurrentPackage = null;
            this.Status = "Captured " + result.InvoiceNumber + " from the Inbox.";
        }

        OnChanged();
        return result;
    }

    public InvoiceEvidence FindPurchaseOrderAndReceipt(
        InvoiceCase invoiceCase,
        decimal observedPurchaseOrderTotal = 2400m,
        int observedReceivedQuantity = 10)
    {
        ArgumentNullException.ThrowIfNull(invoiceCase);
        if (!string.Equals(invoiceCase.InvoiceNumber, "INV-1042", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("The demo data does not contain invoice '" + invoiceCase.InvoiceNumber + "'. Reset the demo and capture INV-1042.");
        }

        InvoiceEvidence result;
        lock (this.syncRoot)
        {
            result = new InvoiceEvidence
            {
                InvoiceCase = invoiceCase,
                PurchaseOrder = new PurchaseOrder
                {
                    UnitPrice = observedPurchaseOrderTotal / 10m
                },
                Receipt = new ReceivingReceipt
                {
                    ReceivedQuantity = observedReceivedQuantity
                }
            };
            this.CurrentCase = invoiceCase;
            this.CurrentEvidence = result;
            this.CurrentMatch = null;
            this.CurrentDecision = null;
            this.CurrentPackage = null;
            this.Status = "Found PO-7718 and receipt RCV-3091.";
        }

        OnChanged();
        return result;
    }

    public InvoiceMatchResult CompareInvoiceToEvidence(
        InvoiceEvidence evidence,
        decimal? observedInvoiceTotal = null)
    {
        ArgumentNullException.ThrowIfNull(evidence);
        InvoiceMatchResult result;
        lock (this.syncRoot)
        {
            decimal invoiceTotal = observedInvoiceTotal ?? evidence.InvoiceCase.InvoiceTotal;
            decimal difference = invoiceTotal - evidence.PurchaseOrder.Total;
            bool quantityMatches = evidence.PurchaseOrder.OrderedQuantity == evidence.Receipt.ReceivedQuantity;
            result = new InvoiceMatchResult
            {
                Evidence = evidence,
                Difference = difference,
                QuantityMatches = quantityMatches,
                Explanation = difference == 50m && quantityMatches
                    ? "All 10 units were received. The invoice contains an additional $50 delivery surcharge."
                    : "The invoice, purchase order, and receipt require review."
            };
            this.CurrentEvidence = evidence;
            this.CurrentMatch = result;
            this.CurrentDecision = null;
            this.CurrentPackage = null;
            this.Status = "Comparison complete. Human decision required for the "
                + difference.ToString("C", CultureInfo.CurrentCulture) + " difference.";
        }

        OnChanged();
        return result;
    }

    public InvoiceReviewDecision ApproveSurcharge(InvoiceMatchResult match)
        => Decide(match, InvoiceDemoDecisionKind.ApproveSurcharge, "Delivery surcharge accepted after human review.");

    public InvoiceReviewDecision RequestCorrection(InvoiceMatchResult match)
        => Decide(match, InvoiceDemoDecisionKind.RequestCorrection, "Vendor correction requested for the $50 difference.");

    public InvoiceReviewDecision Escalate(InvoiceMatchResult match)
        => Decide(match, InvoiceDemoDecisionKind.Escalate, "Exception escalated for additional domain review.");

    public InvoiceResolutionPackage ArchiveResolution(InvoiceReviewDecision decision)
    {
        ArgumentNullException.ThrowIfNull(decision);
        InvoiceResolutionPackage result;
        lock (this.syncRoot)
        {
            EnsureInitializedCore();
            string invoiceNumber = decision.Match.Evidence.InvoiceCase.InvoiceNumber;
            string folder = Path.Combine(this.ArchivePath, invoiceNumber);
            Directory.CreateDirectory(folder);
            string invoiceCopy = Path.Combine(folder, invoiceNumber + ".txt");
            string decisionFile = Path.Combine(folder, invoiceNumber + "-decision.txt");
            File.Copy(decision.Match.Evidence.InvoiceCase.InvoiceFilePath, invoiceCopy, overwrite: true);
            File.WriteAllText(
                decisionFile,
                BuildDecisionNote(decision),
                new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            result = new InvoiceResolutionPackage
            {
                Decision = decision,
                FolderPath = folder,
                Files = [invoiceCopy, decisionFile]
            };
            this.CurrentDecision = decision;
            this.CurrentPackage = result;
            this.Status = "Archived the resolution package for " + invoiceNumber + ".";
        }

        OnChanged();
        return result;
    }

    private InvoiceReviewDecision Decide(
        InvoiceMatchResult match,
        InvoiceDemoDecisionKind decisionKind,
        string reason)
    {
        ArgumentNullException.ThrowIfNull(match);
        InvoiceReviewDecision result;
        lock (this.syncRoot)
        {
            result = new InvoiceReviewDecision
            {
                Match = match,
                Decision = decisionKind,
                Reason = reason
            };
            this.CurrentMatch = match;
            this.CurrentDecision = result;
            this.CurrentPackage = null;
            this.Status = "Human decision recorded: " + decisionKind + ".";
        }

        OnChanged();
        return result;
    }

    private void ResetCore()
    {
        if (Directory.Exists(this.RootPath))
        {
            Directory.Delete(this.RootPath, recursive: true);
        }

        Directory.CreateDirectory(this.InboxPath);
        Directory.CreateDirectory(this.DataPath);
        Directory.CreateDirectory(this.ArchivePath);
        File.WriteAllText(
            GetInvoiceFilePath(),
            """
            NORTHSTAR DEMO INVOICE

            Vendor: BluePeak Office Supply
            Invoice: INV-1042
            Date: 2026-07-15
            Purchase order: PO-7718

            10 Ergonomic Desk Chairs @ $240.00      $2,400.00
            Delivery surcharge                         $50.00
            TOTAL                                   $2,450.00

            Synthetic demonstration data only.
            """,
            new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        File.WriteAllText(
            Path.Combine(this.DataPath, "purchase-orders.json"),
            """
            { "purchaseOrder": "PO-7718", "vendor": "BluePeak Office Supply", "quantity": 10, "unitPrice": 240.00, "total": 2400.00 }
            """,
            new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        File.WriteAllText(
            Path.Combine(this.DataPath, "receipts.json"),
            """
            { "receipt": "RCV-3091", "purchaseOrder": "PO-7718", "quantity": 10, "received": "2026-07-14", "condition": "Accepted" }
            """,
            new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        this.CurrentCase = null;
        this.CurrentEvidence = null;
        this.CurrentMatch = null;
        this.CurrentDecision = null;
        this.CurrentPackage = null;
        this.Status = "Demo reset. INV-1042 is waiting in the Inbox.";
    }

    private void EnsureInitializedCore()
    {
        if (!File.Exists(GetInvoiceFilePath()))
        {
            ResetCore();
        }
    }

    private InvoiceDemoSession CreateSession() => new()
    {
        WorkspacePath = this.RootPath,
        Tools = InvoiceDemoEnvironmentController.ToolTitles,
        Status = this.Status
    };

    private string GetInvoiceFilePath() => Path.Combine(this.InboxPath, "INV-1042.txt");

    private static string BuildDecisionNote(InvoiceReviewDecision decision)
    {
        InvoiceMatchResult match = decision.Match;
        return string.Join(
            Environment.NewLine,
            "NORTHSTAR INVOICE EXCEPTION DECISION",
            "",
            "Invoice: " + match.Evidence.InvoiceCase.InvoiceNumber,
            "Vendor: " + match.Evidence.InvoiceCase.VendorName,
            "Purchase order: " + match.Evidence.PurchaseOrder.PurchaseOrderNumber,
            "Invoice total: " + match.Evidence.InvoiceCase.InvoiceTotal.ToString("C", CultureInfo.InvariantCulture),
            "Purchase order total: " + match.Evidence.PurchaseOrder.Total.ToString("C", CultureInfo.InvariantCulture),
            "Difference: " + match.Difference.ToString("C", CultureInfo.InvariantCulture),
            "Quantity matches: " + match.QuantityMatches,
            "Decision: " + decision.Decision,
            "Reason: " + decision.Reason,
            "Decided at: " + decision.DecidedAt.ToString("O", CultureInfo.InvariantCulture),
            "",
            "Synthetic demonstration data only.");
    }

    private void OnChanged() => this.Changed?.Invoke(this, EventArgs.Empty);
}

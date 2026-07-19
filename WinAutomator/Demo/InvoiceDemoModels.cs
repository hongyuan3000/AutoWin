namespace WinAutomator.Demo;

using System.Globalization;
using AutoWin.DynType;

[DisplayTypeDyn]
public sealed class InvoiceDemoSession
{
    public string Name { get; init; } = "Northstar Invoice Exception Desk";

    public string WorkspacePath { get; init; } = "";

    public IReadOnlyList<string> Tools { get; init; } = [];

    public string Status { get; init; } = "Ready";

    public override string ToString() => this.Name + " — " + this.Status;
}

[DisplayTypeDyn]
public sealed class InvoiceCase
{
    public string CaseId { get; init; } = "CASE-1042";

    public string InvoiceNumber { get; init; } = "INV-1042";

    public string VendorName { get; init; } = "BluePeak Office Supply";

    public string PurchaseOrderNumber { get; init; } = "PO-7718";

    public DateTime InvoiceDate { get; init; } = new(2026, 7, 15);

    public decimal InvoiceTotal { get; init; } = 2450m;

    public string InvoiceFilePath { get; init; } = "";

    public override string ToString() => this.InvoiceNumber + " — " + this.VendorName;
}

[DisplayTypeDyn]
public sealed class PurchaseOrder
{
    public string PurchaseOrderNumber { get; init; } = "PO-7718";

    public string VendorName { get; init; } = "BluePeak Office Supply";

    public int OrderedQuantity { get; init; } = 10;

    public decimal UnitPrice { get; init; } = 240m;

    public decimal Total => this.OrderedQuantity * this.UnitPrice;

    public override string ToString() => this.PurchaseOrderNumber + " — " + this.Total.ToString("C", CultureInfo.CurrentCulture);
}

[DisplayTypeDyn]
public sealed class ReceivingReceipt
{
    public string ReceiptNumber { get; init; } = "RCV-3091";

    public string PurchaseOrderNumber { get; init; } = "PO-7718";

    public int ReceivedQuantity { get; init; } = 10;

    public DateTime ReceivedDate { get; init; } = new(2026, 7, 14);

    public string Condition { get; init; } = "Accepted";

    public override string ToString() => this.ReceiptNumber + " — " + this.ReceivedQuantity + " received";
}

[DisplayTypeDyn]
public sealed class InvoiceEvidence
{
    public InvoiceCase InvoiceCase { get; init; } = new();

    public PurchaseOrder PurchaseOrder { get; init; } = new();

    public ReceivingReceipt Receipt { get; init; } = new();

    public override string ToString() => this.InvoiceCase.InvoiceNumber + " evidence collected";
}

[DisplayTypeDyn]
public sealed class InvoiceMatchResult
{
    public InvoiceEvidence Evidence { get; init; } = new();

    public decimal Difference { get; init; }

    public bool QuantityMatches { get; init; }

    public bool IsExactMatch => this.Difference == 0m && this.QuantityMatches;

    public string Explanation { get; init; } = "";

    public string RecommendedHumanCheck { get; init; } = "Review the delivery surcharge and choose the appropriate resolution.";

    public override string ToString() => this.Evidence.InvoiceCase.InvoiceNumber
        + " — difference " + this.Difference.ToString("C", CultureInfo.CurrentCulture);
}

public enum InvoiceDemoDecisionKind
{
    ApproveSurcharge,
    RequestCorrection,
    Escalate
}

[DisplayTypeDyn]
public sealed class InvoiceReviewDecision
{
    public InvoiceMatchResult Match { get; init; } = new();

    public InvoiceDemoDecisionKind Decision { get; init; }

    public string Reason { get; init; } = "";

    public DateTimeOffset DecidedAt { get; init; } = DateTimeOffset.Now;

    public override string ToString() => this.Match.Evidence.InvoiceCase.InvoiceNumber + " — " + this.Decision;
}

[DisplayTypeDyn]
public sealed class InvoiceResolutionPackage
{
    public InvoiceReviewDecision Decision { get; init; } = new();

    public string FolderPath { get; init; } = "";

    public IReadOnlyList<string> Files { get; init; } = [];

    public override string ToString() => this.Decision.Match.Evidence.InvoiceCase.InvoiceNumber + " archived";
}

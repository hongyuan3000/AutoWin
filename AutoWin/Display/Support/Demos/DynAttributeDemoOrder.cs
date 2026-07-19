using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using AutoWin.DynType;

namespace AutoWin.Display.Support.Demos;

[Serializable]
[DisplayTypeDyn]
public class DynAttributeDemoOrder
{
    [DisplayMemberDyn(DisplayName = "Order Id", DisplayOrder = 0, Tooltip = "Public identifier shown first.")]
    public string OrderId { get; set; } = "DEMO-1001";

    [DisplayMemberDyn(DisplayName = "Customer", DisplayOrder = 1, Tooltip = "Editable customer name.")]
    [SelectMemberActionDyn(nameof(CustomerChoices))]
    public string CustomerName { get; set; } = "Ada";

    [DisplayMemberDyn(DisplayOrder = 2, Tooltip = "Quantity participates in Total.")]
    [RunMemberActionDyn(nameof(IncrementQuantity), DisplayName = "+1", UpdateParentHost = true)]
    public int Quantity { get; set; } = 2;

    [DisplayMemberDyn(DisplayName = "Unit Price", DisplayOrder = 3)]
    [AutoSetMemberActionDyn(nameof(SuggestedUnitPrice))]
    public decimal UnitPrice { get; set; } = 12.50m;

    [DisplayMemberDyn(DisplayOrder = 4, Tooltip = "Calculated from Quantity and UnitPrice.")]
    public decimal Total => this.Quantity * this.UnitPrice;

    [DisplayMemberDyn(DisplayOrder = 5, Tooltip = "Suggest Status uses SelectMemberActionDyn in method-source mode.")]
    [SelectMemberActionDyn(nameof(SuggestStatus), isSelectMethod: true, DisplayName = "Suggest Status")]
    public string Status { get; set; } = "Draft";

    [DisplayMemberDyn(NotDisplayed = true)]
    public string InternalAuditNote { get; set; } = "Hidden by DisplayMemberDynAttribute.";

    public List<string> CustomerChoices { get; } = ["Ada", "Grace", "Katherine", "Linus"];

    public decimal SuggestedUnitPrice => this.CustomerName switch
    {
        "Grace" => 7.25m,
        "Katherine" => 19.95m,
        "Linus" => 5.50m,
        _ => 12.50m,
    };

    public string SuggestStatus()
    {
        return this.Total >= 25m ? "Review" : "Draft";
    }

    [InlineActionDyn(DisplayName = "Reset Order", ToolTip = "Reset customer, quantity, price, and status.")]
    public void ResetOrder()
    {
        this.CustomerName = "Ada";
        this.Quantity = 2;
        this.UnitPrice = 12.50m;
        this.Status = "Draft";
    }

    [InlineActionDyn(DisplayName = "Approve", ToolTip = "Mark the demo order as approved.")]
    public string Approve()
    {
        this.Status = "Approved";
        return Summary;
    }

    public void IncrementQuantity()
    {
        this.Quantity++;
    }

    public string ParamSource_FormatSummary_prefix() => "Order";
    public int ParamSource_FormatSummary_repeat() => Math.Max(1, this.Quantity);

    public string Summary => $"{this.OrderId}:{this.CustomerName}:{this.Total.ToString(CultureInfo.InvariantCulture)}:{this.Status}";

    [InlineActionDyn(DisplayName = "Format Summary", ToolTip = "Shows ParamSourceDyn auto-fill and action sources.")]
    [InvocationHandlerDyn]
    public string FormatSummary(
        [ParamSourceDyn(AutoSet = true, SourcePath = nameof(ParamSource_FormatSummary_prefix), ActionName = "Use Prefix")]
        string prefix = "Order",
        [ParamSourceDyn(AutoSet = true, SourcePath = nameof(ParamSource_FormatSummary_repeat), ActionName = "Use Quantity")]
        [ParamSourceDyn(Constant = 1, ActionName = "Once")]
        int repeat = 1)
    {
        string line = $"{prefix} {this.Summary}";
        return string.Join(Environment.NewLine, Enumerable.Repeat(line, Math.Max(1, repeat)));
    }

    private void PreRunHandler_FormatSummary(string methodName, object[] args)
    {
        this.InternalAuditNote = "Before " + methodName + " with " + args.Length + " args.";
    }

    private void PostRunHandler_FormatSummary(string methodName, object returnValue, object[] args)
    {
        this.InternalAuditNote = "After " + methodName + ": " + returnValue;
    }

    public List<string> Display_FilterMembers(List<string> names)
    {
        return names.Where(name => name != nameof(CustomerChoices)).ToList();
    }
}

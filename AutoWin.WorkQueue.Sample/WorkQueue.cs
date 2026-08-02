namespace AutoWin.WorkQueue.Sample;

using AutoWin.DynType;

[Serializable]
[DisplayTypeDyn(OriginalOrder = true)]
public sealed class WorkQueue
{
    [DisplayMemberDyn(DisplayName = "Current Item", DisplayOrder = 0)]
    [SelectMemberActionDyn(nameof(Items))]
    public WorkItem CurrentItem { get; set; }

    [DisplayMemberDyn(DisplayOrder = 1)]
    public List<WorkItem> Items { get; } =
    [
        new() { Id = "WK-1001", Subject = "Review customer request" },
        new() { Id = "WK-1002", Subject = "Check account discrepancy", Priority = 1 },
        new() { Id = "WK-1003", Subject = "Confirm supporting evidence", Owner = "Morgan", Priority = 3 }
    ];

    [DisplayMemberDyn(DisplayName = "Last Decision", DisplayOrder = 2)]
    public string LastDecision { get; set; } = "None";

    public WorkQueue()
    {
        this.CurrentItem = this.Items[0];
    }

    [InlineActionDyn(
        DisplayName = "Publish Current Item",
        ToolTip = "Return the typed item so another operation can consume it from result history.")]
    public WorkItem PublishCurrentItem() => this.CurrentItem;

    [InlineActionDyn(DisplayName = "Decide", ToolTip = "Apply a visible human decision to a typed work item.")]
    public string Decide(
        [ParamSourceDyn(
            SourcePath = nameof(CurrentItem),
            ActionName = "Use Current Item",
            Hint = "Use the current queue selection or a compatible WorkItem from result history.")]
        WorkItem item,
        [ParamSourceDyn(Constant = "Approved", ActionName = "Approve")]
        [ParamSourceDyn(Constant = "Needs work", ActionName = "Return")]
        string decision = "Approved")
    {
        ArgumentNullException.ThrowIfNull(item);
        item.Status = decision;
        this.LastDecision = item.Id + ": " + decision;
        return this.LastDecision;
    }

    [InlineActionDyn(DisplayName = "Reset", ToolTip = "Restore the sample to its initial review state.")]
    public void Reset()
    {
        foreach (WorkItem item in this.Items)
        {
            item.Status = "New";
        }

        this.CurrentItem = this.Items[0];
        this.LastDecision = "None";
    }
}

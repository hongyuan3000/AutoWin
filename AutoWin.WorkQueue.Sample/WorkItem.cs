namespace AutoWin.WorkQueue.Sample;

using AutoWin.DynType;

[Serializable]
[DisplayTypeDyn(OriginalOrder = true)]
public sealed class WorkItem
{
    [DisplayMemberDyn(DisplayName = "Work Id", DisplayOrder = 0)]
    public string Id { get; set; } = "WK-1001";

    [DisplayMemberDyn(DisplayOrder = 1)]
    public string Subject { get; set; } = "Review customer request";

    [DisplayMemberDyn(DisplayOrder = 2)]
    public string Owner { get; set; } = "Unassigned";

    [DisplayMemberDyn(DisplayOrder = 3)]
    public string Status { get; set; } = "New";

    [DisplayMemberDyn(DisplayOrder = 4)]
    public int Priority { get; set; } = 2;

    [InlineActionDyn(DisplayName = "Advance", ToolTip = "Move to the next review state.")]
    public WorkItem Advance()
    {
        this.Status = this.Status switch
        {
            "New" => "In review",
            "In review" => "Ready for decision",
            _ => this.Status
        };
        return this;
    }

    [DisplayMemberDyn(NotDisplayed = true)]
    public override string ToString() => this.Id + " - " + this.Subject;
}

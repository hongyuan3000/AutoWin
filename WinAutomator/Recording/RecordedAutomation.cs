namespace WinAutomator.Recording;

public sealed class RecordedAutomation
{
    public RecordedAutomation()
    {
        this.Name = this.Id.ToString("D");
    }

    public Guid Id { get; init; } = Guid.NewGuid();

    public string Name { get; set; }

    public Guid? AutomatorId { get; set; }

    public string? AutomatorName { get; set; }

    public DateTimeOffset CreatedAt { get; init; } = DateTimeOffset.Now;

    public List<RecordedStep> Steps { get; } = [];

    public List<RecordedWinTarget> WinTargets { get; } = [];

    public List<RecordedImageAsset> ImageAssets { get; } = [];

    public List<RecordedImageSet> ImageSets { get; } = [];

    public Guid? LastImageSetId { get; set; }

    public int NextStepNumber => this.Steps.Count + 1;

    public RecordedImageAsset? FindImageAsset(Guid id)
    {
        return this.ImageAssets.FirstOrDefault(asset => asset.Id == id);
    }

    public RecordedImageSet? FindImageSet(Guid id)
    {
        return this.ImageSets.FirstOrDefault(set => set.Id == id);
    }
}

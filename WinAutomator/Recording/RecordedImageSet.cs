namespace WinAutomator.Recording;

public sealed class RecordedImageVariant
{
    public string Label { get; set; } = "Image";

    public Guid AssetId { get; set; }
}

public sealed class RecordedImageSet
{
    public Guid Id { get; init; } = Guid.NewGuid();

    public string Name { get; set; } = "ImageSet";

    public Guid? SourceStepId { get; init; }

    public List<RecordedImageVariant> Variants { get; } = [];

    public string PreferredLabel { get; set; } = "";
}

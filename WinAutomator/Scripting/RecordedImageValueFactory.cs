using AutoWin.Display;
using WinAutomator.Recording;

namespace WinAutomator.Scripting;

public static class RecordedImageValueFactory
{
    public static ImageSet Create(RecordedAutomation recording, RecordedImageSet set)
    {
        ArgumentNullException.ThrowIfNull(recording);
        ArgumentNullException.ThrowIfNull(set);
        List<ImageVariant> variants = set.Variants
            .Select(variant => new
            {
                Variant = variant,
                Asset = recording.FindImageAsset(variant.AssetId)
            })
            .Where(item => item.Asset is not null)
            .Select(item => new ImageVariant
            {
                Label = item.Variant.Label,
                Image = CreateImage(item.Asset!, set.Name, item.Variant.Label)
            })
            .ToList();
        return new ImageSet
        {
            Name = set.Name,
            PreferredLabel = set.PreferredLabel,
            Variants = variants
        };
    }

    private static ImageValue CreateImage(RecordedImageAsset asset, string setName, string label)
    {
        return new ImageValue
        {
            Name = setName + "_" + label,
            ContentType = asset.ContentType,
            Bytes = asset.Bytes,
            Width = asset.Width,
            Height = asset.Height
        };
    }
}

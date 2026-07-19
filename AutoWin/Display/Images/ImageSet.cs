using System;
using System.Collections.Generic;
using System.Linq;

namespace AutoWin.Display;

[Serializable]
public sealed class ImageVariant
{
    public string Label { get; set; } = "Image";

    public ImageValue Image { get; set; } = new();

    public override string ToString() => this.Label + " - " + this.Image;
}

[Serializable]
public sealed class ImageSet
{
    public string Name { get; set; } = "ImageSet";

    public List<ImageVariant> Variants { get; set; } = [];

    public string PreferredLabel { get; set; } = "";

    public ImageValue Preferred => GetVariant(this.PreferredLabel)?.Image
        ?? this.Variants.FirstOrDefault()?.Image
        ?? new ImageValue { Name = this.Name };

    public ImageValue Get(string label)
    {
        return GetVariant(label)?.Image
            ?? throw new KeyNotFoundException("Image variant not found: " + label);
    }

    public ImageVariant GetVariant(string label)
    {
        return this.Variants.FirstOrDefault(variant =>
            string.Equals(variant.Label, label, StringComparison.OrdinalIgnoreCase));
    }

    public IEnumerable<ImageVariant> GetSearchOrder()
    {
        ImageVariant preferred = GetVariant(this.PreferredLabel);
        if (preferred is not null)
        {
            yield return preferred;
        }

        foreach (ImageVariant variant in this.Variants)
        {
            if (!ReferenceEquals(variant, preferred))
            {
                yield return variant;
            }
        }
    }

    public override string ToString()
    {
        string preferred = GetVariant(this.PreferredLabel)?.Label ?? "none";
        return this.Name + " (" + this.Variants.Count + " image"
            + (this.Variants.Count == 1 ? "" : "s") + ", preferred: " + preferred + ")";
    }
}

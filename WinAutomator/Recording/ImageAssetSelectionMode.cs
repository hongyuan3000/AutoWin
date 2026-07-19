namespace WinAutomator.Recording;

public enum ImageAssetSelectionMode
{
    AllVariants,
    Preferred,
    SpecificVariant,

    // Retained so recordings created during early development can still be opened.
    Single,
    Highlighted,
    NonHighlighted,
    Both
}

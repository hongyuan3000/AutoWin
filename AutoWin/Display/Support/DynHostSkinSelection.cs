using AutoWin.DynType;
using AutoWin.ExtensionMethods;
using AutoWin.ExtensionMethods.Skins;
using System;
using System.Collections.Generic;
using System.Linq;

namespace AutoWin.Display;

public sealed class DynHostSkinSelection
{
    private readonly DynHost host;

    public DynHostSkinSelection(DynHost host)
    {
        this.host = host ?? throw new ArgumentNullException(nameof(host));
        HashSet<string> selected = new(host.SelectedSkinTypeNames ?? [], StringComparer.Ordinal);
        this.Skins = host.GetCompatibleSkins()
            .Select(skin => new DynHostSkinSelectionItem(skin.GetType(), selected.Contains(Skin.GetSkinTypeIdentity(skin.GetType()))))
            .ToList();
    }

    [DisplayMemberDyn(DisplayOrder = 0, Tooltip = "Check the skin toolpacks to load for this host.")]
    public List<DynHostSkinSelectionItem> Skins { get; }

    [InlineActionDyn(DisplayName = "Apply Skins", ToolTip = "Load the checked skins as transient host actions.")]
    public void Apply()
    {
        this.host.SetSelectedSkinTypes(this.Skins
            .Where(item => item.Loaded)
            .Select(item => item.SkinType));
    }
}

public sealed class DynHostSkinSelectionItem
{
    public DynHostSkinSelectionItem(Type skinType, bool loaded)
    {
        this.SkinType = skinType ?? throw new ArgumentNullException(nameof(skinType));
        this.Loaded = loaded;
    }

    [DisplayMemberDyn(DisplayOrder = 0)]
    public bool Loaded { get; set; }

    [DisplayMemberDyn(DisplayOrder = 1)]
    public string Skin => this.SkinType.GetGenericArgumentExtendedName();

    [DisplayMemberDyn(DisplayOrder = 2)]
    public string FullName => this.SkinType.FullName ?? this.SkinType.Name;

    [DisplayMemberDyn(NotDisplayed = true)]
    public Type SkinType { get; }

    public override string ToString()
    {
        return (this.Loaded ? "[x] " : "[ ] ") + this.Skin;
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using AutoWin.DynType;

namespace AutoWin.Display;

[Serializable]
public enum DisplayMemberOrderMode
{
    DefinedOrder,
    Alphabetical,
    DefinedThenAlphabeticalRemainder
}

[Serializable]
public enum DisplaySettingsScope
{
    TreeDefault,
    Inherited,
    LocalOverride,
    Standalone
}

[Serializable]
public class DisplaySettings
{
    [NonSerialized] internal protected object MyDisplayer;
    [NonSerialized] internal DisplaySettingsScope Scope = DisplaySettingsScope.TreeDefault;
    [NonSerialized] internal DynHost OwnerHost;
    public readonly System.Reflection.BindingFlags MemberSelectionBinding = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static;

    [DisplayMemberDyn(DisplayName = "Theme", Tooltip = "Visual theme used by this display surface. Edit its fields and press ApplySettings or Theme.ApplyTheme to update the UI.")]
    public DisplayTheme Theme = new();

    // Header and visibility
    [DisplayMemberDyn(DisplayName = "Show Tree Menu", Tooltip = "Show or hide the tree-level menu commands. Press ApplySettings to update the current tree or subtree.")]
    public bool ShowTreeMenu = true;
    [DisplayMemberDyn(DisplayName = "Show Value Summary", Tooltip = "Show or hide the short value summary in the node header. Press ApplySettings to update the current tree or subtree.")]
    public bool ShowValueSummary = true;
    [DisplayMemberDyn(DisplayName = "List_Show Header", Tooltip = "Show or hide the collection header area. Press ApplySettings to update the current list.")]
    public bool List_ShowHeader = true;
    [DisplayMemberDyn(DisplayName = "List_Show List Menu", Tooltip = "Show or hide the list-level context menu and commands. Press ApplySettings to update the current list.")]
    public bool List_ShowCollectionMenu = true;
    [DisplayMemberDyn(DisplayName = "List_Show Detail View", Tooltip = "Show or hide the detail view panel beside the grid. Press ApplySettings to update the current list.")]
    public bool List_ShowItemDetails = true;
    [DisplayMemberDyn(DisplayName = "List_Show Extra Info", Tooltip = "Include the extra-info column when available. Press ApplySettings to update the current list.")]
    public bool List_ShowExtraInfo = false;

    // Expansion and interaction
    [DisplayMemberDyn(DisplayName = "Show Static Members", Tooltip = "Include static members when expanding nodes in this tree or subtree. Press ApplySettings to rebuild the current tree or subtree.")]
    public bool ShowStaticMembers = true;
    [DisplayMemberDyn(DisplayName = "List_Find Common Item Members", Tooltip = "Infer a common base type from list items so shared members can be displayed more usefully. Press ApplySettings to update the current list.")]
    public bool List_InferCommonItemType = false;
    [DisplayMemberDyn(DisplayName = "List_Expand Key", Tooltip = "Expand key members into columns when displaying dictionaries. Press ApplySettings to update the current dictionary.")]
    public bool List_ExpandKey = false;
    [DisplayMemberDyn(DisplayName = "List_Expand Value", Tooltip = "Expand value or item members into additional columns. Press ApplySettings to update the current list.")]
    public bool List_ExpandItemMembers = true;
    [DisplayMemberDyn(DisplayName = "List_Expand Basic Types", Tooltip = "Allow column expansion even for basic scalar item types. Press ApplySettings to update the current list.")]
    public bool List_ExpandBasicTypes=false;
    [DisplayMemberDyn(DisplayName = "Node Max Height Ratio", Tooltip = "Limit how tall expanded nodes can grow relative to the available area. Press ApplySettings to update the current tree or subtree.")]
    public double NodeMaxHeightRatio = 0.8;
    [DisplayMemberDyn(DisplayName = "Auto Expand Level", Tooltip = "Automatically expand nodes up to this depth when the tree or subtree is rebuilt. Press ApplySettings to update the current tree or subtree.")]
    public int AutoExpandLevel = 1;
    [DisplayMemberDyn(DisplayName = "Allow Manual Expand", Tooltip = "Allow users to manually expand and collapse nodes in this tree or subtree. Press ApplySettings to update the current tree or subtree.")]
    public bool ManualExpandEnabled = true;

    // Ordering
    [DisplayMemberDyn(DisplayName = "Member Order", Tooltip = "Choose defined order, alphabetical order, or defined order with alphabetical remainder for nodes in this tree or subtree. Press ApplySettings to rebuild the current tree or subtree.")]
    public DisplayMemberOrderMode MemberOrderMode = DisplayMemberOrderMode.DefinedOrder;

    // Advanced
    [DisplayMemberDyn(DisplayName = "Start In Editor Mode", Tooltip = "Open nodes directly in editor mode instead of reader mode in this tree or subtree. Press ApplySettings to update the current tree or subtree.")]
    public bool OpenInEditorMode = false;
    [DisplayMemberDyn(DisplayName = "Fallback Member Name", Tooltip = "Fallback header caption used when a node in this tree or subtree has no natural member name. Press ApplySettings to update the current tree or subtree.")]
    public string FallbackMemberName = null;
    [DisplayMemberDyn(DisplayName = "Settings Context", Tooltip = "Summarizes whether this is the tree default settings object or a node-local override.")]
    public string SettingsContext => DisplaySettingsMetadata.GetSettingsContext(this);

    public DisplayMemberOrderMode GetNextMemberOrderMode()
    {
        return DisplayMemberOrderModeHelper.GetNextMode(this.MemberOrderMode);
    }

    public string GetNextMemberOrderModeDisplayText()
    {
        return DisplayMemberOrderModeHelper.GetNextModeDisplayText(this.MemberOrderMode);
    }

    public string GetNextMemberOrderModeToolTip()
    {
        return DisplayMemberOrderModeHelper.GetNextModeToolTip(this.MemberOrderMode);
    }

    [InlineActionDyn]
    public void ApplySettings()
    {
        DisplaySettingsActions.ApplySettings(this);
    }
    [InlineActionDyn]
    public void RestoreDefault()
    {
        DisplaySettingsActions.RestoreDefault(this);
    }

    [InlineActionDyn]
    public void CycleMemberOrderMode()
    {
        DisplaySettingsActions.CycleMemberOrderMode(this);
    }

    [InlineActionDyn]
    public void ResetToInherited()
    {
        DisplaySettingsActions.ResetToInherited(this);
    }
}

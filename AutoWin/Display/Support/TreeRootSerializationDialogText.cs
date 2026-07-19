using System.Collections.Generic;

namespace AutoWin.Display;

public static class TreeRootSerializationDialogText
{
    public const string SaveSelectedButton = "Save Selected";
    public const string OpenFolderButton = "Open Folder";
    public const string OverwriteAllButton = "Overwrite All";
    public const string AutoSuffixAllButton = "Auto-Suffix All";

    public const string SavePlanTitle = "Serialize selected roots";
    public const string SavePlanHostName = "ListOfFilenames";
    public const string SavePlanPrompt = "Select rows to save. Edit File Name if desired. Blank File Name values will be generated from Root Name.";

    public const string SaveResultsTitle = "Root serialization results";
    public const string SaveResultsHostName = "SaveResults";
    public const string SaveResultsSuccessPrompt = "Roots saved successfully. Review saved paths below.";
    public const string SaveResultsFailurePrompt = "Some roots failed to save. Review the results below.";

    public const string ConflictTitle = "Serialization file conflicts";
    public const string ConflictHostName = "ExistingFiles";
    public const string ConflictPrompt = "These files already exist. Choose how to continue.";

    public const string SelectFolderDescription = "Choose root folder for generated or relative serialization filenames";
    public const string SelectAtLeastOneRootMessage = "Please select at least one root to save.";

    public const string LoadResultsTitle = "Root deserialization results";
    public const string LoadResultsHostName = "LoadResults";
    public const string LoadResultsSuccessPrompt = "Roots loaded successfully.";
    public const string LoadResultsFailurePrompt = "Some roots failed to load. Review the results below.";

    public static List<string> ResolveConflictChoice(string buttonClicked, List<string> savePaths)
    {
        return buttonClicked switch
        {
            OverwriteAllButton => savePaths,
            AutoSuffixAllButton => TreeRootSaveConflictResolver.AutoSuffixExistingFiles(savePaths),
            _ => null
        };
    }
}

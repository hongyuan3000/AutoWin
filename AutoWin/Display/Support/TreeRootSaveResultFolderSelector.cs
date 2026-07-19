using System.IO;

namespace AutoWin.Display;

public static class TreeRootSaveResultFolderSelector
{
    public static string GetFolderToOpen(TreeRootSaveResult selectedResult, string defaultFolder)
    {
        if (!string.IsNullOrWhiteSpace(selectedResult?.Filename))
        {
            string folder = Path.GetDirectoryName(selectedResult.Filename);
            if (!string.IsNullOrWhiteSpace(folder))
            {
                return folder;
            }
        }

        return defaultFolder;
    }
}

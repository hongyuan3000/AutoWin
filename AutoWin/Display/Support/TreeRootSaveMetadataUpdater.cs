using AutoWin.DynType;
using System.Collections.Generic;

namespace AutoWin.Display;

public static class TreeRootSaveMetadataUpdater
{
    public static void UpdateSuccessfulSaves(
        IReadOnlyList<DynHost> rootHosts,
        IReadOnlyList<DynMemberProvider> selectedRows,
        IReadOnlyList<TreeRootSaveResult> results)
    {
        for (int i = 0; i < selectedRows.Count && i < results.Count; i++)
        {
            TreeRootSaveResult result = results[i];
            if (!result.Success)
            {
                continue;
            }

            int rootIndex = (int)selectedRows[i].PropertyByName[TreeRootSavePlanFactory.NodeNumFieldName];
            if (rootIndex < 0 || rootIndex >= rootHosts.Count)
            {
                continue;
            }

            SerializedRootHostFactory.SetSerializationFilename(rootHosts[rootIndex], result.Filename);
        }
    }
}

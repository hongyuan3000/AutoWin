using AutoWin.DynType;
using System;
using System.Collections.Generic;

namespace AutoWin.Display;

public class TreeRootSaveResult
{
    [DisplayMemberDyn(DisplayName = "Index")]
    public int NodeNum { get; set; }

    [DisplayMemberDyn(DisplayName = "Root Name")]
    public string RootName { get; set; }

    [DisplayMemberDyn(DisplayName = "File Name")]
    public string Filename { get; set; }

    public bool Success { get; set; }

    [DisplayMemberDyn(DisplayName = "Error")]
    public string ErrorMessage { get; set; }
}

public static class TreeRootSaveExecutor
{
    public static List<TreeRootSaveResult> Save(
        IReadOnlyList<DynMemberProvider> rows,
        IReadOnlyList<string> savePaths,
        Action<string, object> saveAction = null)
    {
        saveAction ??= SerializeExt.SerializeData;
        List<TreeRootSaveResult> results = new();
        for (int i = 0; i < rows.Count; i++)
        {
            DynMemberProvider row = rows[i];
            string filename = savePaths[i];
            TreeRootSaveResult result = new()
            {
                NodeNum = (int)row.PropertyByName[TreeRootSavePlanFactory.NodeNumFieldName],
                RootName = row.PropertyByName[TreeRootSavePlanFactory.RootNameFieldName] as string,
                Filename = filename
            };

            try
            {
                saveAction(filename, row.PropertyByName[TreeRootSavePlanFactory.DataFieldName]);
                result.Success = true;
            }
            catch (Exception ex)
            {
                result.Success = false;
                result.ErrorMessage = ex.Message;
            }

            results.Add(result);
        }

        return results;
    }
}

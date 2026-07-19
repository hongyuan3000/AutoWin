using AutoWin.DynType;
using System;
using System.Collections.Generic;

namespace AutoWin.Display;

public static class TreeRootSerializationService
{
    public static List<DynMemberProvider> CreateSavePlan(IEnumerable<DynHost> rootHosts)
    {
        return TreeRootSavePlanFactory.Create(rootHosts);
    }

    public static List<string> ResolveSavePaths(IReadOnlyList<DynMemberProvider> selectedRows, string rootFolder)
    {
        return TreeRootSavePathResolver.ResolveSavePaths(selectedRows, rootFolder);
    }

    public static List<TreeRootSaveResult> SaveRoots(
        IReadOnlyList<DynHost> rootHosts,
        IReadOnlyList<DynMemberProvider> selectedRows,
        IReadOnlyList<string> savePaths,
        Action<string, object> saveAction = null)
    {
        List<TreeRootSaveResult> results = TreeRootSaveExecutor.Save(selectedRows, savePaths, saveAction);
        TreeRootSaveMetadataUpdater.UpdateSuccessfulSaves(rootHosts, selectedRows, results);
        return results;
    }

    public static List<TreeRootLoadResult> LoadRoots(
        IEnumerable<string> filenames,
        Func<string, DynHost> loadHost = null)
    {
        return TreeRootLoadExecutor.Load(filenames, loadHost);
    }
}

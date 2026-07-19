using AutoWin.DynType;
using System.Collections.Generic;
using System.IO;

namespace AutoWin.Display;

public static class TreeRootSavePathResolver
{
    public static List<string> ResolveSavePaths(IEnumerable<DynMemberProvider> rows, string rootFolder)
    {
        List<string> paths = new();
        Dictionary<string, int> generatedNameCounts = new();

        foreach (DynMemberProvider row in rows)
        {
            string filename = row.PropertyByName[TreeRootSavePlanFactory.FilenameFieldName] as string;
            string path = ResolveSavePath(row, rootFolder, generatedNameCounts, filename);
            paths.Add(path);
        }

        return paths;
    }

    public static string ResolveSavePath(DynMemberProvider row, string rootFolder)
    {
        string filename = row.PropertyByName[TreeRootSavePlanFactory.FilenameFieldName] as string;
        return ResolveSavePath(row, rootFolder, new Dictionary<string, int>(), filename);
    }

    private static string ResolveSavePath(DynMemberProvider row, string rootFolder, Dictionary<string, int> generatedNameCounts, string filename)
    {
        if (string.IsNullOrWhiteSpace(filename))
        {
            filename = GenerateFilename(row, generatedNameCounts);
        }
        else if (!Path.IsPathRooted(filename))
        {
            filename = SuggestedFilename.WithExtension(filename, ".ser");
        }

        return Path.IsPathRooted(filename) ? filename : Path.Combine(rootFolder, filename);
    }

    private static string GenerateFilename(DynMemberProvider row, Dictionary<string, int> generatedNameCounts)
    {
        string rootName = row.PropertyByName[TreeRootSavePlanFactory.RootNameFieldName] as string;
        if (string.IsNullOrWhiteSpace(rootName))
        {
            rootName = "Root_" + row.PropertyByName[TreeRootSavePlanFactory.NodeNumFieldName];
        }

        string baseName = SuggestedFilename.FromDisplayText(rootName, "Root");
        generatedNameCounts.TryGetValue(baseName, out int count);
        count++;
        generatedNameCounts[baseName] = count;

        string uniqueName = count == 1 ? baseName : baseName + "_" + count;
        return SuggestedFilename.WithExtension(uniqueName, ".ser");
    }
}

using System.Collections.Generic;
using System.IO;

namespace AutoWin.Display;

public static class TreeRootSaveConflictResolver
{
    public static List<string> FindExistingFiles(IEnumerable<string> paths)
    {
        List<string> existingFiles = new();
        HashSet<string> seen = new(System.StringComparer.OrdinalIgnoreCase);
        foreach (string path in paths)
        {
            if (File.Exists(path) && seen.Add(path))
            {
                existingFiles.Add(path);
            }
        }
        return existingFiles;
    }

    public static List<string> AutoSuffixExistingFiles(IEnumerable<string> paths)
    {
        List<string> resolvedPaths = new();
        HashSet<string> reservedPaths = new(System.StringComparer.OrdinalIgnoreCase);
        foreach (string path in paths)
        {
            string resolvedPath = path;
            if (File.Exists(resolvedPath) || reservedPaths.Contains(resolvedPath))
            {
                resolvedPath = GetAvailablePath(resolvedPath, reservedPaths);
            }

            resolvedPaths.Add(resolvedPath);
            reservedPaths.Add(resolvedPath);
        }
        return resolvedPaths;
    }

    public static string GetAvailablePath(string path)
    {
        return GetAvailablePath(path, new HashSet<string>(System.StringComparer.OrdinalIgnoreCase));
    }

    private static string GetAvailablePath(string path, HashSet<string> reservedPaths)
    {
        string directory = Path.GetDirectoryName(path);
        string filenameWithoutExtension = Path.GetFileNameWithoutExtension(path);
        string extension = Path.GetExtension(path);

        int suffix = 2;
        string candidate;
        do
        {
            candidate = Path.Combine(directory, filenameWithoutExtension + "_" + suffix + extension);
            suffix++;
        }
        while (File.Exists(candidate) || reservedPaths.Contains(candidate));

        return candidate;
    }
}

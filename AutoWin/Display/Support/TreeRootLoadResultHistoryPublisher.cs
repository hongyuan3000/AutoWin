using System.Collections.Generic;
using System.Linq;

namespace AutoWin.Display;

public static class TreeRootLoadResultHistoryPublisher
{
    public const string ResultName = "Tree Root Load Results";

    public static bool PublishSuccessfulLoads(IEnumerable<TreeRootLoadResult> results)
    {
        List<TreeRootLoadResult> successfulResults = (results ?? [])
            .Where(result => result?.Success == true && result.Host is not null)
            .ToList();
        if (successfulResults.Count == 0)
        {
            return false;
        }

        string resultName = CreateResultName(successfulResults);
        string note = CreateResultNote(successfulResults);
        ResultHistoryService.Current.Add(new RunResult(null, successfulResults, resultName, note));
        return true;
    }

    private static string CreateResultName(List<TreeRootLoadResult> results)
    {
        return results.Count == 1
            ? "Loaded Root: " + FormatRootName(results[0])
            : "Loaded Roots (" + results.Count + ")";
    }

    private static string CreateResultNote(List<TreeRootLoadResult> results)
    {
        return results.Count == 1
            ? "Loaded tree root: " + FormatRootName(results[0])
            : "Loaded tree roots: " + string.Join(", ", results.Select(FormatRootName));
    }

    private static string FormatRootName(TreeRootLoadResult result)
    {
        return string.IsNullOrWhiteSpace(result.RootName)
            ? result.Filename
            : result.RootName;
    }
}

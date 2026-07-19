using AutoWin.DynType;
using System;
using System.Collections.Generic;

namespace AutoWin.Display;

public class TreeRootLoadResult
{
    [DisplayMemberDyn(DisplayName = "File Name")]
    public string Filename { get; set; }

    [DisplayMemberDyn(DisplayName = "Root Name")]
    public string RootName { get; set; }

    public bool Success { get; set; }

    [DisplayMemberDyn(DisplayName = "Error")]
    public string ErrorMessage { get; set; }

    [DisplayMemberDyn(NotDisplayed = true)]
    public DynHost Host { get; set; }
}

public static class TreeRootLoadExecutor
{
    public static List<TreeRootLoadResult> Load(
        IEnumerable<string> filenames,
        Func<string, DynHost> loadHost = null)
    {
        loadHost ??= SerializedRootHostFactory.CreateFromFile;
        List<TreeRootLoadResult> results = new();

        foreach (string filename in filenames)
        {
            TreeRootLoadResult result = new()
            {
                Filename = filename
            };

            try
            {
                DynHost host = loadHost(filename);
                result.Host = host;
                result.RootName = host?.DefDp?.Name;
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

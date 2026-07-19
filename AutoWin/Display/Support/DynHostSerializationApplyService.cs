using AutoWin.DynType;
using System;
using System.Collections.Generic;

namespace AutoWin.Display;

public class DynHostApplyIssue
{
    public string Severity { get; set; }
    public string Message { get; set; }
    public string MemberPath { get; set; }
}

public class DynHostApplyResult
{
    public bool Success { get; set; }
    public string ErrorMessage { get; set; }
    public DynHost ReplacementHost { get; set; }
    public List<DynHostApplyIssue> Issues { get; } = new();
}

public static class DynHostSerializationApplyService
{
    public static DynHostApplyResult Apply(DynHost targetHost, DynHost loadedHost)
    {
        if (targetHost is null)
        {
            return Failure("No host to update.");
        }

        if (loadedHost is null)
        {
            return Failure("No deserialized host to apply.");
        }

        if (targetHost.ParentHost is null)
        {
            loadedHost.ParentHost = null;
            loadedHost.RebuildAttachedExtensionMembers();
            return new DynHostApplyResult
            {
                Success = true,
                ReplacementHost = loadedHost
            };
        }

        if (loadedHost.Data is not null && !targetHost.DefType.IsAssignableFrom(loadedHost.Data.GetType()))
        {
            return Failure(
                "Deserialized host data is not compatible with this node type.",
                memberPath: targetHost.DefDp?.Name);
        }

        try
        {
            targetHost.ReplaceExtensionMembers(loadedHost.ExtensionMembers);
            targetHost.Data = loadedHost.Data;
        }
        catch (ArgumentException ex)
        {
            return Failure(ex.Message);
        }

        return new DynHostApplyResult
        {
            Success = true
        };
    }

    private static DynHostApplyResult Failure(string message, string memberPath = null)
    {
        DynHostApplyResult result = new()
        {
            Success = false,
            ErrorMessage = message
        };
        result.Issues.Add(new DynHostApplyIssue
        {
            Severity = "Error",
            Message = message,
            MemberPath = memberPath
        });
        return result;
    }
}

using System;
using AutoWin.DynType;

namespace AutoWin.ReflectionScript;

public sealed class ReflectionScriptPrototypeSnapshotRestoreResult
{
    public bool Success { get; init; }

    public string Status { get; init; } = "";

    public string Message { get; init; } = "";

    public string SnapshotTypeName { get; init; } = "";

    public string TargetTypeName { get; init; } = "";

    public ReflectionScriptPrototypeStateCloneReport StateCloneReport { get; init; }
}

public sealed class ReflectionScriptPrototypeSnapshotRestoreService
{
    public ReflectionScriptPrototypeSnapshotRestoreResult PreviewRestore(
        DynHost targetHost,
        DynHost snapshotHost,
        ReflectionScriptPrototypeStateCloneOptions options = null)
    {
        return RestoreCore(targetHost, snapshotHost, options, dryRun: true);
    }

    public ReflectionScriptPrototypeSnapshotRestoreResult Restore(
        DynHost targetHost,
        DynHost snapshotHost,
        ReflectionScriptPrototypeStateCloneOptions options = null)
    {
        return RestoreCore(targetHost, snapshotHost, options, dryRun: false);
    }

    private static ReflectionScriptPrototypeSnapshotRestoreResult RestoreCore(
        DynHost targetHost,
        DynHost snapshotHost,
        ReflectionScriptPrototypeStateCloneOptions options,
        bool dryRun)
    {
        if (targetHost is null)
        {
            return Error("TargetMissing", "Target host is required.");
        }

        if (snapshotHost is null)
        {
            return Error("SnapshotMissing", "Snapshot host is required.");
        }

        if (targetHost.Data is null)
        {
            return Error("TargetDataMissing", "Target host has no data instance to restore.");
        }

        if (snapshotHost.Data is null)
        {
            return Error("SnapshotDataMissing", "Snapshot host has no data instance to copy from.");
        }

        options = CloneOptions(options);
        options.DryRun = dryRun;
        try
        {
            ReflectionScriptPrototypeStateCloneReport report =
                ReflectionScriptPrototypeStateCloneUtility.CopyInstanceState(snapshotHost.Data, targetHost.Data, options);
            return new ReflectionScriptPrototypeSnapshotRestoreResult
            {
                Success = report.ErrorCount == 0,
                Status = dryRun ? "Preview" : "Restored",
                Message = dryRun
                    ? "Snapshot state restore preview completed."
                    : "Snapshot state restored to current host data.",
                SnapshotTypeName = snapshotHost.Data.GetType().FullName ?? snapshotHost.Data.GetType().Name,
                TargetTypeName = targetHost.Data.GetType().FullName ?? targetHost.Data.GetType().Name,
                StateCloneReport = report
            };
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or System.Reflection.TargetInvocationException)
        {
            return Error("RestoreError", ex.Message);
        }
    }

    private static ReflectionScriptPrototypeStateCloneOptions CloneOptions(ReflectionScriptPrototypeStateCloneOptions options)
    {
        options ??= new ReflectionScriptPrototypeStateCloneOptions();
        return new ReflectionScriptPrototypeStateCloneOptions
        {
            IncludeFields = options.IncludeFields,
            IncludeProperties = options.IncludeProperties,
            IncludeNonPublic = options.IncludeNonPublic,
            IncludeReadonlyFields = options.IncludeReadonlyFields,
            ThrowOnError = options.ThrowOnError
        };
    }

    private static ReflectionScriptPrototypeSnapshotRestoreResult Error(string status, string message)
    {
        return new ReflectionScriptPrototypeSnapshotRestoreResult
        {
            Success = false,
            Status = status,
            Message = message
        };
    }
}

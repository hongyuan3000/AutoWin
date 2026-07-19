namespace WinAutomator.Api;

using System.IO;
using System.Text.RegularExpressions;

public static partial class WinFiles
{
    public static FileBatchResult BatchCopy(
        IEnumerable<string> sourcePaths,
        string destinationDirectory,
        FileCollisionPolicy collisionPolicy = FileCollisionPolicy.Fail)
        => BatchTransfer(sourcePaths, destinationDirectory, collisionPolicy, move: false);

    public static FileBatchResult BatchMove(
        IEnumerable<string> sourcePaths,
        string destinationDirectory,
        FileCollisionPolicy collisionPolicy = FileCollisionPolicy.Fail)
        => BatchTransfer(sourcePaths, destinationDirectory, collisionPolicy, move: true);

    public static FileBatchResult PlanBatchRename(BatchRenameOptions options)
        => BuildRenamePlan(options).Result;

    public static FileBatchResult ExecuteBatchRename(BatchRenameOptions options)
    {
        RenamePlan plan = BuildRenamePlan(options);
        if (!plan.Result.Succeeded || plan.Entries.Count == 0)
        {
            plan.Result.PreviewOnly = false;
            return plan.Result;
        }

        plan.Result.PreviewOnly = false;
        Dictionary<RenamePlanEntry, string> stagedSources = [];
        Dictionary<string, string> stagedCollisions = new(StringComparer.OrdinalIgnoreCase);
        List<RenamePlanEntry> completed = [];
        try
        {
            HashSet<string> sourceSet = plan.Entries
                .Select(entry => entry.SourcePath)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            foreach (RenamePlanEntry entry in plan.Entries)
            {
                if ((File.Exists(entry.DestinationPath) || Directory.Exists(entry.DestinationPath))
                    && !sourceSet.Contains(entry.DestinationPath))
                {
                    string backup = CreateTemporarySibling(entry.DestinationPath);
                    MovePath(entry.DestinationPath, backup);
                    stagedCollisions[entry.DestinationPath] = backup;
                }
            }

            foreach (RenamePlanEntry entry in plan.Entries)
            {
                string temporary = CreateTemporarySibling(entry.SourcePath);
                MovePath(entry.SourcePath, temporary);
                stagedSources[entry] = temporary;
            }

            foreach (RenamePlanEntry entry in plan.Entries)
            {
                MovePath(stagedSources[entry], entry.DestinationPath);
                completed.Add(entry);
                entry.Result.Succeeded = true;
                entry.Result.Message = "Renamed to " + entry.DestinationPath + ".";
            }

            foreach (string backup in stagedCollisions.Values)
            {
                DeletePath(backup);
            }
            plan.Result.Succeeded = true;
            plan.Result.Message = "Renamed " + completed.Count + " item(s).";
            return plan.Result;
        }
        catch (Exception ex)
        {
            bool rolledBack = true;
            foreach (RenamePlanEntry entry in completed.AsEnumerable().Reverse())
            {
                try
                {
                    if (File.Exists(entry.DestinationPath) || Directory.Exists(entry.DestinationPath))
                    {
                        MovePath(entry.DestinationPath, entry.SourcePath);
                    }
                }
                catch (Exception)
                {
                    rolledBack = false;
                }
            }
            foreach ((RenamePlanEntry entry, string temporary) in stagedSources)
            {
                try
                {
                    if ((File.Exists(temporary) || Directory.Exists(temporary))
                        && !File.Exists(entry.SourcePath)
                        && !Directory.Exists(entry.SourcePath))
                    {
                        MovePath(temporary, entry.SourcePath);
                    }
                }
                catch (Exception)
                {
                    rolledBack = false;
                }
            }
            foreach ((string destination, string backup) in stagedCollisions)
            {
                try
                {
                    if ((File.Exists(backup) || Directory.Exists(backup))
                        && !File.Exists(destination)
                        && !Directory.Exists(destination))
                    {
                        MovePath(backup, destination);
                    }
                }
                catch (Exception)
                {
                    rolledBack = false;
                }
            }

            plan.Result.Succeeded = false;
            plan.Result.RolledBack = rolledBack;
            foreach (FileOperationResult operation in plan.Result.Operations.Where(operation => !operation.Skipped))
            {
                operation.Succeeded = false;
                operation.Message = rolledBack
                    ? "Not applied; the batch was rolled back."
                    : "The batch did not complete. Verify this item before retrying.";
            }
            plan.Result.Message = "Batch rename failed: " + ex.Message
                + (rolledBack ? " Changes were rolled back." : " Some changes could not be rolled back.");
            plan.Result.Operations.Add(FileOperationResult.Failure(
                FileOperationKind.Rename,
                "",
                "",
                ex));
            return plan.Result;
        }
    }

    public static FileBatchResult BatchRename(
        string rootPath,
        string searchPattern = "*",
        string findText = "",
        string replacementText = "",
        bool useRegularExpression = false,
        string prefix = "",
        string suffix = "",
        string nameTemplate = "{name}",
        int sequenceStart = 1,
        int sequenceDigits = 3,
        string newExtension = "",
        bool includeDirectories = false,
        bool recursive = false,
        FileCollisionPolicy collisionPolicy = FileCollisionPolicy.Fail,
        bool previewOnly = true)
    {
        BatchRenameOptions options = new()
        {
            RootPath = rootPath,
            SearchPattern = searchPattern,
            FindText = findText,
            ReplacementText = replacementText,
            UseRegularExpression = useRegularExpression,
            Prefix = prefix,
            Suffix = suffix,
            NameTemplate = nameTemplate,
            SequenceStart = sequenceStart,
            SequenceDigits = sequenceDigits,
            NewExtension = newExtension,
            IncludeDirectories = includeDirectories,
            Recursive = recursive,
            CollisionPolicy = collisionPolicy
        };
        return previewOnly ? PlanBatchRename(options) : ExecuteBatchRename(options);
    }

    public static FileBatchResult BatchAddPrefix(
        string rootPath,
        string prefix,
        string searchPattern = "*",
        bool includeDirectories = false,
        bool recursive = false,
        bool previewOnly = true)
        => BatchRename(
            rootPath,
            searchPattern,
            prefix: prefix,
            includeDirectories: includeDirectories,
            recursive: recursive,
            previewOnly: previewOnly);

    public static FileBatchResult BatchReplaceText(
        string rootPath,
        string findText,
        string replacementText,
        string searchPattern = "*",
        bool useRegularExpression = false,
        bool includeDirectories = false,
        bool recursive = false,
        bool previewOnly = true)
        => BatchRename(
            rootPath,
            searchPattern,
            findText,
            replacementText,
            useRegularExpression,
            includeDirectories: includeDirectories,
            recursive: recursive,
            previewOnly: previewOnly);

    public static FileBatchResult BatchAddSequence(
        string rootPath,
        string searchPattern = "*",
        int sequenceStart = 1,
        int sequenceDigits = 3,
        string separator = "_",
        bool includeDirectories = false,
        bool recursive = false,
        bool previewOnly = true)
        => BatchRename(
            rootPath,
            searchPattern,
            nameTemplate: "{number}" + separator + "{name}",
            sequenceStart: sequenceStart,
            sequenceDigits: sequenceDigits,
            includeDirectories: includeDirectories,
            recursive: recursive,
            previewOnly: previewOnly);

    private static FileBatchResult BatchTransfer(
        IEnumerable<string> sourcePaths,
        string destinationDirectory,
        FileCollisionPolicy collisionPolicy,
        bool move)
    {
        string destination = NormalizePath(destinationDirectory);
        FileBatchResult batch = new() { PreviewOnly = false };
        try
        {
            Directory.CreateDirectory(destination);
            foreach (string source in sourcePaths ?? [])
            {
                string fullSource = NormalizePath(source);
                string name = Path.GetFileName(fullSource.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
                FileOperationResult result = move
                    ? Move(fullSource, Path.Combine(destination, name), collisionPolicy)
                    : Copy(fullSource, Path.Combine(destination, name), collisionPolicy);
                batch.Operations.Add(result);
            }
            batch.Succeeded = batch.Operations.All(operation => operation.Succeeded);
            batch.Message = (move ? "Moved " : "Copied ") + batch.SucceededCount + " item(s)"
                + (batch.FailedCount == 0 ? "." : "; " + batch.FailedCount + " failed.");
        }
        catch (Exception ex)
        {
            batch.Operations.Add(FileOperationResult.Failure(
                move ? FileOperationKind.Move : FileOperationKind.Copy,
                "",
                destination,
                ex));
            batch.Message = ex.Message;
        }
        return batch;
    }

    private static RenamePlan BuildRenamePlan(BatchRenameOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        FileBatchResult result = new() { PreviewOnly = true };
        List<RenamePlanEntry> entries = [];
        try
        {
            if (options.Recursive && options.IncludeDirectories)
            {
                throw new InvalidOperationException(
                    "Recursive batch rename can rename files or top-level folders, but cannot rename folders and their descendants in one operation.");
            }
            FileQuery query = Query(
                options.RootPath,
                options.SearchPattern,
                options.Recursive,
                options.IncludeFiles,
                options.IncludeDirectories,
                Math.Clamp(options.MaximumItems, 0, 100000));
            query.Sort = FileQuerySort.Name;
            IReadOnlyList<FileItemInfo> items = query.Execute();
            HashSet<string> sourcePaths = items.Select(item => item.FullPath).ToHashSet(StringComparer.OrdinalIgnoreCase);
            HashSet<string> destinations = new(StringComparer.OrdinalIgnoreCase);
            int sequence = options.SequenceStart;
            foreach (FileItemInfo item in items)
            {
                string destinationName = BuildRenameName(item, options, sequence++);
                ValidateFileName(destinationName);
                string destination = Path.Combine(Path.GetDirectoryName(item.FullPath) ?? "", destinationName);
                if (string.Equals(item.FullPath, destination, StringComparison.Ordinal))
                {
                    continue;
                }
                if (!destinations.Add(destination))
                {
                    throw new IOException("More than one item would be renamed to " + destination + ".");
                }

                bool externalCollision = (File.Exists(destination) || Directory.Exists(destination))
                    && !sourcePaths.Contains(destination);
                if (externalCollision && options.CollisionPolicy == FileCollisionPolicy.Fail)
                {
                    throw new IOException("The destination already exists: " + destination + ".");
                }
                if (externalCollision && options.CollisionPolicy == FileCollisionPolicy.Skip)
                {
                    result.Operations.Add(new FileOperationResult
                    {
                        Operation = FileOperationKind.Rename,
                        Succeeded = true,
                        Skipped = true,
                        SourcePath = item.FullPath,
                        DestinationPath = destination,
                        Message = "Would skip because the destination exists."
                    });
                    continue;
                }
                if (externalCollision && options.CollisionPolicy == FileCollisionPolicy.RenameNew)
                {
                    destination = CreateUniquePlannedPath(destination, destinations);
                    destinations.Add(destination);
                }

                FileOperationResult operation = new()
                {
                    Operation = FileOperationKind.Rename,
                    Succeeded = true,
                    SourcePath = item.FullPath,
                    DestinationPath = destination,
                    Message = "Would rename to " + destination + "."
                };
                result.Operations.Add(operation);
                entries.Add(new RenamePlanEntry(item.FullPath, destination, item.IsDirectory, operation));
            }
            result.Succeeded = true;
            result.Message = "Prepared " + entries.Count + " rename(s)"
                + (result.SkippedCount == 0 ? "." : "; " + result.SkippedCount + " would be skipped.");
        }
        catch (Exception ex)
        {
            result.Succeeded = false;
            result.Message = ex.Message;
            result.Operations.Add(FileOperationResult.Failure(FileOperationKind.Rename, "", "", ex));
        }
        return new RenamePlan(result, entries);
    }

    private static string BuildRenameName(FileItemInfo item, BatchRenameOptions options, int sequence)
    {
        string extension = item.IsDirectory ? "" : item.Extension;
        string baseName = item.IsDirectory ? item.Name : Path.GetFileNameWithoutExtension(item.Name);
        if (!string.IsNullOrEmpty(options.FindText))
        {
            if (options.UseRegularExpression)
            {
                RegexOptions regexOptions = options.IgnoreCase ? RegexOptions.IgnoreCase : RegexOptions.None;
                baseName = Regex.Replace(baseName, options.FindText, options.ReplacementText ?? "", regexOptions);
            }
            else
            {
                baseName = baseName.Replace(
                    options.FindText,
                    options.ReplacementText ?? "",
                    options.IgnoreCase ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);
            }
        }

        string template = string.IsNullOrWhiteSpace(options.NameTemplate) ? "{name}" : options.NameTemplate;
        bool includesExtension = template.Contains("{ext}", StringComparison.OrdinalIgnoreCase);
        string rendered = template
            .Replace("{name}", baseName, StringComparison.OrdinalIgnoreCase)
            .Replace("{number}", sequence.ToString("D" + Math.Clamp(options.SequenceDigits, 1, 10)), StringComparison.OrdinalIgnoreCase)
            .Replace("{date}", item.LastWriteTime.ToString("yyyyMMdd"), StringComparison.OrdinalIgnoreCase)
            .Replace("{ext}", extension.TrimStart('.'), StringComparison.OrdinalIgnoreCase);
        rendered = (options.Prefix ?? "") + rendered + (options.Suffix ?? "");
        if (item.IsDirectory || includesExtension)
        {
            return rendered;
        }
        string finalExtension = string.IsNullOrWhiteSpace(options.NewExtension)
            ? extension
            : options.NewExtension.StartsWith('.') ? options.NewExtension : "." + options.NewExtension;
        return rendered + finalExtension;
    }

    private static void ValidateFileName(string name)
    {
        if (string.IsNullOrWhiteSpace(name)
            || name is "." or ".."
            || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
        {
            throw new IOException("The batch rule produced an invalid file name: " + name + ".");
        }
    }

    private static string CreateUniquePlannedPath(string destination, IReadOnlySet<string> reserved)
    {
        string directory = Path.GetDirectoryName(destination) ?? "";
        bool isDirectory = Directory.Exists(destination);
        string extension = isDirectory ? "" : Path.GetExtension(destination);
        string name = isDirectory ? Path.GetFileName(destination) : Path.GetFileNameWithoutExtension(destination);
        for (int index = 1; index < 100000; index++)
        {
            string candidate = Path.Combine(directory, name + " (" + index + ")" + extension);
            if (!reserved.Contains(candidate) && !File.Exists(candidate) && !Directory.Exists(candidate))
            {
                return candidate;
            }
        }
        throw new IOException("Could not generate a unique batch rename destination for " + destination + ".");
    }

    private static string CreateTemporarySibling(string path)
    {
        string directory = Path.GetDirectoryName(path) ?? "";
        string temporary;
        do
        {
            temporary = Path.Combine(directory, ".winautomator-" + Guid.NewGuid().ToString("N") + ".tmp");
        }
        while (File.Exists(temporary) || Directory.Exists(temporary));
        return temporary;
    }

    private static void MovePath(string source, string destination)
    {
        if (File.Exists(source))
        {
            File.Move(source, destination);
        }
        else if (Directory.Exists(source))
        {
            Directory.Move(source, destination);
        }
        else
        {
            throw new FileNotFoundException("The staged batch item no longer exists.", source);
        }
    }

    private static void DeletePath(string path)
    {
        if (File.Exists(path))
        {
            File.Delete(path);
        }
        else if (Directory.Exists(path))
        {
            Directory.Delete(path, recursive: true);
        }
    }

    private sealed record RenamePlan(FileBatchResult Result, List<RenamePlanEntry> Entries);

    private sealed record RenamePlanEntry(
        string SourcePath,
        string DestinationPath,
        bool IsDirectory,
        FileOperationResult Result);
}

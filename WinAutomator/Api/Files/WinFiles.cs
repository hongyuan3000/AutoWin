namespace WinAutomator.Api;

using System.Diagnostics;
using System.IO;
using WinAutomator.Recording;

public static partial class WinFiles
{
    public static string Documents => Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);

    public static string Desktop => Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);

    public static string Downloads => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
        "Downloads");

    public static string OneDrive => Environment.GetEnvironmentVariable("OneDrive") ?? "";

    public static string Temp => Path.GetTempPath();

    public static FileTarget Target(string path, FileTargetKind kind = FileTargetKind.Any)
        => new(path, kind);

    public static FileQuery Query(
        string rootPath,
        string searchPattern = "*",
        bool recursive = false,
        bool includeFiles = true,
        bool includeDirectories = false,
        int maximumResults = 1000)
        => new()
        {
            RootPath = NormalizePath(rootPath),
            SearchPattern = string.IsNullOrWhiteSpace(searchPattern) ? "*" : searchPattern.Trim(),
            Recursive = recursive,
            IncludeFiles = includeFiles,
            IncludeDirectories = includeDirectories,
            MaximumResults = maximumResults
        };

    public static string Combine(string path1, string path2) => Path.Combine(path1, path2);

    public static bool Exists(string path) => File.Exists(NormalizePath(path)) || Directory.Exists(NormalizePath(path));

    public static FileItemInfo GetInfo(string path)
        => Target(path).GetInfo();

    public static IReadOnlyList<FileItemInfo> Find(FileQuery query)
    {
        ArgumentNullException.ThrowIfNull(query);
        string root = NormalizePath(query.RootPath);
        if (!Directory.Exists(root))
        {
            return [];
        }

        string pattern = string.IsNullOrWhiteSpace(query.SearchPattern) ? "*" : query.SearchPattern.Trim();
        SearchOption searchOption = query.Recursive ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly;
        IEnumerable<string> paths = Directory.EnumerateFileSystemEntries(root, pattern, searchOption);
        IEnumerable<FileItemInfo> items = paths
            .Where(path => (query.IncludeFiles && File.Exists(path)) || (query.IncludeDirectories && Directory.Exists(path)))
            .Select(FileItemInfo.FromPath);

        if (query.NameMatch != TextMatchMode.Ignore && !string.IsNullOrWhiteSpace(query.Name))
        {
            items = items.Where(item => WindowSelectorMatcher.TextMatches(item.Name, query.Name, query.NameMatch));
        }
        if (!string.IsNullOrWhiteSpace(query.Extension))
        {
            string extension = query.Extension.StartsWith('.') ? query.Extension : "." + query.Extension;
            items = items.Where(item => !item.IsDirectory
                && string.Equals(item.Extension, extension, StringComparison.OrdinalIgnoreCase));
        }
        if (query.MinimumBytes >= 0)
        {
            items = items.Where(item => !item.IsDirectory && item.Length >= query.MinimumBytes);
        }
        if (query.MaximumBytes >= 0)
        {
            items = items.Where(item => !item.IsDirectory && item.Length <= query.MaximumBytes);
        }
        if (query.ModifiedAfter.HasValue)
        {
            items = items.Where(item => item.LastWriteTime >= query.ModifiedAfter.Value);
        }
        if (query.ModifiedBefore.HasValue)
        {
            items = items.Where(item => item.LastWriteTime <= query.ModifiedBefore.Value);
        }

        items = query.Sort switch
        {
            FileQuerySort.NameDescending => items.OrderByDescending(item => item.Name, StringComparer.OrdinalIgnoreCase),
            FileQuerySort.NewestModified => items.OrderByDescending(item => item.LastWriteTime),
            FileQuerySort.OldestModified => items.OrderBy(item => item.LastWriteTime),
            FileQuerySort.Largest => items.OrderByDescending(item => item.Length),
            FileQuerySort.Smallest => items.OrderBy(item => item.Length),
            _ => items.OrderBy(item => item.Name, StringComparer.OrdinalIgnoreCase)
        };
        return items.Take(Math.Clamp(query.MaximumResults, 0, 100000)).ToList();
    }

    public static IReadOnlyList<FileItemInfo> FindFiles(
        string rootPath,
        string searchPattern = "*",
        bool recursive = false,
        int maximumResults = 1000)
        => Query(rootPath, searchPattern, recursive, maximumResults: maximumResults).Execute();

    public static IReadOnlyList<FileItemInfo> FindDirectories(
        string rootPath,
        string searchPattern = "*",
        bool recursive = false,
        int maximumResults = 1000)
        => Query(
            rootPath,
            searchPattern,
            recursive,
            includeFiles: false,
            includeDirectories: true,
            maximumResults).Execute();

    public static IReadOnlyList<FileItemInfo> FindByName(
        string rootPath,
        string name,
        TextMatchMode match = TextMatchMode.Partial,
        bool recursive = false,
        bool includeDirectories = false,
        int maximumResults = 1000)
    {
        FileQuery query = Query(
            rootPath,
            "*",
            recursive,
            includeFiles: true,
            includeDirectories,
            maximumResults);
        query.Name = name ?? "";
        query.NameMatch = string.IsNullOrWhiteSpace(name) ? TextMatchMode.Ignore : match;
        return query.Execute();
    }

    public static FileNewItemWaiter ExpectNewFile(
        string rootPath,
        string searchPattern = "*",
        bool recursive = false)
        => Query(rootPath, searchPattern, recursive).ExpectNew();

    public static FileItemInfo? FindNewest(
        string rootPath,
        string searchPattern = "*",
        bool recursive = false)
    {
        FileQuery query = Query(rootPath, searchPattern, recursive, maximumResults: 1);
        query.Sort = FileQuerySort.NewestModified;
        return query.First();
    }

    public static FileItemInfo? FindOldest(
        string rootPath,
        string searchPattern = "*",
        bool recursive = false)
    {
        FileQuery query = Query(rootPath, searchPattern, recursive, maximumResults: 1);
        query.Sort = FileQuerySort.OldestModified;
        return query.First();
    }

    public static IReadOnlyList<FileItemInfo> FindModifiedToday(
        string rootPath,
        string searchPattern = "*",
        bool recursive = false,
        int maximumResults = 1000)
    {
        FileQuery query = Query(rootPath, searchPattern, recursive, maximumResults: maximumResults);
        query.ModifiedAfter = DateTime.Today;
        query.ModifiedBefore = DateTime.Today.AddDays(1);
        query.Sort = FileQuerySort.NewestModified;
        return query.Execute();
    }

    public static FileOperationResult CreateDirectory(string path)
    {
        string fullPath = NormalizePath(path);
        try
        {
            Directory.CreateDirectory(fullPath);
            return Success(FileOperationKind.CreateDirectory, "", fullPath, "Created directory " + fullPath + ".");
        }
        catch (Exception ex)
        {
            return FileOperationResult.Failure(FileOperationKind.CreateDirectory, "", fullPath, ex);
        }
    }

    public static FileOperationResult Copy(
        string source,
        string destination,
        FileCollisionPolicy collisionPolicy = FileCollisionPolicy.Fail)
        => Transfer(source, destination, collisionPolicy, move: false);

    public static FileOperationResult Move(
        string source,
        string destination,
        FileCollisionPolicy collisionPolicy = FileCollisionPolicy.Fail)
        => Transfer(source, destination, collisionPolicy, move: true);

    public static FileOperationResult CopyToDirectory(
        string source,
        string destinationDirectory,
        FileCollisionPolicy collisionPolicy = FileCollisionPolicy.Fail)
    {
        string fullSource = NormalizePath(source);
        string name = Path.GetFileName(fullSource.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
        return Copy(fullSource, Path.Combine(NormalizePath(destinationDirectory), name), collisionPolicy);
    }

    public static FileOperationResult MoveToDirectory(
        string source,
        string destinationDirectory,
        FileCollisionPolicy collisionPolicy = FileCollisionPolicy.Fail)
    {
        string fullSource = NormalizePath(source);
        string name = Path.GetFileName(fullSource.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
        return Move(fullSource, Path.Combine(NormalizePath(destinationDirectory), name), collisionPolicy);
    }

    public static FileOperationResult Rename(
        string source,
        string newName,
        FileCollisionPolicy collisionPolicy = FileCollisionPolicy.Fail)
    {
        if (string.IsNullOrWhiteSpace(newName)
            || Path.IsPathRooted(newName)
            || newName.IndexOfAny([Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar]) >= 0)
        {
            return FileOperationResult.Failure(
                FileOperationKind.Rename,
                source,
                newName,
                new ArgumentException("Rename requires a file or folder name, not a path.", nameof(newName)));
        }
        string fullSource = NormalizePath(source);
        string destination = Path.Combine(Path.GetDirectoryName(fullSource) ?? "", newName.Trim());
        FileOperationResult result = Transfer(fullSource, destination, collisionPolicy, move: true);
        result.Operation = FileOperationKind.Rename;
        return result;
    }

    public static FileOperationResult DeleteToRecycleBin(string path)
    {
        string fullPath = NormalizePath(path);
        try
        {
            if (File.Exists(fullPath))
            {
                Microsoft.VisualBasic.FileIO.FileSystem.DeleteFile(
                    fullPath,
                    Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs,
                    Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin);
            }
            else if (Directory.Exists(fullPath))
            {
                Microsoft.VisualBasic.FileIO.FileSystem.DeleteDirectory(
                    fullPath,
                    Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs,
                    Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin);
            }
            else
            {
                throw new FileNotFoundException("The file target does not exist.", fullPath);
            }
            return Success(FileOperationKind.DeleteToRecycleBin, fullPath, "", "Moved to the Recycle Bin: " + fullPath + ".");
        }
        catch (Exception ex)
        {
            return FileOperationResult.Failure(FileOperationKind.DeleteToRecycleBin, fullPath, "", ex);
        }
    }

    public static FileOperationResult DeletePermanent(string path, bool recursive = false)
    {
        string fullPath = NormalizePath(path);
        try
        {
            if (File.Exists(fullPath))
            {
                File.Delete(fullPath);
            }
            else if (Directory.Exists(fullPath))
            {
                Directory.Delete(fullPath, recursive);
            }
            else
            {
                throw new FileNotFoundException("The file target does not exist.", fullPath);
            }
            return Success(FileOperationKind.DeletePermanent, fullPath, "", "Permanently deleted " + fullPath + ".");
        }
        catch (Exception ex)
        {
            return FileOperationResult.Failure(FileOperationKind.DeletePermanent, fullPath, "", ex);
        }
    }

    public static FileOperationResult Open(string path)
        => StartShell(FileOperationKind.Open, path, null);

    public static FileOperationResult OpenWith(string path, string applicationPath)
        => StartShell(FileOperationKind.OpenWith, path, applicationPath);

    public static FileOperationResult ShowInExplorer(string path)
    {
        string fullPath = NormalizePath(path);
        try
        {
            if (!File.Exists(fullPath) && !Directory.Exists(fullPath))
            {
                throw new FileNotFoundException("The file target does not exist.", fullPath);
            }
            ProcessStartInfo start = new("explorer.exe") { UseShellExecute = true };
            if (File.Exists(fullPath))
            {
                start.ArgumentList.Add("/select," + fullPath);
            }
            else
            {
                start.ArgumentList.Add(fullPath);
            }
            _ = Process.Start(start);
            return Success(FileOperationKind.ShowInExplorer, fullPath, "", "Opened the item in Explorer.");
        }
        catch (Exception ex)
        {
            return FileOperationResult.Failure(FileOperationKind.ShowInExplorer, fullPath, "", ex);
        }
    }

    public static FileWaitResult WaitForAppear(FileTarget target, int timeoutMilliseconds = 30000)
        => Wait(target, target.Exists, "File target appeared.", "Timed out waiting for the file target.", timeoutMilliseconds);

    public static FileWaitResult WaitForDisappear(FileTarget target, int timeoutMilliseconds = 30000)
        => Wait(target, () => !target.Exists(), "File target disappeared.", "Timed out waiting for the file target to disappear.", timeoutMilliseconds);

    public static FileWaitResult WaitForUnlocked(FileTarget target, int timeoutMilliseconds = 30000)
        => Wait(target, () => target.Exists() && CanOpenExclusively(target), "File target is unlocked.", "Timed out waiting for the file target to unlock.", timeoutMilliseconds);

    public static FileWaitResult WaitForStable(
        FileTarget target,
        int stableMilliseconds = 500,
        int timeoutMilliseconds = 30000)
    {
        int stable = Math.Max(0, stableMilliseconds);
        Stopwatch stopwatch = Stopwatch.StartNew();
        (long Length, DateTime LastWrite)? previous = null;
        long unchangedSince = 0;
        do
        {
            if (target.Exists())
            {
                FileItemInfo item = target.GetInfo();
                (long Length, DateTime LastWrite) current = (item.Length, item.LastWriteTime);
                if (previous == current)
                {
                    if (stopwatch.ElapsedMilliseconds - unchangedSince >= stable)
                    {
                        return WaitSuccess(target, stopwatch, "File target was stable for " + stable + " ms.");
                    }
                }
                else
                {
                    previous = current;
                    unchangedSince = stopwatch.ElapsedMilliseconds;
                }
            }
            else
            {
                previous = null;
                unchangedSince = stopwatch.ElapsedMilliseconds;
            }
            if (timeoutMilliseconds <= 0)
            {
                break;
            }
            AutoWin.AW.Sleep(50);
        }
        while (stopwatch.ElapsedMilliseconds < timeoutMilliseconds);
        return WaitTimeout(target, stopwatch, "Timed out waiting for the file target to become stable.");
    }

    public static FileWaitResult WaitForCount(
        FileQuery query,
        int expectedCount,
        int timeoutMilliseconds = 30000)
    {
        int expected = Math.Max(0, expectedCount);
        Stopwatch stopwatch = Stopwatch.StartNew();
        IReadOnlyList<FileItemInfo> items = [];
        do
        {
            items = query.Execute();
            if (items.Count == expected)
            {
                return new FileWaitResult
                {
                    Succeeded = true,
                    ElapsedMilliseconds = (int)stopwatch.ElapsedMilliseconds,
                    Message = "File query count matched " + expected + ".",
                    Items = items
                };
            }
            if (timeoutMilliseconds <= 0)
            {
                break;
            }
            AutoWin.AW.Sleep(50);
        }
        while (stopwatch.ElapsedMilliseconds < timeoutMilliseconds);
        return new FileWaitResult
        {
            ElapsedMilliseconds = (int)stopwatch.ElapsedMilliseconds,
            Message = "Timed out waiting for file query count " + expected + ".",
            Items = items
        };
    }

    internal static string NormalizePath(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        string expanded = Environment.ExpandEnvironmentVariables(path.Trim());
        if (expanded == "~")
        {
            expanded = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        }
        else if (expanded.StartsWith("~" + Path.DirectorySeparatorChar, StringComparison.Ordinal))
        {
            expanded = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                expanded[2..]);
        }
        return Path.GetFullPath(expanded);
    }

    private static FileOperationResult Transfer(
        string source,
        string destination,
        FileCollisionPolicy collisionPolicy,
        bool move)
    {
        FileOperationKind operation = move ? FileOperationKind.Move : FileOperationKind.Copy;
        string fullSource = NormalizePath(source);
        string fullDestination = NormalizePath(destination);
        try
        {
            bool sourceIsFile = File.Exists(fullSource);
            bool sourceIsDirectory = Directory.Exists(fullSource);
            if (!sourceIsFile && !sourceIsDirectory)
            {
                throw new FileNotFoundException("The source does not exist.", fullSource);
            }
            if (string.Equals(fullSource, fullDestination, StringComparison.OrdinalIgnoreCase))
            {
                throw new IOException("Source and destination are the same path.");
            }

            (fullDestination, bool skipped) = PrepareDestination(fullDestination, collisionPolicy);
            if (skipped)
            {
                return new FileOperationResult
                {
                    Operation = operation,
                    Succeeded = true,
                    Skipped = true,
                    SourcePath = fullSource,
                    DestinationPath = fullDestination,
                    Message = "Skipped because the destination exists."
                };
            }

            Directory.CreateDirectory(Path.GetDirectoryName(fullDestination) ?? ".");
            if (sourceIsFile)
            {
                if (move)
                {
                    File.Move(fullSource, fullDestination);
                }
                else
                {
                    File.Copy(fullSource, fullDestination);
                }
            }
            else if (move)
            {
                Directory.Move(fullSource, fullDestination);
            }
            else
            {
                CopyDirectory(fullSource, fullDestination);
            }
            return Success(operation, fullSource, fullDestination, (move ? "Moved to " : "Copied to ") + fullDestination + ".");
        }
        catch (Exception ex)
        {
            return FileOperationResult.Failure(operation, fullSource, fullDestination, ex);
        }
    }

    private static (string Destination, bool Skipped) PrepareDestination(
        string destination,
        FileCollisionPolicy collisionPolicy)
    {
        if (!File.Exists(destination) && !Directory.Exists(destination))
        {
            return (destination, false);
        }
        return collisionPolicy switch
        {
            FileCollisionPolicy.Skip => (destination, true),
            FileCollisionPolicy.RenameNew => (CreateUniquePath(destination), false),
            FileCollisionPolicy.Overwrite => (DeleteExisting(destination), false),
            _ => throw new IOException("The destination already exists: " + destination + ".")
        };
    }

    private static string DeleteExisting(string path)
    {
        if (File.Exists(path))
        {
            File.Delete(path);
        }
        else
        {
            Directory.Delete(path, recursive: true);
        }
        return path;
    }

    internal static string CreateUniquePath(string path)
    {
        string? directory = Path.GetDirectoryName(path);
        bool isDirectory = Directory.Exists(path);
        string extension = isDirectory ? "" : Path.GetExtension(path);
        string name = isDirectory ? Path.GetFileName(path) : Path.GetFileNameWithoutExtension(path);
        for (int index = 1; index < 100000; index++)
        {
            string candidate = Path.Combine(directory ?? "", name + " (" + index + ")" + extension);
            if (!File.Exists(candidate) && !Directory.Exists(candidate))
            {
                return candidate;
            }
        }
        throw new IOException("Could not generate a unique destination for " + path + ".");
    }

    private static void CopyDirectory(string source, string destination)
    {
        Directory.CreateDirectory(destination);
        foreach (string file in Directory.EnumerateFiles(source))
        {
            File.Copy(file, Path.Combine(destination, Path.GetFileName(file)));
        }
        foreach (string directory in Directory.EnumerateDirectories(source))
        {
            CopyDirectory(directory, Path.Combine(destination, Path.GetFileName(directory)));
        }
    }

    private static bool CanOpenExclusively(FileTarget target)
    {
        if (target.IsDirectory())
        {
            return true;
        }
        try
        {
            using FileStream stream = new(target.Path, FileMode.Open, FileAccess.Read, FileShare.None);
            return true;
        }
        catch (IOException)
        {
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
    }

    private static FileWaitResult Wait(
        FileTarget target,
        Func<bool> condition,
        string successMessage,
        string timeoutMessage,
        int timeoutMilliseconds)
    {
        Stopwatch stopwatch = Stopwatch.StartNew();
        do
        {
            if (condition())
            {
                return WaitSuccess(target, stopwatch, successMessage);
            }
            if (timeoutMilliseconds <= 0)
            {
                break;
            }
            AutoWin.AW.Sleep(50);
        }
        while (stopwatch.ElapsedMilliseconds < timeoutMilliseconds);
        return WaitTimeout(target, stopwatch, timeoutMessage);
    }

    private static FileWaitResult WaitSuccess(FileTarget target, Stopwatch stopwatch, string message)
        => new()
        {
            Succeeded = true,
            ElapsedMilliseconds = (int)stopwatch.ElapsedMilliseconds,
            Message = message,
            Target = target,
            Item = target.Exists() ? target.GetInfo() : null
        };

    private static FileWaitResult WaitTimeout(FileTarget target, Stopwatch stopwatch, string message)
        => new()
        {
            ElapsedMilliseconds = (int)stopwatch.ElapsedMilliseconds,
            Message = message,
            Target = target,
            Item = target.Exists() ? target.GetInfo() : null
        };

    private static FileOperationResult StartShell(
        FileOperationKind operation,
        string path,
        string? applicationPath)
    {
        string fullPath = NormalizePath(path);
        try
        {
            if (!File.Exists(fullPath) && !Directory.Exists(fullPath))
            {
                throw new FileNotFoundException("The file target does not exist.", fullPath);
            }
            ProcessStartInfo start;
            if (string.IsNullOrWhiteSpace(applicationPath))
            {
                start = new ProcessStartInfo(fullPath) { UseShellExecute = true };
            }
            else
            {
                start = new ProcessStartInfo(NormalizePath(applicationPath)) { UseShellExecute = true };
                start.ArgumentList.Add(fullPath);
            }
            _ = Process.Start(start);
            return Success(operation, fullPath, applicationPath ?? "", "Started " + fullPath + ".");
        }
        catch (Exception ex)
        {
            return FileOperationResult.Failure(operation, fullPath, applicationPath ?? "", ex);
        }
    }

    private static FileOperationResult Success(
        FileOperationKind operation,
        string source,
        string destination,
        string message)
        => new()
        {
            Operation = operation,
            Succeeded = true,
            SourcePath = source,
            DestinationPath = destination,
            Message = message
        };
}

public sealed class FileNewItemWaiter
{
    private readonly FileQuery query;
    private readonly HashSet<string> existingPaths;

    internal FileNewItemWaiter(FileQuery query, IEnumerable<string> existingPaths)
    {
        this.query = query;
        this.existingPaths = existingPaths.ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    public FileWaitResult Wait(int timeoutMilliseconds = 30000)
    {
        Stopwatch stopwatch = Stopwatch.StartNew();
        do
        {
            FileItemInfo? item = this.query.Execute().FirstOrDefault(candidate => !this.existingPaths.Contains(candidate.FullPath));
            if (item is not null)
            {
                return new FileWaitResult
                {
                    Succeeded = true,
                    ElapsedMilliseconds = (int)stopwatch.ElapsedMilliseconds,
                    Message = "A new file-system item appeared.",
                    Target = WinFiles.Target(item.FullPath, item.IsDirectory ? FileTargetKind.Directory : FileTargetKind.File),
                    Item = item,
                    Items = [item]
                };
            }
            if (timeoutMilliseconds <= 0)
            {
                break;
            }
            AutoWin.AW.Sleep(50);
        }
        while (stopwatch.ElapsedMilliseconds < timeoutMilliseconds);
        return new FileWaitResult
        {
            ElapsedMilliseconds = (int)stopwatch.ElapsedMilliseconds,
            Message = "Timed out waiting for a new file-system item."
        };
    }
}

namespace WinAutomator.Api;

using System.IO;
using WinAutomator.Recording;

public enum FileTargetKind
{
    Any,
    File,
    Directory
}

public enum FileCollisionPolicy
{
    Fail,
    Overwrite,
    RenameNew,
    Skip
}

public enum FileQuerySort
{
    Name,
    NameDescending,
    NewestModified,
    OldestModified,
    Largest,
    Smallest
}

public enum FileOperationKind
{
    Copy,
    Move,
    Rename,
    DeleteToRecycleBin,
    DeletePermanent,
    CreateDirectory,
    Open,
    OpenWith,
    ShowInExplorer
}

[Serializable]
public sealed class FileItemInfo
{
    public string FullPath { get; set; } = "";

    public string Name { get; set; } = "";

    public string Extension { get; set; } = "";

    public bool IsDirectory { get; set; }

    public long Length { get; set; }

    public DateTime CreationTime { get; set; }

    public DateTime LastWriteTime { get; set; }

    public override string ToString() => (this.IsDirectory ? "Folder: " : "File: ") + this.FullPath;

    internal static FileItemInfo FromPath(string path)
    {
        string fullPath = Path.GetFullPath(path);
        if (Directory.Exists(fullPath))
        {
            DirectoryInfo directory = new(fullPath);
            return new FileItemInfo
            {
                FullPath = directory.FullName,
                Name = directory.Name,
                IsDirectory = true,
                CreationTime = directory.CreationTime,
                LastWriteTime = directory.LastWriteTime
            };
        }

        FileInfo file = new(fullPath);
        return new FileItemInfo
        {
            FullPath = file.FullName,
            Name = file.Name,
            Extension = file.Extension,
            Length = file.Exists ? file.Length : 0,
            CreationTime = file.Exists ? file.CreationTime : default,
            LastWriteTime = file.Exists ? file.LastWriteTime : default
        };
    }
}

[Serializable]
public sealed class FileQuery
{
    public string RootPath { get; set; } = "";

    public string SearchPattern { get; set; } = "*";

    public bool Recursive { get; set; }

    public bool IncludeFiles { get; set; } = true;

    public bool IncludeDirectories { get; set; }

    public string Name { get; set; } = "";

    public TextMatchMode NameMatch { get; set; } = TextMatchMode.Ignore;

    public string Extension { get; set; } = "";

    public long MinimumBytes { get; set; } = -1;

    public long MaximumBytes { get; set; } = -1;

    public DateTime? ModifiedAfter { get; set; }

    public DateTime? ModifiedBefore { get; set; }

    public FileQuerySort Sort { get; set; } = FileQuerySort.Name;

    public int MaximumResults { get; set; } = 1000;

    public IReadOnlyList<FileItemInfo> Execute() => WinFiles.Find(this);

    public FileItemInfo? First() => Execute().FirstOrDefault();

    public FileNewItemWaiter ExpectNew() => new(this, Execute().Select(item => item.FullPath));

    public FileWaitResult WaitForCount(int expectedCount, int timeoutMilliseconds = 30000)
        => WinFiles.WaitForCount(this, expectedCount, timeoutMilliseconds);

    public override string ToString() => $"{RootPath}\\{SearchPattern}";
}

[Serializable]
public sealed class FileOperationResult
{
    public FileOperationKind Operation { get; set; }

    public bool Succeeded { get; set; }

    public bool Skipped { get; set; }

    public string SourcePath { get; set; } = "";

    public string DestinationPath { get; set; } = "";

    public string Message { get; set; } = "";

    public string ErrorType { get; set; } = "";

    public FileTarget? ResultTarget => this.Succeeded && !this.Skipped && !string.IsNullOrWhiteSpace(this.DestinationPath)
        ? WinFiles.Target(this.DestinationPath)
        : null;

    public override string ToString() => (this.Succeeded ? this.Skipped ? "Skipped" : "Succeeded" : "Failed")
        + ": " + this.Message;

    internal static FileOperationResult Failure(
        FileOperationKind operation,
        string source,
        string destination,
        Exception exception)
        => new()
        {
            Operation = operation,
            SourcePath = source,
            DestinationPath = destination,
            Message = exception.Message,
            ErrorType = exception.GetType().FullName ?? exception.GetType().Name
        };
}

[Serializable]
public sealed class FileWaitResult
{
    public bool Succeeded { get; set; }

    public int ElapsedMilliseconds { get; set; }

    public string Message { get; set; } = "";

    public FileTarget? Target { get; set; }

    public FileItemInfo? Item { get; set; }

    public IReadOnlyList<FileItemInfo> Items { get; set; } = [];

    public override string ToString() => this.Message;
}

[Serializable]
public sealed class FileBatchResult
{
    public bool PreviewOnly { get; set; }

    public bool Succeeded { get; set; }

    public bool RolledBack { get; set; }

    public string Message { get; set; } = "";

    public List<FileOperationResult> Operations { get; set; } = [];

    public int SucceededCount => this.Operations.Count(operation => operation.Succeeded && !operation.Skipped);

    public int SkippedCount => this.Operations.Count(operation => operation.Skipped);

    public int FailedCount => this.Operations.Count(operation => !operation.Succeeded);

    public override string ToString() => this.Message;
}

[Serializable]
public sealed class BatchRenameOptions
{
    public string RootPath { get; set; } = "";

    public string SearchPattern { get; set; } = "*";

    public bool Recursive { get; set; }

    public bool IncludeFiles { get; set; } = true;

    public bool IncludeDirectories { get; set; }

    public string FindText { get; set; } = "";

    public string ReplacementText { get; set; } = "";

    public bool UseRegularExpression { get; set; }

    public bool IgnoreCase { get; set; } = true;

    public string Prefix { get; set; } = "";

    public string Suffix { get; set; } = "";

    public string NameTemplate { get; set; } = "{name}";

    public int SequenceStart { get; set; } = 1;

    public int SequenceDigits { get; set; } = 3;

    public string NewExtension { get; set; } = "";

    public FileCollisionPolicy CollisionPolicy { get; set; } = FileCollisionPolicy.Fail;

    public int MaximumItems { get; set; } = 1000;

    public override string ToString() => "Batch rename in " + this.RootPath;
}

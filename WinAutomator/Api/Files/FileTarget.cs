namespace WinAutomator.Api;

using System.IO;

[Serializable]
public sealed class FileTarget
{
    public FileTarget(string path, FileTargetKind kind = FileTargetKind.Any)
    {
        this.Path = WinFiles.NormalizePath(path);
        this.Kind = kind;
    }

    public string Path { get; }

    public FileTargetKind Kind { get; }

    public string Name => System.IO.Path.GetFileName(this.Path.TrimEnd(
        System.IO.Path.DirectorySeparatorChar,
        System.IO.Path.AltDirectorySeparatorChar));

    public string DirectoryPath => this.Kind == FileTargetKind.Directory
        ? this.Path
        : System.IO.Path.GetDirectoryName(this.Path) ?? "";

    public bool Exists() => this.Kind switch
    {
        FileTargetKind.File => File.Exists(this.Path),
        FileTargetKind.Directory => Directory.Exists(this.Path),
        _ => File.Exists(this.Path) || Directory.Exists(this.Path)
    };

    public bool IsFile() => File.Exists(this.Path);

    public bool IsDirectory() => Directory.Exists(this.Path);

    public FileItemInfo GetInfo()
        => Exists()
            ? FileItemInfo.FromPath(this.Path)
            : throw new FileNotFoundException("The file target does not exist.", this.Path);

    public FileWaitResult WaitForAppear(int timeoutMilliseconds = 30000)
        => WinFiles.WaitForAppear(this, timeoutMilliseconds);

    public FileWaitResult WaitForDisappear(int timeoutMilliseconds = 30000)
        => WinFiles.WaitForDisappear(this, timeoutMilliseconds);

    public FileWaitResult WaitForUnlocked(int timeoutMilliseconds = 30000)
        => WinFiles.WaitForUnlocked(this, timeoutMilliseconds);

    public FileWaitResult WaitForStable(
        int stableMilliseconds = 500,
        int timeoutMilliseconds = 30000)
        => WinFiles.WaitForStable(this, stableMilliseconds, timeoutMilliseconds);

    public FileOperationResult CopyTo(
        string destination,
        FileCollisionPolicy collisionPolicy = FileCollisionPolicy.Fail)
        => WinFiles.Copy(this.Path, destination, collisionPolicy);

    public FileOperationResult MoveTo(
        string destination,
        FileCollisionPolicy collisionPolicy = FileCollisionPolicy.Fail)
        => WinFiles.Move(this.Path, destination, collisionPolicy);

    public FileOperationResult CopyToDirectory(
        string destinationDirectory,
        FileCollisionPolicy collisionPolicy = FileCollisionPolicy.Fail)
        => WinFiles.CopyToDirectory(this.Path, destinationDirectory, collisionPolicy);

    public FileOperationResult MoveToDirectory(
        string destinationDirectory,
        FileCollisionPolicy collisionPolicy = FileCollisionPolicy.Fail)
        => WinFiles.MoveToDirectory(this.Path, destinationDirectory, collisionPolicy);

    public FileOperationResult Rename(
        string newName,
        FileCollisionPolicy collisionPolicy = FileCollisionPolicy.Fail)
        => WinFiles.Rename(this.Path, newName, collisionPolicy);

    public FileOperationResult DeleteToRecycleBin() => WinFiles.DeleteToRecycleBin(this.Path);

    public FileOperationResult DeletePermanent(bool recursive = false)
        => WinFiles.DeletePermanent(this.Path, recursive);

    public FileOperationResult Open() => WinFiles.Open(this.Path);

    public FileOperationResult OpenWith(string applicationPath)
        => WinFiles.OpenWith(this.Path, applicationPath);

    public FileOperationResult ShowInExplorer() => WinFiles.ShowInExplorer(this.Path);

    public override string ToString() => this.Path;
}

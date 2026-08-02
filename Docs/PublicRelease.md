# Public Repository Process

## Publication boundary

The author's development workspace contains unrelated experimental applications. They are intentionally excluded from the public repository without being deleted locally.

The public source boundary is:

- `AutoWin`
- `AutoWin.Explorer`
- `AutoWin.WorkQueue.Sample`
- `WinAutomator`
- `WinAutomator.Package`
- public documentation under `Docs`
- the public export script and GitHub build workflow
- root build and community files

`WinAutomator.Package` is included because the built-in `Windows.Media.Ocr` engine requires package identity. It is a wrapper around WinAutomator, not another product.

The following development-workspace projects are not part of the public release:

- AutoWin.GuiQuery
- AutoWin.RobotRace and its tests (unfinished and maintained separately)
- AutoWin.RobotTrainingGame and its tests
- AutoWin.WinInput
- RsTrade
- experimental/sample plugin projects

## Why use an export

Simply removing projects from a Visual Studio solution does not keep their files or Git history out of a new repository. The export script copies only an allowlist into a clean directory. The new GitHub repository should be initialized from that exported directory, not by pushing the existing private development repository.

## Create the export

From the development workspace root:

```powershell
.\scripts\Export-PublicRepository.ps1 -Force
```

If the local PowerShell execution policy blocks scripts, use a process-only bypass that does not change the machine policy:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\Export-PublicRepository.ps1 -Force
```

The default output is `artifacts\public-repository`, which is ignored by the development repository. The script refuses a destination outside the development workspace's `artifacts` directory.

## Validate the export

```powershell
dotnet build artifacts\public-repository\AutoWin\AutoWin.csproj -c Release
dotnet build artifacts\public-repository\AutoWin.Explorer\AutoWin.Explorer.csproj -c Release
dotnet build artifacts\public-repository\AutoWin.WorkQueue.Sample\AutoWin.WorkQueue.Sample.csproj -c Release
dotnet build artifacts\public-repository\WinAutomator\WinAutomator.csproj -c Release
```

Then inspect the top-level directory and search for secrets or private names before creating Git history:

```powershell
Get-ChildItem artifacts\public-repository
git -C artifacts\public-repository status
```

The last command will report that it is not a repository until the GitHub initialization step; that is expected.

## Create the new GitHub repository

Only after review:

1. Create an empty public GitHub repository named `AutoWin` without a generated README, license, or `.gitignore`.
2. Initialize Git in `artifacts\public-repository`.
3. Configure the author's verified Git name and email.
4. Commit the exported contents as the initial public release.
5. Add the GitHub remote and push the `main` branch.
6. Clone the GitHub URL to another clean folder and repeat the Release builds.

GitHub Actions also builds both normal projects on Windows after every push and pull request. The MSIX wrapper remains a separate Visual Studio packaging/signing verification.

Exact commands will be supplied when the GitHub repository is created so the verified username and URL are used rather than guessed.

## Before each later release

- Update source and documentation in the development workspace.
- Re-run the allowlisted export.
- Review differences in the public repository before committing.
- Never copy user settings, `%AppData%\WinAutomator`, recordings, managed browser profiles, certificates, package signing keys, or demo output.

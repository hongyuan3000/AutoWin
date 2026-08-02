[CmdletBinding()]
param(
    [string]$Destination = "artifacts\public-repository",
    [switch]$Force,
    [switch]$AllowMissingLicense
)

$ErrorActionPreference = "Stop"

$workspaceRoot = [System.IO.Path]::GetFullPath((Join-Path $PSScriptRoot ".."))
$artifactsRoot = [System.IO.Path]::GetFullPath((Join-Path $workspaceRoot "artifacts"))
$destinationPath = if ([System.IO.Path]::IsPathRooted($Destination)) {
    [System.IO.Path]::GetFullPath($Destination)
}
else {
    [System.IO.Path]::GetFullPath((Join-Path $workspaceRoot $Destination))
}

$allowedPrefix = $artifactsRoot.TrimEnd([System.IO.Path]::DirectorySeparatorChar) + [System.IO.Path]::DirectorySeparatorChar
if (-not $destinationPath.StartsWith($allowedPrefix, [System.StringComparison]::OrdinalIgnoreCase)) {
    throw "The public export destination must be a child of '$artifactsRoot'."
}

if ($destinationPath.Equals($artifactsRoot, [System.StringComparison]::OrdinalIgnoreCase)) {
    throw "The artifacts root itself cannot be used as the public export destination."
}

if (Test-Path -LiteralPath $destinationPath) {
    if (-not $Force) {
        throw "Destination '$destinationPath' already exists. Re-run with -Force to replace this allowlisted export."
    }

    $resolvedDestination = [System.IO.Path]::GetFullPath((Resolve-Path -LiteralPath $destinationPath).Path)
    if (-not $resolvedDestination.StartsWith($allowedPrefix, [System.StringComparison]::OrdinalIgnoreCase)) {
        throw "Refusing to remove a destination outside '$artifactsRoot'."
    }

    Remove-Item -LiteralPath $resolvedDestination -Recurse -Force
}

New-Item -ItemType Directory -Path $destinationPath | Out-Null

function Copy-PublicTree {
    param([Parameter(Mandatory)][string]$RelativePath)

    $source = Join-Path $workspaceRoot $RelativePath
    if (-not (Test-Path -LiteralPath $source -PathType Container)) {
        throw "Required source directory '$source' was not found."
    }

    $target = Join-Path $destinationPath $RelativePath
    New-Item -ItemType Directory -Path $target -Force | Out-Null

    & robocopy $source $target /E /XD bin obj .vs TestResults AppPackages BundleArtifacts /XF *.user *.suo *.pfx *.appx *.appxbundle *.appxupload *.binlog /NFL /NDL /NJH /NJS /NP | Out-Null
    if ($LASTEXITCODE -gt 7) {
        throw "robocopy failed for '$RelativePath' with exit code $LASTEXITCODE."
    }
}

foreach ($directory in @(
    ".github",
    "AutoWin",
    "AutoWin.Explorer",
    "AutoWin.WorkQueue.Sample",
    "WinAutomator",
    "WinAutomator.Package",
    "Docs",
    "scripts")) {
    Copy-PublicTree -RelativePath $directory
}

$rootFiles = @(
    ".editorconfig",
    ".gitattributes",
    ".gitignore",
    ".vsconfig",
    "AUTHORS.md",
    "CHANGELOG.md",
    "CONTRIBUTING.md",
    "NuGet.Config",
    "README.md",
    "SECURITY.md"
)

foreach ($relativeFile in $rootFiles) {
    $sourceFile = Join-Path $workspaceRoot $relativeFile
    if (-not (Test-Path -LiteralPath $sourceFile -PathType Leaf)) {
        throw "Required public file '$sourceFile' was not found."
    }

    Copy-Item -LiteralPath $sourceFile -Destination (Join-Path $destinationPath $relativeFile)
}

$licensePath = Join-Path $workspaceRoot "LICENSE"
if (Test-Path -LiteralPath $licensePath -PathType Leaf) {
    Copy-Item -LiteralPath $licensePath -Destination (Join-Path $destinationPath "LICENSE")
}
elseif (-not $AllowMissingLicense) {
    throw "LICENSE is required for a publishable export. Choose and add the license, or use -AllowMissingLicense only for a local draft review."
}

Copy-Item -LiteralPath (Join-Path $workspaceRoot "AutoWin.Public.sln") -Destination (Join-Path $destinationPath "AutoWin.sln")

$excludedNames = @(
    "AutoWin.GuiQuery",
    "AutoWin.RobotRace",
    "AutoWin.RobotRace.Tests",
    "AutoWin.RobotTrainingGame",
    "AutoWin.RobotTrainingGame.Tests",
    "AutoWin.WinInput",
    "RsTrade"
)

foreach ($excludedName in $excludedNames) {
    if (Test-Path -LiteralPath (Join-Path $destinationPath $excludedName)) {
        throw "Excluded project '$excludedName' appeared in the public export."
    }
}

Write-Output "Public repository export created at: $destinationPath"
if (-not (Test-Path -LiteralPath (Join-Path $destinationPath "LICENSE"))) {
    Write-Warning "This is a draft export without a license. Do not publish it."
}

# WinAutomator.Package

`WinAutomator.Package` is the MSIX identity and deployment wrapper for `WinAutomator`. It contains the package manifest and visual assets but no separate application logic.

The wrapper is required when using WinAutomator's default `Windows.Media.Ocr` engine. [Microsoft supports the `Windows.Media.Ocr` namespace in desktop applications only when the process has package identity](https://learn.microsoft.com/en-us/uwp/api/windows.media.ocr?view=winrt-26100). Use `WinAutomator\WinAutomator.csproj` for the normal fast development loop and for automation features that do not need package identity; run this project when testing or distributing built-in OCR.

## Visual Studio test loop

1. Install the components listed in `..\.vsconfig` if they are not already installed.
2. Open `AutoWin.sln`.
3. Set `WinAutomator.Package` as the startup project.
4. In the package manifest signing tab, create or select a test certificate.
5. Press F5.

The package identity is:

```xml
Name="DynHost.WinAutomator"
Publisher="CN=Henry"
```

Keep those values stable while testing. Changing either one creates a different package identity.

## Development signing

The checked-in manifest identity is a development identity. Before distributing an MSIX binary, choose a stable production identity, configure a trusted signing certificate or Store identity, increment package versions, and test installation and upgrade behavior. Never commit a private signing key or `.pfx` file.

## Build prerequisites

The package project needs both MSIX packaging tools and a UAP-capable Windows SDK. Visual Studio 2026 exposes this through the Windows 11 SDK 10.0.26100 component. If the Windows SDK is missing, building `WinAutomator.Package` will report:

```text
SDK folder containing 'UAP.props' for 'UAP 10.0.26100.0' cannot be located.
```

The normal unpackaged project still builds without MSIX tooling:

```powershell
dotnet build WinAutomator\WinAutomator.csproj
```

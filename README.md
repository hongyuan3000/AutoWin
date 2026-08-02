# AutoWin and WinAutomator

WinAutomator is a Windows automation application that turns visible, editable operations into reusable skills. AutoWin is the dynamic object, invocation, and scripting framework underneath it.

The project is designed for professional workflows in which software can repeat the mechanical work, but a person must still understand the plan, inspect or edit it, and make domain-specific decisions at important boundaries.

## What makes it different

- Record mouse and keyboard activity manually or automatically, then inspect the generated ReflectionScript before publishing it as a reusable extension method.
- Ask an AI system to propose a typed operation, validate and edit the proposal, and decide explicitly whether it should be installed.
- Invoke Automators with a bare `F8` hotkey and context-compatible operations with `F9`; numeric and letter shortcuts keep common actions within two to four keystrokes.
- Carry typed results from one operation to the next so recent evidence can narrow the actions offered to the user.
- Organize data and behavior as a live `DynHost` object graph that both people and AI assistants can inspect.
- Automate native Windows applications, the clipboard, files, screenshots, OCR, and Chromium browsers while keeping the active operation visible.

## Northstar Invoice Desk demo

The included Northstar environment simulates a professional invoice-exception workflow using six independent local windows. WinAutomator searches an inbox, collects purchase-order and receiving evidence, detects a $50 discrepancy, pauses for human judgment, enters the selected resolution, and writes an audit package.

All demo names, amounts, messages, and files are synthetic. No employer systems, external accounts, or online services are used.

![Invoice Desk pauses at the human decision boundary](Docs/Images/invoice-desk-human-decision.png)

Watch the [three-minute WinAutomator demo](https://youtu.be/V0kLApxTGKQ). See the [Invoice Desk walkthrough](Docs/InvoiceDeskDemo.md) and [video runbook](Docs/BuildWeekVideo.md).

## Repository components

| Component | Purpose |
|---|---|
| `AutoWin` | Reusable WPF class library (`AutoWin.dll`): `DynHost` graph, invocation services, result history, ReflectionScript runtime/editor, and object-driven UI. |
| `AutoWin.Explorer` | Executable demonstration and inspection shell for the AutoWin library. |
| `AutoWin.WorkQueue.Sample` | Small standalone application that references only AutoWin and demonstrates typed object-driven workflow. |
| `WinAutomator` | Recording, Windows automation APIs, Automator registry, hotkeys, workflow runner, browser automation, and the Northstar demo. |
| `WinAutomator.Package` | MSIX identity/deployment wrapper for WinAutomator. It is needed when using the built-in `Windows.Media.Ocr` engine. |

`WinAutomator.Package` contains no separate application logic. Normal development uses `WinAutomator.csproj`; the package project supplies the package identity [required by Windows OCR in a desktop application](https://learn.microsoft.com/en-us/uwp/api/windows.media.ocr?view=winrt-26100).

## Requirements

- Windows 10 version 1809 (build 17763) or later
- .NET 8 SDK
- Visual Studio with the .NET desktop workload for normal WPF development
- For the MSIX/OCR build: Visual Studio MSIX Packaging Tools, UWP support, and Windows 11 SDK 10.0.26100, as listed in `.vsconfig`

This is currently a source release. A signed end-user installer has not yet been published.

## Build and run

Build the normal applications from PowerShell:

```powershell
dotnet build AutoWin\AutoWin.csproj
dotnet run --project AutoWin.Explorer\AutoWin.Explorer.csproj
dotnet run --project AutoWin.WorkQueue.Sample\AutoWin.WorkQueue.Sample.csproj
dotnet build WinAutomator\WinAutomator.csproj
dotnet run --project WinAutomator\WinAutomator.csproj
```

`AutoWin` is a library and is not launched directly. Use AutoWin Explorer to inspect the framework demonstrations or Work Queue for the smallest standalone application example.

The unpackaged executable supports the recorder, hotkeys, native window/input automation, clipboard, files, Chromium automation, and the complete Invoice Desk demo. For Windows built-in OCR, run the `WinAutomator.Package` project from Visual Studio so WinAutomator has package identity. See [MSIX and OCR](WinAutomator.Package/README.md).

## First five minutes

1. Start WinAutomator. The Automator holder appears.
2. Press `F8` at any time to show the holder in running mode.
3. Choose **Invoice Desk**, then run **Launch six demo tools**.
4. Follow the compatible operations that reappear after each typed result.
5. When the $50 difference is shown, review the evidence and choose one of the three human resolution operations.

The default global keys are `F8` for the holder and `F9` for the context-aware runner. Both can be changed in Settings.

## Documentation

- [AutoWin Manual](Docs/AutoWinManual.md)
- [AutoWin Developer Guide](Docs/AutoWinDeveloperGuide.md)
- [WinAutomator Manual](Docs/WinAutomatorManual.md)
- [Architecture](Docs/Architecture.md)
- [ReflectionScript Manual](AutoWin/ReflectionScript/ReflectionScriptManual.md)
- [Invoice Desk Demo](Docs/InvoiceDeskDemo.md)
- [Build Week Submission Draft](Docs/BuildWeekSubmission.md)
- [Public Repository Process](Docs/PublicRelease.md)

## Data and control boundaries

WinAutomator stores settings, Automators, recordings, and synthetic demo data under `%AppData%\WinAutomator`. Recorded and generated scripts remain visible and editable. AI assistance produces a proposal for review; it does not install or execute a proposal merely because it was generated. The Invoice Desk discrepancy requires an explicit human choice.

Automation can control other applications and can therefore make real changes when a user runs a script. Review scripts and selectors before using them with production data or privileged applications.

## Project status

AutoWin and WinAutomator are active, pre-1.0 projects. APIs and serialized formats may still evolve. The public release intentionally excludes unrelated experimental applications from the author's development workspace.

## License

Copyright (c) 2026 Hongyuan Li. Released under the [MIT License](LICENSE).

Project author: [Hongyuan Li (@hongyuan3000)](AUTHORS.md).

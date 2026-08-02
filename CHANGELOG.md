# Changelog

## Unreleased

### Added

- Public documentation for setup, architecture, operation, the Northstar demo, and the Build Week submission.
- A safe allowlisted export process for creating the core-only public repository.
- The independent `AutoWin.WorkQueue.Sample` application and dedicated AutoWin manuals.

### Changed

- Build AutoWin as a reusable WPF class library with no executable entry point.
- Move the framework demonstration shell to `AutoWin.Explorer`.
- Clarified that `WinAutomator.Package` is the MSIX identity/deployment wrapper required by the current Windows built-in OCR implementation.

All notable public changes will be documented here. The project is pre-1.0 and does not yet promise API or serialized-format compatibility.

## 0.1.0 - 2026-07-18

Initial Build Week release candidate:

- AutoWin dynamic object graph, object-driven WPF display, centralized invocation, result history, and ReflectionScript.
- WinAutomator manual/automatic recording, generated script validation, Automators, global hotkeys, and native/browser automation APIs.
- Typed-result workflow continuation and non-activating execution overlay.
- Synthetic Northstar Invoice Exception Desk demonstration with an explicit human decision boundary.

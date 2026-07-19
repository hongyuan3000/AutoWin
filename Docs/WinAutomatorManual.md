# WinAutomator Manual

## 1. Purpose

WinAutomator helps a person capture, understand, edit, and reuse Windows operations. Its normal unit of organization is an **Automator**: an object-backed collection of ReflectionScript extension methods for an application, workflow, or professional theme.

The intended control model is:

1. A person records an operation or asks AI to propose one.
2. WinAutomator shows the resulting script or structured proposal.
3. The person validates and edits it.
4. The person decides whether to publish it as a reusable extension method (EM).
5. Later, a hotkey and a short selection invoke the operation.

## 2. Installation and startup

### Run from source

Requirements:

- Windows 10 version 1809 or later
- .NET 8 SDK
- Visual Studio with .NET desktop development for the full WPF development experience

Build and start the normal application:

```powershell
dotnet build WinAutomator\WinAutomator.csproj
dotnet run --project WinAutomator\WinAutomator.csproj
```

Only one normal WinAutomator instance is allowed. Starting it again activates the existing holder instead of competing for the global hotkeys.

### Run with package identity for OCR

The built-in OCR implementation uses `Windows.Media.Ocr`, which requires package identity in a desktop application. Install the Visual Studio components in `.vsconfig`, set `WinAutomator.Package` as the startup project, create or select a development signing certificate, and start it from Visual Studio.

The package project is only a deployment wrapper. All application and OCR code remains in `WinAutomator`.

## 3. Main concepts

### Automator holder

The holder lists the available Automators. In running mode, choose one by clicking it or pressing its displayed shortcut. Shortcuts are assigned in this order: `1` through `9`, `0`, then `A` through `Z`.

After an Automator is selected, the holder minimizes and the compatible host-method runner remains visible.

### Automator

An Automator has a name, optional window contexts, settings, and a `DynHost`. Its runnable skills are extension methods on that host. Use one Automator per application, workflow, or coherent group of operations; an Automator does not contain child Automators.

### Extension method

An extension method is a named operation attached to a `DynHost`. A ReflectionScript EM contains visible source, parameters, return type, documentation, dependencies, and other metadata. See the [ReflectionScript Manual](../AutoWin/ReflectionScript/ReflectionScriptManual.md) for the language and authoring contract.

### Result history

Returned objects can be published to AutoWin's application-lifetime result history. The history acts as a typed in-application clipboard: a later operation may accept a recent result as its parameter.

## 4. Global hotkeys

The defaults are:

| Key | Action |
|---|---|
| `F8` | Show the Automator holder in running mode. |
| `F9` | Inspect the top or owned window under the pointer and show compatible Automators/operations. |
| `CapsLock` | Interrupt a running host script or editor test; during manual recording it participates in the capture workflow. |

`F8` and `F9` intentionally work without modifiers. They remain configurable in Settings and may also be replaced with combinations such as `Ctrl+Alt+A`.

If a bare function key does not work:

1. Check Settings to confirm the configured key.
2. Close another application that may have registered the same system-wide key.
3. Confirm that only one WinAutomator process is running.
4. Try a modified key temporarily to distinguish a registration conflict from a WinAutomator problem.
5. On some keyboards, use the hardware `Fn` mode needed to send an actual `F8` or `F9` key.

## 5. Run an Automator

1. Press `F8`.
2. Select an Automator with its displayed shortcut.
3. Select a method with the number or letter shown by the runner.
4. Supply any parameter the runner cannot bind from current or remembered values.
5. Review the visible overlay while the operation executes.

The runner may publish the returned object to result history. If **Continue With Typed Results** is enabled for the Automator, a new compatible result selects itself, restores the runner, and filters the next operations. If no operation accepts the result, the runner closes normally.

## 6. Context-aware invocation

An Automator may describe compatible windows by process name, class, exact title, partial title, prefix, or regular expression. Point at a relevant window and press `F9`. WinAutomator resolves the top or owned window and opens the compatible host set.

Context matching selects an Automator; each operation still controls its own explicit selectors and logic. Review broad partial or regular-expression matches carefully before using them in production.

## 7. Create and edit Automators

Switch the holder to edit mode to:

- add or rename an Automator;
- add, edit, or remove its window contexts;
- open its `DynHost` in the ReflectionScript editor;
- change Automator-specific options such as typed-result continuation;
- remove an Automator.

Serialized Automators are stored under `%AppData%\WinAutomator`. Use the application commands rather than editing the serialized files by hand.

## 8. Record an operation

### Manual capture

Manual capture lets the user decide exactly what becomes a step:

1. The first `CapsLock` captures the window, pointer, and screen context under the pointer.
2. A non-interactive key such as Left Shift cycles the proposed action.
3. The second `CapsLock` commits the selected action.
4. `Cancel` is one of the action choices; Escape is not used as an out-of-band cancel key.

Each committed step stores the relevant top-window and child-window context, coordinates in multiple spaces, timing, and optional image references.

### Automatic capture

Automatic mode drafts clicks, double-clicks, drags, grouped text, and SendKeys-compatible keys. Longer gaps can become explicit waits. Automatic and manual steps share the same timeline and can be inserted, appended, replaced, reordered, or edited.

### Target and selector editing

A recorded target may match process name, class name, and title/text using ignore, exact, partial, starts-with, or regular-expression rules. Coordinate modes can be changed after recording. Prefer stable process and child-control properties over variable full titles.

### Validate and publish

The Script tab generates inspectable ReflectionScript and validates identifiers, target references, images, parameters, regular expressions, and script syntax. Resolve validation issues before choosing **Add as EM**.

Publication asks before replacing an existing method and rolls the Automator host back if a multi-part publication fails. A generated runtime error includes the recording ID, step number, and action.

## 9. AI-assisted authoring

The ReflectionScript editor can build a copyable prompt from the current EM, host path, object model, dependencies, policy, and an optional excerpt from the manual. An external AI system can return a structured proposal.

The safe workflow is:

1. Generate and inspect the context prompt.
2. Ask the AI system for a proposal.
3. Paste the returned proposal into the proposal editor.
4. Preview and validate it.
5. Edit names, types, source, metadata, dependencies, and policy expectations as needed.
6. Choose **Apply** only when the proposal is acceptable.
7. Test the installed EM before using it with production data.

Generating or pasting a proposal does not execute or install it. AI remains an authoring assistant; the user owns validation and application.

## 10. Execution overlay

While a host method is executing, a separate non-activating always-on-top window shows the current EM. A script can replace its progress message:

```text
{AutoWin.AW}.ShowOverlayMessage("Searching the purchasing portal...", -1)
```

- `-1` keeps the message until another message replaces it.
- A non-negative duration hides the message after that many milliseconds.
- `AW.HideOverlayMessage()` hides it immediately.

The overlay does not take keyboard focus from the target application.

## 11. Automation surfaces

WinAutomator exposes script-friendly operations for:

- windows and selectors (`WinWindow`);
- keyboard and mouse input (`WinKeyboard`, `WinMouse`);
- clipboard transfer (`WinClipboard`);
- screenshots and image operations (`WinScreen`);
- files and directories;
- window workspace capture and restoration (`WinWorkspace`);
- OCR text reading, waits, assertions, and clicks (`WinOcr`);
- managed Chrome and Edge sessions over the Chromium DevTools Protocol (`WinChromium`).

Chromium sessions use a WinAutomator-managed profile and a local DevTools port. `ChromiumElement` re-resolves its selector for each call, while a recorded native window placeholder retains its resolved HWND after first operational use.

## 12. OCR

OCR actions can read text, assert text, wait for appearance/disappearance, click recognized text, or capture a region. They can use a live window region or stored image bytes.

The default engine is Windows built-in OCR. It requires:

- a packaged WinAutomator process;
- a supported Windows OCR language installed for the requested or user-profile language;
- an image within the Windows OCR maximum dimensions.

If the unpackaged application reports an illegal method call or missing package identity, run the MSIX wrapper. If no engine can be created, install the appropriate Windows language/OCR capability.

## 13. Data locations and recovery

WinAutomator uses `%AppData%\WinAutomator` for settings, Automators, temporary recordings, managed browser profiles, workspaces, and demo data. Important locations include:

- `Recordings\Temp` for automatically retained recording drafts;
- `Demo\NorthstarInvoiceDesk` for synthetic demo files.

Recordings support Open, Save, and Save As using versioned `.winrec.json` files. Closing a non-empty unsaved recorder creates a temporary retained recording.

Use **Reset demo data** to restore Northstar. In edit mode, **Install/Update Invoice Desk Demo** restores only the known built-in demo EM names.

## 14. Safety recommendations

- Inspect generated or AI-proposed scripts before publication.
- Test new skills against synthetic or disposable data first.
- Use narrow window and DOM selectors.
- Keep irreversible actions behind an explicit human choice.
- Do not store credentials, employer data, or private recordings in the source repository.
- Treat clipboard, file, browser, and input operations as capable of changing real systems.

## 15. Troubleshooting

### The next runner does not appear

The operation must return a value, the Automator must enable **Continue With Typed Results**, and at least one method must accept the returned type. A terminal operation with no compatible consumer closes the runner.

### Text was not entered

Confirm that the intended window was foreground, the textbox had focus, and the selector did not resolve to a stale window. Add an explicit wait when the target application updates focus asynchronously.

### OCR does not run

Run through `WinAutomator.Package`, confirm the OCR language is installed, and test with a smaller image. The unpackaged executable is not a supported host for `Windows.Media.Ocr`.

### The hotkey cannot register

Another process owns the combination. Close it or choose another key in Settings, then restart WinAutomator.

### A script will not publish

Open the validation list, double-click the first issue, and correct the referenced step, selector, image, parameter, regular expression, or script source.

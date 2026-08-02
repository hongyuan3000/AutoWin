# WinAutomator

WinAutomator is the Windows recording and office-automation application built on AutoWin. The published WinAutomator application includes AutoWin; AutoWin can still be published independently.

## Invoice Desk demonstration

WinAutomator installs an editable `Invoice Desk` Automator containing ReflectionScript extension methods for the synthetic Northstar Invoice Exception Desk. Its first method launches six cascading local tool windows: Inbox, Invoice Viewer, Purchasing Portal, Receiving Register, Approval Portal, and Case Archive. Each step foregrounds the application it is operating, performs visible search/type/click/copy actions, and uses the Windows clipboard to mimic information transfer between independent tools.

Invoice Desk enables typed-result continuation. After an EM returns, the hidden runner automatically reappears with only the EMs compatible with that result; the user does not need to invoke the global hotkey between workflow steps. Selected `InvoiceMatchResult` values present three explicit human decision branches. A separate non-activating overlay identifies the executing EM and displays script-controlled progress messages through `AW.ShowOverlayMessage(message, durationMilliseconds)`. A duration of `-1` keeps the message until it is replaced.

All names, messages, documents, and amounts are synthetic. Demo data is stored under `%AppData%\WinAutomator\Demo\NorthstarInvoiceDesk`. `Reset demo data` restores the initial invoice and removes prior synthetic output. In edit mode, **Install/Update Invoice Desk Demo** restores the built-in EMs; ordinary startup only adds missing methods and does not overwrite user edits.

See [`../Docs/InvoiceDeskDemo.md`](../Docs/InvoiceDeskDemo.md) for the walkthrough and recording/AI-authoring demonstration.

## Shared contract library

Holder edit mode includes a **Contract Library** menu. **New Contract...** opens a guided builder for three contract shapes: a source-independent data model, one-or-many regex matches, or one typed object per normalized table row. **Open Contract Workspace** creates an ordinary C# project under `%AppData%\WinAutomator\Contracts` by default, and **Build and Load Contract Library** compiles it into one `WinAutomator.UserContracts.dll` shared by all Automators. A custom workspace path can be selected through `ContractWorkspacePath` in Settings.

The table builder currently reads pasted/delimited text and native or ARIA tables from a connected Chromium tab through the DOM. It previews the normalized rows, preserves cell evidence, infers conservative basic types, and generates an `ITableExtractedRow<T>` implementation. Runtime scripts acquire an `ExtractedTable` through `WinTable` and map it with `TableContractService.TransformAll`, so a contract describes data rather than embedding a browser/tab dependency. PDF and OCR table reconstruction remain future source adapters and are disabled in the builder.

The starter project defines `PhoneNumberText` and `EmailText` implementations of `IRegexCapturedText<T>`. They demonstrate how captured text becomes a typed result that can make a compatible EM invokable. `RegexCapturedTextService.TransformAll` returns a typed list when one input contains repeated records. Users may add ordinary C# classes, fields, properties, constructors, and methods in an external IDE. Contract code is full-trust user code and runs with WinAutomator's permissions.

Successful builds are stored by content hash. WinAutomator can adopt the newest normal external-IDE build from the workspace's `bin` directory on startup or through **Load Latest Contract Build**. It loads the last successful build before the Automator registry; rebuilding an assembly that is already loaded takes effect after restart. Loaded types appear in ReflectionScript hints by unique short and fully qualified names. Contract types are globally available, while typed-result continuation remains scoped to the currently running Automator.

## Planned areas

- `Api`: public script-friendly automation classes.
- `Native`: low-level Windows API bindings.
- `Recording`: serializable recording model and capture services.
- `Scripting`: generation of script text from recorded operations.
- `UI`: WPF recorder and timeline editor.
- AutoWin `DynHost` and ReflectionScript integration for executable recorded methods.

## Naming note

`Automator` is an independent instance host for automation methods organized around an application, workflow, or theme. `AutomatorRegistry` owns the application list and supplies cross-Automator lookup; Automators do not contain child Automators. The more specific API classes (`WinWindow`, `WinMouse`, `WinKeyboard`, `WinClipboard`, and `WinScreen`) are static utility surfaces for low-level public operations.

Cross-Automator ReflectionScript calls use the attached registry:

```text
acrobat = GetAutomator("Acrobat")
return acrobat.OpenFiles(files)
```

The earlier `automators.GetHost("Acrobat")` form remains supported. WinAutomator attaches the typed `GetAutomator(name)` global function to every Automator context. Application-level one-shot orchestration can start without selecting a host by calling `WinAutomatorScriptRuntime.RunScript(script)`; it uses `AW.RunScript` internally and provides the same function. `GetAutomator` returns the selected Automator's `DynHost`, so its EMs remain normal object-model operations and use the existing access-policy and invocation-cycle guards.

The invocation guard rejects repeated host/member cycles and excessive call depth.

## Manual recording model

The first recorder mode is a deliberate manual-step workflow:

1. First CapsLock captures the window/mouse/screen context under the pointer.
2. A non-interactive key such as LeftShift cycles the step action.
3. Second CapsLock commits the selected action as a recorded step.
4. Cancellation is represented as a normal `Cancel` action in the action cycle, not as Escape.

Each step stores top-window context, child-window context, mouse coordinates in multiple spaces, and optional image asset references. Later editing can change exact window title matching to partial/regex matching, switch coordinate modes, or promote an image snapshot to a reusable extension member property.

Image assets default to extension-member-style references for clean scripts. Inline Base64 is supported for self-contained export.

The Recorder also has an automatic draft mode for mouse clicks, double-clicks, drags, grouped text, and SendKeys-compatible named or modified keys. Automatic timing gaps can become `Wait` steps. Manual and automatic capture share the same timeline and target definitions; captured steps can append, insert before or after a selection, or replace the selected range. Steps retain whether they came from manual, automatic, or generated capture.

## GUI and startup model

WinAutomator starts with the Automator holder window.

- Running mode displays Automators with shortcuts `1` through `9`, `0`, then `A` through `Z`. Clicking or pressing a shortcut opens that Automator's EM methods through `AW.RunHosts`, then minimizes the holder while leaving the host runner visible.
- Edit mode provides add, rename, context, remove, and settings commands. Clicking an Automator opens its `DynHost` in the ReflectionScript editor.
- `F8` shows the holder in running mode by default.
- `F9` matches the top/owned window under the cursor and opens all compatible Automator hosts. Both global hotkeys are configurable in settings and accept either a bare key such as `F8` or a modified key such as `Ctrl+Alt+A`.
- A normal second launch activates the existing WinAutomator holder instead of starting another instance that would compete for the same global hotkeys.
- The recorder's **Add as EM** command generates one ReflectionScript method on a selected Automator.
- CapsLock can interrupt both host-runner scripts and direct editor test runs. Starting a test run stops active recording so the recording hook cannot consume the interruption key.
- The manual recording overlay appears only while recording and should stay non-interactive so target applications keep receiving input.

Settings and serialized Automator hosts are stored in `%AppData%\WinAutomator`.

Recorder capture rules are configurable in Settings. By default, matching process names replace variable full window titles, native and Windows Forms buttons use child-window coordinates, clearly generated top-window class names are ignored, and changed titles on a reused HWND are relaxed only after they stop matching. Common-control child coordinates and nearest-corner coordinate anchors are available but disabled by default.

The Recorder supports Open, Save, and Save As using versioned `.winrec.json` files. A new recording uses its GUID as its initial name. Recordings containing steps, targets, or images are automatically saved when the Recorder closes under `%AppData%\WinAutomator\Recordings\Temp`; Save As supplies a friendly name and may also write an explicit copy elsewhere. `RecorderMaximumRecentRecordings` controls temp retention and defaults to 1000.

The Script tab validates target references, identifiers, images, action parameters, regular expressions, and generated ReflectionScript before **Add as EM** can publish a recording. Double-clicking a step validation issue returns to that step. Export updates existing captured-image properties, prompts before replacing a method, and rolls back the Automator host if publication fails partway through. Generated steps add recording ID, step number, and action information to runtime failures.

Generated scripts declare selector-backed window placeholders with `WinWindow.DefineWindow`. A placeholder resolves its HWND on first operational use and then retains that HWND; it does not silently switch to another matching window. `Exists` provides an immediate check, `WaitForAppear` returns a `WindowWaitResult`, and `WaitForDisappear` returns `true` or `false`. Recorded wait timeouts stop that recorded sequence with a clear message rather than failing during target declaration.

Window selector editing supports `Ignore`, exact, partial, starts-with, and regex matching for process name, class name, and title/text fields. Class matching can be ignored for WPF and other applications with unstable class names.

OCR is a first-class targeting concept. It defaults to a Windows built-in OCR engine abstraction, with actions for waiting on OCR text, clicking OCR text, reading text, asserting text, and capturing OCR regions.

## Chromium automation

`WinBrowser.OpenUrl` asks Windows to open an address in the default browser. `WinChromium.StartEdge` and `StartChrome` start or reuse a CDP-enabled browser with a WinAutomator-managed profile; `Connect` attaches to an already-enabled DevTools endpoint. Managed profiles and random local ports avoid exposing the user's normal browser profile.

`ChromiumBrowser` lists, finds, creates, activates, and closes tabs. `Disconnect` leaves an attached browser running, while `Close` shuts down only a browser started by WinAutomator. It also configures a download directory and waits for completed files.

`ChromiumTab` navigates, reloads, moves through history, waits for page state, evaluates JavaScript, captures screenshots/PDFs, uploads files without a native file dialog, and creates CSS, XPath, or visible-text element targets. `ActivateAndGetWinTarget` maps the tab's browser window to an HWND-backed `WinTarget` for recorded mouse, keyboard, OCR, and image steps.

`ChromiumElement` re-resolves its selector on every call. `SetValue` replaces a form value and dispatches input/change events; `TypeText` appends text through the same DOM event path. `EvaluateJson` preserves JavaScript arrays and objects as JSON text. Wait functions return `ChromiumWaitResult` rather than throwing on an ordinary timeout.

`WinTarget.BindTo` preserves a recorded target's name and selector while borrowing another target's resolved HWND and activation window. It supports replacing a generated recording target with a browser-tab window without exposing a writable HWND.

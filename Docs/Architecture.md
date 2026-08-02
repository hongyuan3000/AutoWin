# AutoWin and WinAutomator Architecture

## Architectural intent

AutoWin is an object-driven WPF runtime for inspecting data and invoking behavior dynamically. WinAutomator builds a Windows automation product on that runtime. The architecture deliberately keeps operations visible as object members and scripts instead of hiding a workflow inside a fixed application-specific state machine.

This supports three goals:

- people can understand, edit, and approve reusable operations;
- AI assistants can reason about the same typed object and member model;
- a workflow can evolve by adding or revising extension members without rebuilding every participating application.

## System map

```mermaid
flowchart TB
    User["User: hotkeys, selection, review, judgment"]
    Holder["WinAutomator holder and context matcher"]
    Runner["AutoWin host-method runner"]
    Registry["AutomatorRegistry"]
    Host["DynHost object graph"]
    Script["ReflectionScript extension members"]
    Invoke["InvocationService"]
    Results["ResultHistoryService"]
    Overlay["Non-activating execution overlay"]
    APIs["WinWindow / input / clipboard / files / OCR / Chromium"]
    Apps["Independent target applications"]

    User --> Holder
    Holder --> Registry
    Registry --> Host
    Host --> Runner
    Runner --> Invoke
    Invoke --> Script
    Script --> APIs
    APIs --> Apps
    Invoke --> Results
    Results --> Runner
    Invoke --> Overlay
    Runner --> User
```

## Component responsibilities

### AutoWin

AutoWin owns the dynamic application model:

- `DynHost` wraps data and participates in a parent/child/root graph.
- `DynClass`, `DynProperty`, and `DynMethod` describe discoverable behavior.
- dynamic attributes control display, invocation, parameter sources, access, dependencies, and result handling.
- `InvocationService` centralizes pre-handlers, invocation, post-handlers, and result publication.
- `ResultHistoryService` retains typed application-lifetime results.
- object-driven WPF displayers render trees, lists, dictionaries, inputs, and method runners.
- ReflectionScript provides inspectable script-backed extension members attached to a host.

AutoWin does not know how to click a Windows control or talk to Chromium. It provides the object, scripting, display, and invocation environment in which those capabilities become composable operations.

`AutoWin.csproj` builds `AutoWin.dll` and has no application entry point. `AutoWin.Explorer` owns the former framework demonstration shell, while `AutoWin.WorkQueue.Sample` is the smallest application that consumes the library without WinAutomator.

### AutoWin Explorer and Work Queue sample

AutoWin Explorer is a developer-facing executable for the built-in tree, list, dictionary, ReflectionScript, extension-member, and runtime-tool demonstrations. It contains no core framework implementation.

Work Queue is a compact standalone application with typed domain objects, an AutoWin root host, object-driven display metadata, typed result flow, a human decision, and one ReflectionScript extension method. Its only project dependency is AutoWin.

### WinAutomator

WinAutomator owns automation-specific behavior:

- the `AutomatorRegistry` and serialized Automators;
- global F8/F9 invocation and window-context matching;
- manual and automatic recording;
- target definitions, coordinate systems, images, and validation;
- conversion of recorded steps to ReflectionScript;
- native window, keyboard, mouse, screen, clipboard, file, workspace, OCR, and Chromium APIs;
- the Northstar Invoice Desk demonstration.

Each `Automator` exposes a `DynHost`. Its EMs therefore use the same display, invocation, parameter, result, and scripting infrastructure as other AutoWin objects.

### WinAutomator.Package

`WinAutomator.Package` is an MSIX packaging project that references `WinAutomator`. It contains manifest identity and package assets but no second copy of the application logic.

The identity is required by the current `Windows.Media.Ocr` implementation. The normal unpackaged project remains useful for the faster development loop and for every automation surface that does not require package identity.

## Object and behavior model

```mermaid
classDiagram
    class AutomatorRegistry {
        +Automators
        +GetHost(name)
    }
    class Automator {
        +Name
        +Contexts
        +ContinueWithTypedResults
        +Host
    }
    class DynHost {
        +Data
        +ParentHost
        +RootHost
        +ExtensionMembers
    }
    class DynMethod {
        +Name
        +Parameters
        +ReturnType
        +Invoke()
    }
    class ReflectionScriptDynMethod {
        +Source
        +Metadata
        +Dependencies
    }
    class RunResult {
        +ResultId
        +Name
        +Value
    }

    AutomatorRegistry "1" o-- "many" Automator
    Automator "1" o-- "1" DynHost
    DynHost "1" o-- "many" DynHost : object graph
    DynHost "1" o-- "many" DynMethod
    DynMethod <|-- ReflectionScriptDynMethod
    DynMethod ..> RunResult : publishes
```

Extension members are durable behavior attached to a host. Their source and metadata can be displayed, serialized, exchanged subject to policy, and—within the supported subset—compiled into prototype classes. A stable name identifies the main human/script surface; optional forks support intentional alternatives.

## Recording-to-skill pipeline

```mermaid
flowchart LR
    Observe["Manual or automatic capture"] --> Timeline["RecordedAutomation timeline"]
    Timeline --> Edit["Edit steps, waits, targets, selectors, images"]
    Edit --> Generate["Generate ReflectionScript preview"]
    Generate --> Validate["Validate recording and script"]
    Validate --> Review["Human review/edit"]
    Review --> Publish["Add as EM on selected Automator"]
    Publish --> Execute["Invoke through normal runner"]
```

Captured data remains separate from publication. `RecordedAutomationValidator` checks the structural model, while the generated script is parsed and validated before the user can publish it. Publication prompts before replacement and restores the previous host state if it fails partway through.

## Invocation and typed continuation

The shared contract layer keeps acquisition separate from meaning. Source adapters normalize browser DOM tables or delimited text into `ExtractedTable`; a user-owned `ITableExtractedRow<T>` maps each normalized row to a durable workflow object. Regex contracts use the parallel `IRegexCapturedText<T>` path and can map either the first match or all matches.

```mermaid
flowchart LR
    Browser["Chromium DOM table"] --> Normalize["ExtractedTable + cell evidence"]
    Text["Clipboard / CSV / TSV"] --> Normalize
    Future["Future PDF / OCR adapters"] -.-> Normalize
    Normalize --> Mapping["User ITableExtractedRow&lt;T&gt; contract"]
    Mapping --> Results["List&lt;T&gt; workflow results"]
    Regex["Text + named regex groups"] --> RegexContract["User IRegexCapturedText&lt;T&gt; contract"]
    RegexContract --> Results
```

Generated contracts are ordinary editable C# in a global user workspace. They never retain a browser tab, CSS selector, file, or clipboard dependency. ReflectionScript or an EM performs source acquisition explicitly, which permits one contract to be reused across sources and keeps automation decisions visible.

The normal method path is:

1. Resolve the selected host and method.
2. Resolve parameters from explicit input, selected/recent typed results, configured sources, or prompts.
3. Run invocation pre-handlers.
4. Execute the CLR or ReflectionScript method.
5. Run post-handlers.
6. Publish the returned object when appropriate.
7. If typed continuation is enabled, select the result and redisplay only methods whose parameter contracts are compatible.

```mermaid
sequenceDiagram
    participant U as User
    participant R as Method runner
    participant I as InvocationService
    participant E as Extension method
    participant H as Result history

    U->>R: choose operation
    R->>I: invoke(host, method, arguments)
    I->>E: execute
    E-->>I: typed result
    I->>H: publish result
    I-->>R: return result
    R->>R: filter compatible consumers
    R-->>U: show next choices
```

This mechanism is not a hard-coded Invoice Desk state machine. The returned CLR type and method parameter contracts create the continuity. A person can still choose among multiple compatible branches.

## Context-aware invocation

F8 shows the Automator holder. F9 identifies the top or owned native window under the pointer and compares it with each Automator's process/class/title contexts. A match selects the relevant host; the selected method then uses its own selectors and automation logic.

The global hotkey service is process-wide. A single-instance guard prevents two WinAutomator processes from registering or responding to the same keys.

## Execution visibility and interruption

The host runner can hide or minimize while an operation is active. `AutomationOverlayService` maintains a separate non-activating window that shows the current EM and script-controlled messages without stealing focus from the target application.

CapsLock signals `ActionInterruptionService`. Invocation paths translate that signal into an interruption/termination result rather than leaving a long-running script without a user escape path.

## Automation adapters

Native and external automation is behind script-friendly static or object APIs:

| Area | Primary surface | Model |
|---|---|---|
| Native windows | `WinWindow`, `WinTarget` | Window selectors resolve HWNDs; placeholders retain a resolved window for an operation. |
| Input | `WinKeyboard`, `WinMouse` | Visible foreground keyboard and pointer operations. |
| Clipboard | `WinClipboard` | Cross-application text/data transfer. |
| Screen/images | `WinScreen` | Capture and image-backed targeting. |
| Files | file automation APIs | File and directory operations with explicit paths. |
| OCR | `WinOcr` | Text recognition over captured or stored images; default engine is Windows built-in OCR. |
| Browser | `WinChromium` and CDP objects | Managed Chrome/Edge profile, tabs, frames, DOM elements, events, downloads, screenshots, and PDFs. |
| Workspaces | `WinWorkspace` | Capture and restore window arrangements. |

The Northstar demo deliberately foregrounds separate windows and uses visible typing, clicking, and clipboard transfer so the viewer can see the same boundaries that exist in real multi-tool office work.

## AI authoring boundary

AI assistance is an authoring path, not an autonomous execution path:

```mermaid
flowchart LR
    Context["Host path, types, current EM, dependencies, policy"] --> Prompt["Copyable AI prompt"]
    Prompt --> Proposal["Structured proposal returned by AI"]
    Proposal --> Preview["Preview and validation"]
    Preview --> Decision{"User applies?"}
    Decision -->|No| Discard["Discard or edit"]
    Decision -->|Yes| Install["Install EM"]
    Install --> Test["Explicit test/run"]
```

The generated proposal does not execute simply because it was pasted. This makes the user's object model, script source, and approval decision the durable control boundary.

## Persistence

Application data is stored under `%AppData%\WinAutomator`:

- application settings and configured hotkeys;
- serialized Automator hosts and EMs;
- temporary and explicitly saved recordings;
- managed browser profiles and window workspaces;
- synthetic Northstar demo inputs and archive output.

Source-controlled demo definitions are installed into the user's registry without silently overwriting ordinary user changes. The explicit update command restores only known demo members.

## Security and trust model

WinAutomator is a user-directed desktop automation tool, not a sandbox for untrusted scripts. A script can type into applications, use the clipboard, operate browsers, and modify files with the user's permissions.

ReflectionScript provides access-policy and execution-budget mechanisms for foreign/shared members, but locally authored Automators are intentionally capable. Safe deployment therefore combines:

- visible source and metadata;
- validation before publication;
- explicit application of AI proposals;
- narrow selectors and parameter types;
- interrupt support and execution visibility;
- human decisions before irreversible or domain-sensitive actions.

## Extensibility direction

The durable abstraction is the typed `DynHost` graph plus extension members. New adapters can expose another application or data source without replacing the recorder, runner, result history, editor, or AI contract. New skills can begin as interpreted ReflectionScript and later evolve toward compiled prototypes while retaining source and dependency metadata.

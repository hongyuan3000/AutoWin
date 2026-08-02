# AutoWin Manual

## 1. Purpose

AutoWin is a Windows desktop framework for turning ordinary CLR objects into inspectable, editable, and invokable applications. It supplies the dynamic host graph, object-driven WPF displays, method invocation, typed result history, and ReflectionScript runtime underneath WinAutomator.

AutoWin can also be used without WinAutomator. A standalone AutoWin application can:

- display an object graph without hand-writing a view for every type;
- expose selected properties and methods as user actions;
- describe parameter sources and invocation behavior with attributes;
- attach durable ReflectionScript properties and methods to an object at runtime;
- publish typed results that later operations can consume;
- save and reload serializable root hosts and their extension members.

AutoWin is currently pre-1.0. Its public surface and serialized formats may evolve.

## 2. Relationship to WinAutomator

AutoWin owns the application model and execution environment. WinAutomator adds Windows-specific recording, hotkeys, window/input automation, browser automation, OCR, and Automator management.

```mermaid
flowchart LR
    Domain["Your CLR domain objects"] --> Host["AutoWin DynHost graph"]
    Host --> Display["Tree/list/dictionary displays"]
    Host --> Methods["Reflected and extension methods"]
    Methods --> Invoke["InvocationService"]
    Invoke --> Results["Typed result history"]
    Script["ReflectionScript extension members"] --> Methods
    WinAutomator["Optional WinAutomator adapters"] --> Host
```

A project that only needs the object model, display system, method runner, or ReflectionScript can reference `AutoWin` directly. It does not need a reference to `WinAutomator`.

## 3. Requirements and startup

AutoWin currently targets Windows 10 version 1809 or later and .NET 8 WPF.

Build the library and run its Explorer demonstration:

```powershell
dotnet build AutoWin\AutoWin.csproj
dotnet run --project AutoWin.Explorer\AutoWin.Explorer.csproj
```

AutoWin Explorer provides demonstrations for:

- tree, list, and dictionary displayers;
- dynamic display and action attributes;
- ReflectionScript editing;
- host method shortcuts;
- extension members and root serialization.

For the best first tour, open **Tree Displayer**, expand **DynAttribute Demo**, and follow its **Try This First** text.

## 4. Core concepts

### Domain object

A domain object is a normal .NET object. AutoWin does not require it to inherit from a framework base class. Public fields, properties, methods, and their CLR types form the initial object model.

Attributes can refine presentation and invocation, but the underlying class remains usable without AutoWin.

### DynClass and dynamic members

`DynClass` describes the discoverable surface of a CLR type. Its reflected fields and properties become `DynProperty` instances; its methods become `DynMethod` instances.

Dynamic members provide a common representation for reflected CLR members, attached runtime members, durable extension members, and ReflectionScript-backed properties and methods.

### DynHost

`DynHost` binds data to its dynamic type information and its location in an object graph.

Important concepts include:

- `Data`: the hosted CLR value;
- `DataType`: the runtime type of `Data`, or the declared type for an empty host;
- `ParentHost` and `RootHost`: graph relationships;
- `DefDp`: the member through which a child is reached;
- `ExtensionMembers`: durable user-authored behavior;
- `AttachedProperties` and `AttachedMethods`: transient runtime projections.

A host is not a second copy of the domain object. It is the runtime context through which AutoWin displays, invokes, extends, and persists that object.

### Root

A root is the entry point shown in an AutoWin tree. `ObjectRootSpec` supports three root kinds:

- **Object**: an existing object instance;
- **StaticType**: static properties and methods of a type;
- **EmptyObject**: a declared type with no current instance.

Use `ObjectRootHostFactory.Create` rather than constructing roots manually when you want root naming and local display settings to be configured consistently.

## 5. Object-driven displays

### Tree display

`WinTreeDisplayer` presents one or more root hosts as expandable object graphs. Child hosts are derived from fields, properties, indexed values, list items, and dictionary items.

`TreeWindowFactory.CreateForHost` creates a window for an existing root host:

```csharp
using AutoWin.Display;
using AutoWin.DynType;

var workspace = new MyWorkspace();
DynHost host = ObjectRootHostFactory.Create(
    new ObjectRootSpec(workspace, "My Workspace"));

WinTreeDisplayer window = TreeWindowFactory.CreateForHost(
    host,
    new DisplaySettings { AutoExpandLevel = 2 });
window.Title = "My AutoWin Application";
window.Show();
```

### List and dictionary displays

`WinListDisplayer` and `WinDictDisplayer` provide inspectable views over `IList` and `IDictionary` values. They reuse the same dynamic member model for item details and actions.

Convenience methods such as `AW.ShowList` are useful for auxiliary windows. For an application root, prefer an explicit root host and tree window so host identity and extension members remain stable.

### Method runner

AutoWin creates method runners from a host's `DynMethod` objects. A runner lets the user inspect a method, supply arguments, select compatible values, and invoke it.

`AW.ShowMethodRunner(object)` and `AW.ShowMethodRunner(DynHost)` expose an object's methods directly. Embedded tree/list actions use the same invocation concepts.

## 6. Display and action attributes

AutoWin attributes add presentation and interaction metadata without replacing the CLR type system.

### DisplayMemberDyn

Use `DisplayMemberDynAttribute` to set a display name, order, tooltip, or hide a member:

```csharp
[DisplayMemberDyn(DisplayName = "Case Id", DisplayOrder = 0,
    Tooltip = "Stable identifier assigned by the source system.")]
public string CaseId { get; set; } = "CASE-1001";

[DisplayMemberDyn(NotDisplayed = true)]
public string InternalNote { get; set; } = "";
```

### DisplayTypeDyn

`DisplayTypeDynAttribute` controls type-level member filtering and ordering. `OriginalOrder = true` is useful for a deliberately arranged demonstration or compact application model.

A type can also provide `Display_FilterMembers(List<string>)` or `Display_SortMembers(List<string>)` methods to adjust members for a specific instance.

### InlineActionDyn

`InlineActionDynAttribute` presents a method as a direct action:

```csharp
[InlineActionDyn(DisplayName = "Approve", ToolTip = "Mark this item approved.")]
public string Approve()
{
    Status = "Approved";
    return Status;
}
```

Returned values can be published to result history by the normal invocation path.

### Member actions

Member-action attributes place an operation next to a field or property:

- `SelectMemberActionDyn`: select from constant or member-provided choices;
- `RunMemberActionDyn`: run a method and refresh the affected host;
- `AutoSetMemberActionDyn`: assign a value obtained from another member.

These are appropriate when an action has a clear relationship to one displayed value.

### ParamSourceDyn

`ParamSourceDynAttribute` describes a source or choice for a method argument:

```csharp
public string Review(
    [ParamSourceDyn(SourcePath = nameof(CurrentItem),
        ActionName = "Use Current Item")]
    WorkItem item,
    [ParamSourceDyn(Constant = "Approved", ActionName = "Approve")]
    [ParamSourceDyn(Constant = "Needs work", ActionName = "Return")]
    string decision = "Approved")
{
    return $"{item.Id}: {decision}";
}
```

Compatible values from result history may also be offered by the method runner.

### InvocationHandlerDyn

`InvocationHandlerDynAttribute` connects pre- and post-run handlers to a reflected method. By convention the methods are:

```text
PreRunHandler_MethodName(string methodName, object[] args)
PostRunHandler_MethodName(string methodName, object returnValue, object[] args)
```

Use handlers for visible audit state, validation, timing, or application-specific setup and cleanup. They should not conceal the main operation from the user.

## 7. Invocation and typed results

`InvocationService` is the central invocation boundary:

1. run the configured pre-handler;
2. invoke the `DynMethod`;
3. publish a `RunResult` when requested;
4. run the configured post-handler;
5. return the method result.

`ResultHistoryService.Current` retains application-lifetime results. Each `RunResult` contains a stable result ID, creation time, producing member, value, name, and note.

The actual CLR type of a result matters. If one method returns `WorkItem` and another accepts `WorkItem`, the method runner can offer that result as a compatible argument. This typed compatibility is the basis of continuation; it is not a hard-coded workflow transition.

Result history is in-memory runtime state. Persist important business data in the domain model or an explicit application store.

## 8. ReflectionScript extension members

ReflectionScript is AutoWin's inspectable scripting language for adding behavior to a host. An extension member has source, parameter and return types, metadata, dependencies, and policy information.

Extension members are stored in `DynHost.ExtensionMembers`. Current-host members are projected into the runtime attached-member lists. Descendant paths allow a root to retain behavior associated with child hosts.

Use the dedicated [ReflectionScript Manual](../AutoWin/ReflectionScript/ReflectionScriptManual.md) for language syntax, editor behavior, execution budgets, policies, prototype export, sharing, and limitations.

Locally authored scripts execute with the desktop application's permissions. Review scripts before running them against valuable data or external systems.

## 9. Persistence

The root serialization workflow saves a `DynHost`, including serializable data and durable extension members. Runtime reflection wrappers, display nodes, events, and attached-member projections are rebuilt after loading.

Important constraints:

- hosted data and durable extension members must be serializable;
- delegate-backed members are runtime-only and are not durable extension members;
- list descendant paths are index-based;
- dictionary descendant paths depend on formatted key text;
- result history is not part of root serialization.

See [Root Serialization Workflow](RootSerializationWorkflow.md) for the UI behavior and [DynHost Serialization Plan](DynHostSerializationPlan.md) for the current storage boundary.

## 10. Threading and application lifetime

AutoWin display windows are WPF windows and belong to the application's UI dispatcher. Convenience display methods marshal to `Application.Current.Dispatcher` when needed.

Domain operations that take significant time should keep UI-affine work on the dispatcher and move only safe computation or I/O to background tasks. Do not mutate WPF-bound collections concurrently.

`DynClass` type metadata is cached for the process. Result history and runtime assembly discovery are also application-lifetime services unless explicitly reset by a test or host application.

## 11. Security and trust

AutoWin is an application framework, not a security sandbox. Reflected methods and locally authored scripts can perform any action permitted to the process.

Use these controls together:

- expose a narrow domain model;
- hide or filter internal members;
- use explicit parameter types and sources;
- review extension-member source;
- apply access policies to foreign/shared scripts;
- keep irreversible decisions visible;
- persist an audit record in the domain application when required.

## 12. Current limitations

- AutoWin is source-distributed and has no stable NuGet package yet.
- The public API does not yet have complete generated reference documentation.
- Binary host serialization is intended for trusted application data and remains pre-1.0.
- Object-driven displays reduce view code but do not replace specialized WPF views when exact layout or high-volume virtualization is required.
- ReflectionScript deliberately supports a controlled language surface rather than all C# syntax.

For application construction patterns, continue with the [AutoWin Developer Guide](AutoWinDeveloperGuide.md).

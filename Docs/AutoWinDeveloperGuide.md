# AutoWin Developer Guide

## 1. Audience and scope

This guide is for developers building a Windows desktop application on AutoWin. It focuses on composing domain objects, `DynHost`, object-driven displays, invocation, result history, extension members, and persistence.

It does not cover WinAutomator's Windows-control, browser, OCR, recorder, or global-hotkey APIs. Those belong to WinAutomator.

## 2. Recommended application shape

Keep four concerns separate:

```mermaid
flowchart LR
    Model["Serializable domain model"] --> Composition["Root composition"]
    Metadata["Dyn attributes"] --> Model
    Composition --> Host["DynHost root"]
    Host --> UI["AutoWin display windows"]
    Host --> Extensions["ReflectionScript extension members"]
    UI --> Invocation["InvocationService"]
    Invocation --> Results["Result history"]
    Store["Application persistence"] <--> Model
```

- **Domain model** owns business state and typed operations.
- **AutoWin metadata** controls how that model is displayed and invoked.
- **Composition root** creates stable root hosts and windows.
- **Application services** own durable storage, external I/O, and business integrations.

Do not put external-system access into `DynHost`. A host is context around the model, not the model's database or service locator.

## 3. Create a standalone project

The repository already includes `AutoWin.WorkQueue.Sample`. To create another .NET 8 WPF application, reference AutoWin the same way:

```powershell
dotnet new wpf -n MyAutoWinApp -f net8.0
dotnet add MyAutoWinApp reference AutoWin\AutoWin.csproj
```

Match AutoWin's Windows target framework in the sample project:

```xml
<PropertyGroup>
  <OutputType>WinExe</OutputType>
  <TargetFramework>net8.0-windows10.0.17763.0</TargetFramework>
  <UseWPF>true</UseWPF>
</PropertyGroup>
```

During development, a project reference is preferable to copying `AutoWin.dll`. The framework is pre-1.0 and its public surface is still evolving.

## 4. Define the domain model

Start with ordinary typed classes. The included Work Queue sample uses a small professional-review domain without performing Windows automation.

```csharp
using AutoWin.DynType;

namespace AutoWin.WorkQueue.Sample;

[Serializable]
[DisplayTypeDyn(OriginalOrder = true)]
public sealed class WorkItem
{
    [DisplayMemberDyn(DisplayName = "Work Id", DisplayOrder = 0)]
    public string Id { get; set; } = "WK-1001";

    [DisplayMemberDyn(DisplayOrder = 1)]
    public string Subject { get; set; } = "Review customer request";

    [DisplayMemberDyn(DisplayOrder = 2)]
    public string Owner { get; set; } = "Unassigned";

    [DisplayMemberDyn(DisplayOrder = 3)]
    public string Status { get; set; } = "New";

    [DisplayMemberDyn(DisplayOrder = 4)]
    public int Priority { get; set; } = 2;

    [InlineActionDyn(DisplayName = "Advance", ToolTip = "Move to the next review state.")]
    public WorkItem Advance()
    {
        Status = Status switch
        {
            "New" => "In review",
            "In review" => "Ready for decision",
            _ => Status
        };
        return this;
    }
}
```

The class has no AutoWin base class. Attributes express presentation, while its methods and properties remain normal C#.

## 5. Define the workspace root

A workspace object gives the application a coherent root and provides cross-item operations.

```csharp
using AutoWin.DynType;

namespace AutoWin.WorkQueue.Sample;

[Serializable]
[DisplayTypeDyn(OriginalOrder = true)]
public sealed class WorkQueue
{
    [DisplayMemberDyn(DisplayName = "Current Item", DisplayOrder = 0)]
    [SelectMemberActionDyn(nameof(Items))]
    public WorkItem CurrentItem { get; set; }

    [DisplayMemberDyn(DisplayOrder = 1)]
    public List<WorkItem> Items { get; } =
    [
        new() { Id = "WK-1001", Subject = "Review customer request" },
        new() { Id = "WK-1002", Subject = "Check account discrepancy", Priority = 1 }
    ];

    [DisplayMemberDyn(DisplayName = "Last Decision", DisplayOrder = 2)]
    public string LastDecision { get; set; } = "None";

    public WorkQueue()
    {
        CurrentItem = Items[0];
    }

    [InlineActionDyn(DisplayName = "Publish Current Item",
        ToolTip = "Return the typed item so another operation can consume it.")]
    public WorkItem PublishCurrentItem() => CurrentItem;

    [InlineActionDyn(DisplayName = "Decide")]
    public string Decide(
        [ParamSourceDyn(SourcePath = nameof(CurrentItem), ActionName = "Use Current Item")]
        WorkItem item,
        [ParamSourceDyn(Constant = "Approved", ActionName = "Approve")]
        [ParamSourceDyn(Constant = "Needs work", ActionName = "Return")]
        string decision = "Approved")
    {
        item.Status = decision;
        LastDecision = $"{item.Id}: {decision}";
        return LastDecision;
    }
}
```

This model demonstrates selection, typed production and consumption, parameter sources, visible state change, and a human decision.

## 6. Create and display the root host

For a small application, create the AutoWin root from `App.OnStartup`:

```csharp
using System.Windows;
using AutoWin.Display;
using AutoWin.DynType;

namespace AutoWin.WorkQueue.Sample;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        WorkQueue queue = new();
        DynHost host = ObjectRootHostFactory.Create(
            new ObjectRootSpec(queue, "Work Queue")
            {
                DisplaySettings = new DisplaySettings
                {
                    AutoExpandLevel = 2,
                    List_ShowItemDetails = true
                }
            });

        WinTreeDisplayer window = TreeWindowFactory.CreateForHost(host, null);
        window.Title = "AutoWin Work Queue";
        MainWindow = window;
        window.Show();
    }
}
```

Remove `StartupUri` from `App.xaml` when startup is controlled by `OnStartup`.

The resulting application uses AutoWin's tree and member runners directly. A specialized application can embed the same display controls in its own shell later.

## 7. Root variants

### Existing object root

```csharp
new ObjectRootSpec(queue, "Work Queue")
```

Use this for normal application state.

### Static type root

```csharp
ObjectRootSpec.ForStatic(typeof(QueueTools), "Queue Tools")
```

Use this for deliberate static factories or utilities. Avoid using a static root as a global service locator.

### Empty typed root

```csharp
ObjectRootSpec.ForEmpty(typeof(WorkItem), "Empty Work Item")
```

Use this when the declared type is useful before an instance exists, for example constructor or type-oriented exploration.

## 8. Host graph behavior

AutoWin derives child hosts as the user navigates members and collection items. A child host retains:

- the parent host;
- the defining dynamic property;
- any index/key arguments;
- the current member value;
- inherited descendant extension members that apply to its path.

When an editable child value changes, AutoWin writes through its defining property and cascades update notifications toward the root. Reference-type object changes may require an explicit refresh when a method mutates nested state without replacing the property value. `RunMemberActionDyn(UpdateParentHost = true)` is useful for member-local operations that must refresh the parent view.

Use stable business objects for important nodes. Index-based list paths mean that extension members attached to `Items[1]` may refer to a different item after reordering.

## 9. Dynamic attributes in application design

Use attributes sparingly and intentionally:

| Attribute | Best use |
|---|---|
| `DisplayMemberDyn` | Naming, order, tooltip, or hiding implementation details |
| `DisplayTypeDyn` | Instance/type-wide filtering and ordering |
| `InlineActionDyn` | A primary operation users should see directly |
| `SelectMemberActionDyn` | Choosing an allowed value for one property |
| `RunMemberActionDyn` | A property-adjacent command and refresh |
| `AutoSetMemberActionDyn` | Assigning a computed/suggested value |
| `ParamSourceDyn` | Explicit argument sources and decision choices |
| `InvocationHandlerDyn` | Visible setup, validation, audit, or cleanup |

Prefer a typed domain method over an attribute callback when the behavior is meaningful outside the UI.

## 10. Invocation pipeline

The central API is:

```csharp
object result = InvocationService.Invoke(
    host,
    method,
    args,
    options,
    publishResult: true,
    resultName: "Reviewed item",
    resultNote: "Created by the Work Queue sample");
```

In ordinary UI use, AutoWin's method runners call this path for you. Call it directly when integrating a custom command surface while preserving handlers and result publication.

Do not invoke `MethodInfo` directly if you expect AutoWin pre/post behavior or result history.

`InvocationService.InvokeBatch` supports applying one dynamic method to multiple hosts. Decide carefully whether the operation is safe to parallelize through its `MethodRunnerOptions`.

## 11. Typed result flow

A method's returned object is wrapped in `RunResult` and added to `ResultHistoryService.Current` when publication is enabled.

The Work Queue flow is:

```mermaid
sequenceDiagram
    participant U as User
    participant P as Publish Current Item
    participant H as Result history
    participant D as Decide
    U->>P: invoke
    P-->>H: WorkItem
    U->>D: choose Use Result
    H-->>D: compatible WorkItem
    D-->>U: decision summary
```

Keep method signatures specific. Returning `object` or accepting `object` weakens compatible-result filtering and makes the operation harder for both users and AI assistants to understand.

## 12. Add a ReflectionScript extension method

Compiled C# should own stable domain behavior. ReflectionScript is appropriate for user-authored or evolving operations.

```csharp
using AutoWin.ReflectionScript;

host.AddExtensionMember(
    DynHost.CurrentHostExtensionPath,
    new ReflectionScriptDynMethod(
        "DescribeQueue",
        typeof(WorkQueue),
        typeof(string),
        [],
        "return \"Items: \" + this.Items.Count + \"; last: \" + this.LastDecision"));
```

The member is stored in `host.ExtensionMembers` and projected into the host's attached methods. Use a non-empty extension path to associate a member with a descendant host.

The ReflectionScript editor provides a safer authoring flow than constructing complex members in code: metadata editing, diagnostics, test execution, access policy, dependency inspection, and explicit save/apply behavior.

## 13. Persistence strategy

Choose one of two patterns.

### Application-owned persistence

Store domain data with JSON, a database, or another application format. Recreate the root host at startup. Store user extension members separately if they must survive.

This is the recommended production pattern when data compatibility and migrations matter.

### DynHost serialization

Use AutoWin's root save/load workflow when the hosted data is serializable and retaining host extension members is valuable. Treat the current binary format as trusted, pre-1.0 application storage.

Never deserialize untrusted binary host files.

## 14. Threading

Create and interact with WPF display objects on `Application.Current.Dispatcher`. AutoWin convenience display methods marshal window creation to that dispatcher, but your domain collections still follow normal WPF threading rules.

For a long-running domain operation:

1. capture immutable inputs on the UI thread;
2. perform safe computation or I/O asynchronously;
3. return to the dispatcher to update bound/domain collections;
4. publish the final typed result through the normal invocation boundary.

Avoid blocking `.Wait()` or `.Result` calls on the UI thread.

## 15. Testing strategy

Keep most tests independent of WPF:

- test domain methods as normal C# classes;
- test attribute metadata through reflection;
- test `DynClass` member discovery and `DynHost` extension propagation;
- test ReflectionScript through its execution services;
- reset global result/type services between tests when isolation requires it.

Add a small number of STA/WPF integration tests for root construction and display behavior. Do not rely on manual UI inspection as the only verification of domain rules.

## 16. Included standalone sample

The repository includes `AutoWin.WorkQueue.Sample`.

It should remain intentionally small:

- one WPF application project;
- no WinAutomator reference;
- `WorkQueue` and `WorkItem` domain classes;
- one `DynHost` root displayed by `WinTreeDisplayer`;
- display, inline-action, member-action, and parameter-source examples;
- a producer returning `WorkItem` and a consumer accepting `WorkItem`;
- one editable ReflectionScript extension method;
- optional save/load of the root host;
- a README walkthrough that takes less than five minutes.

This sample is deliberately different from an automation demo: it proves AutoWin is independently useful and gives new developers a compact application template.

## 17. Design checklist

Before adding a feature to an AutoWin-based application, ask:

- Is this domain state or only display state?
- Does the operation have a specific parameter and return type?
- Should the operation be compiled C#, user-editable ReflectionScript, or an external service?
- Does a result need durable application storage, or only runtime result history?
- Is the member safe and useful to expose in an object-driven UI?
- Will list reordering or dictionary-key formatting affect descendant extension paths?
- Does the operation require the WPF dispatcher?
- Is a specialized view clearer than a generic object display for this case?

For user-facing concepts and limitations, see the [AutoWin Manual](AutoWinManual.md). For the scripting language, see the [ReflectionScript Manual](../AutoWin/ReflectionScript/ReflectionScriptManual.md).

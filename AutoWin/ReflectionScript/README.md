# ReflectionScript

ReflectionScript is the scripting language for AutoWin's `DynHost` and extension-member model.

This folder is the single scripting implementation. Display-owned member-path callers use `AutoWin.Display.MemberPath`, shared variable roots live on `AW.SharedVars` / `AW.PersistedVars`, and new scripting work belongs here.

For current user-facing syntax, EM authoring guidance, AI guidance, host-to-host EM exchange behavior, and runtime backlog, see `ReflectionScriptManual.md`.

`ReflectionScriptManual.md` is the canonical human/AI contract for the implemented language. Keep this README as a short architectural note and update the manual first when syntax, runtime behavior, editor behavior, EM metadata, access policy, or peer-share exchange changes.

For the current implementation health backlog, see `ReflectionScriptHealthReview.md`.

For the current foreign-host helper/access-policy review, see `ReflectionScriptForeignPolicyReview.md`.

## Runtime Model

ReflectionScript is context-aware and centered on `DynHost`.

- `host` means the current `DynHost`.
- `this` means `host.Data`.
- `root` means `host.RootHost`.
- If no host is supplied, the runtime creates a `DynHost` around a plain object.
- Scripts run in a `ReflectionScriptContext`, not in static global interpreter state.
- `AW.RunScript(script)` is the one-shot host-optional facade; it may receive context variables and typed global functions.
- Embedding applications may provide `ReflectionScriptGlobalFunction` instances per context without adding application dependencies to AutoWin.

The runtime should prefer AutoWin dynamic behavior over raw CLR reflection:

- `DynProperty` get/set
- `DynMethod` invocation through `InvocationService`
- attached properties and methods
- durable `DynHost.ExtensionMembers`
- result history
- runtime-loaded assemblies through `RuntimeAssemblyCatalog`

Raw CLR reflection remains available as a fallback for normal data members.

## Extension Members

Extension members are first-class script artifacts.

An extension member should carry metadata that is useful to both humans and AI models:

- short summary
- usage example or parameter notes
- dependency list
- source script or source reference
- execution budget when evaluation may run code

Dependencies are modeled as member-level metadata, similar to importing a namespace. A script-backed member that depends on another extension member should declare that dependency explicitly so AutoWin can validate, display, serialize, compile, and later migrate the member graph.

Recommended member naming rule:

- Use `Name` for the main human/script surface.
- Use `Name__fork` only when intentionally creating an alternate fork for testing or recombination.
- Code identity is tracked by script fingerprint metadata, not by adding uniqueness to the EM name.

Script-backed extension members are represented by `ReflectionScriptDynProperty` and `ReflectionScriptDynMethod`. They store source text and metadata, and execute through `ReflectionScriptRuntime.Executor`. The parser should add dependency metadata, such as `ReflectionScriptDependencyDynAttribute`, when it creates a DynMember rather than keeping dependency declarations as executable script lines.

`ReflectionScriptDynProperty` supports simple getter-body source and explicit accessor source. Accessor source uses top-level `get { ... }` and optional `set value { ... }` blocks; only accessors, local `function` declarations, and comments are allowed outside the accessor bodies. Scripts can also create dynamic property definitions with `property { get { ... } set value { ... } }` and attach them with `host.em.AddProperty(name, definition, returnType)`. Dynamic method definitions use `method(arg: {Type}) { ... }` and attach with `host.em.AddMethod(name, definition, returnType)`. Use `emOptions()` and pass the returned object as the last `AddProperty`/`AddMethod` argument to attach documentation, dependencies, trailing method defaults, peer-share, source-version, and display metadata from script.

`ReflectionScriptDynProperty` can also be stored (`IsStored = true`) with a field-like runtime `Value`. Runtime assignment may use any value that matches the return type, including non-serializable objects. During host serialization, serializable values are persisted and non-serializable values are skipped; the EM itself still survives and reloads with a `null` value plus skip diagnostics. Since `DynHost.AddExtensionMember` stores a cloned durable member, non-serializable initial values supplied before adding the EM are also skipped; assign runtime-only values after the EM is attached to the host. Scripts can use `host.MemberName = value` or `host.em.SetValue(name, value)` for live same-host stored EM assignment, and `host.em.GetValue(name)` plus metadata helpers for inspection.

Example conceptual metadata:

```text
member: normalizeAddress
summary: Normalize address text from the current customer record.
usage: host.normalizeAddress
depends: Customer.Address
depends: trimText
```

## Access Control

ReflectionScript distinguishes normal hosts from foreign hosts.

Normal hosts:

- may access the same dynamic/reflection surface AutoWin already exposes.

Foreign hosts:

- have limited access.
- public members defined by the concrete class of `host.Data` are accessible by default.
- members marked with `PeerInaccessibleDynAttribute` are blocked.
- members marked with `PeerAccessibleDynAttribute` are accessible even when they are not part of the default public data-class surface.
- the same rule applies to child hosts.
- also use a helper-access profile for built-in host helpers. The standard foreign profile allows inspection helpers (`host.em`, `host.emReceptor`, `results`) and app-policy explanation/start checks, while writes, EM creation/import, receptor receive/accept/trial/manage, and RunResult writes must be explicitly enabled.
- app launching is controlled first by helper access and then by app launch allow rules; a foreign host cannot start an app without a matching app rule.

The current foundation stores the foreign-host marker in `DynHost.Attachments` under `ReflectionScript.IsForeignHost`.

## Running-Time Control

Script-backed extension members can declare and obey an execution budget.

The default foreign-host budget is intentionally small:

- max run time: 5 seconds
- max instruction count: 10,000
- user prompts: disabled

Local hosts are unlimited by default and should not have their capability blocked or reduced by ReflectionScript.

Execution control should happen at two levels:

- member metadata: `ReflectionScriptExecutionBudgetDynAttribute`
- runtime context: `ReflectionScriptContext.ExecutionBudget`

When an EM runs, the runtime should combine the context budget and member budget by choosing the stricter value. The interpreter/compiler should check the budget before every statement and inside loops. Long-running host calls should be invoked through services that can receive a cancellation token where possible.

If a budget is exceeded, execution should stop with a structured issue rather than blocking the UI indefinitely. Script-backed EMs should be treated as non-interactive by default; any member that may show prompts must explicitly opt in with `AllowUserPrompt`.

Compiled EMs should preserve the same budget metadata in the generated manifest so behavior does not change after compilation.

## Compilation Direction

Extension members should eventually be compilable into an updated underlying data class or companion generated class.

Design constraints:

- generated code must preserve a source map back to extension member IDs and host paths.
- generated code should include a manifest of extension member names, dependencies, docs, and source hashes.
- compiled output should be versioned separately from the live host state.
- multiple compiled versions should be able to coexist while old serialized hosts still load.
- generated classes should avoid overwriting user source files.

Suggested generated artifact shape:

- source file or generated assembly
- manifest file
- extension member graph hash
- base data type name and version
- generated type name
- migration notes for renamed or removed extension members

The first compiler target should be conservative: generate a companion type or partial-like wrapper that exposes extension members without mutating the original user-authored class. Updating the underlying data class can come later when versioning and migration rules are clearer.

## Current Priorities

Near-term ReflectionScript work should improve confidence in the language and editor before adding broad new feature areas:

- review TODOs, temporary APIs, confusing names, and weak tests in this folder
- keep IntelliSense behavior aligned with runtime behavior
- keep EM save/open/share workflows clear and dependency-aware
- split editor/runtime files opportunistically when a nearby change makes extraction low risk
- keep the manual current as the canonical human/AI contract

## Design Lineage

Ideas retained from the previous scripting experiment:

- dynamic type lookup
- member-path traversal ideas
- script editor hints
- expression/control-flow experience where still useful

Things intentionally avoided in the current implementation:

- static runtime state
- ad hoc parsing as the long-term parser
- direct reflection invocation for DynMethods
- runtime/UI coupling
- silent member-access failures

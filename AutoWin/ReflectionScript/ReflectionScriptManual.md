# ReflectionScript Manual

ReflectionScript is AutoWin's `DynHost`-centered scripting language. This manual is written for both human users and AI models that help generate or edit script-backed extension members.

This document describes the current implemented language. When behavior changes, update this manual and the AI prompt grammar summary together.

## Table Of Contents

- [Purpose](#purpose)
- [Quick Start](#quick-start)
- [Runtime Context](#runtime-context)
- [Statements](#statements)
- [Expressions](#expressions)
- [Member Access](#member-access)
- [Type Literals And Constructors](#type-literals-and-constructors)
- [Method Calls](#method-calls)
- [Control Flow](#control-flow)
- [Error Handling](#error-handling)
- [Local Functions](#local-functions)
- [Extension Members](#extension-members)
- [EM Metadata](#em-metadata)
- [Dependencies](#dependencies)
- [Editor Diagnostics](#editor-diagnostics)
- [Demo EM Examples](#demo-em-examples)
- [EM Inspection](#em-inspection)
- [Prototype Export And Hot-Swap](#prototype-export-and-hot-swap)
- [Goal Statements](#goal-statements)
- [Access Policy](#access-policy)
- [Peer Share](#peer-share)
- [AI Guidance](#ai-guidance)
- [Runtime Problem Backlog](#runtime-problem-backlog)
- [Current Limitations](#current-limitations)

## Purpose

ReflectionScript is meant to automate and extend live AutoWin object graphs.

Use it to:

- read and update data exposed through `DynHost`
- call dynamic or CLR members allowed by the current access policy
- create script-backed extension member behavior
- compose small workflow actions around inspected objects
- help humans and AI models reason about extension members, dependencies, and policy

ReflectionScript is not intended to become a general replacement for C#.

## Quick Start

Read current data through `this`:

```text
return this.FirstName + " " + this.LastName
```

Read or execute current-host EMs through `host`:

```text
return host.ScriptGreeting("Hello")
```

Create a variable:

```text
name = this.FirstName
return name.ToUpper()
```

Use a loop and diagnostic output:

```text
total = 0
for i = 0; i < 5; i = i + 1 {
    print("i", i)
    total = total + i
}
return total
```

Handle a risky member call:

```text
try {
    return host.RiskyMember()
} catch error {
    print(error.Kind, error.Message)
    return null
}
```

Preview and import one ReflectionScript EM with its dependencies from another host:

```text
previews = host.em.PreviewWithDependencies(otherHost, "SomeSharedEm")
print(host.em.GetPreviewReport(previews))
return host.em.ImportWithDependencies(otherHost, "SomeSharedEm").ImportedCount
```

## Runtime Context

Every script runs with a `ReflectionScriptContext`.

Built-in roots:

- `this` means the current `DynHost.Data`
- `host` means the current `DynHost`
- `root` means `host.RootHost`
- `results` means the shared AutoWin RunResult clipboard
- `policy` means the current host's small policy helper
- `host.results` also means the shared AutoWin RunResult clipboard
- `host.em` means the current host's EM metadata, clone, creation, and import helper
- `host.emReceptor` means the current host's pending inbox for peer-shared EM offers
- `host.app` means the policy-checked app launch helper for the current host
- `host.policy` also means the current host's small policy helper for status and approved presets

If no host is supplied, the runtime creates a `DynHost` around a plain object.

Application code can run a one-shot host-optional script through `AW.RunScript(script)`. The returned `ReflectionScriptResult` preserves the normal success value or structured error. For example:

```csharp
ReflectionScriptResult result = AW.RunScript(
    "return {System.Math}.Max(10, 20)");
```

The caller may supply variables, typed `ReflectionScriptGlobalFunction` instances, an access policy, and an execution budget. Supplied global functions live only in that execution context and remain available inside local script functions. Their names, parameter types, descriptions, and return types feed editor completion, signature help, and pre-run variable inference when the same context is used by an editor. The runtime still creates an internal ephemeral host because policy, diagnostics, roots, and helper behavior are host-anchored; the API is host-optional rather than internally host-free.

Scripts may also see variables created by:

- assignment statements
- method parameters of `ReflectionScriptDynMethod`
- local function parameters
- editor-only test assignments
- `foreach` loop variables
- context-scoped typed global functions supplied by the embedding application

Example:

```text
name = this.FirstName
return name
```

## Statements

Statements are separated by new lines or semicolons.

Supported statement forms:

- `return expression`
- `throw expression`
- `target = expression`
- expression statement, usually a method call
- `if condition { statements } else { statements }`
- `foreach item in expression { statements }`
- `while condition { statements }`
- `do { statements } while condition`
- `for initializer; condition; updater { statements }`
- `switch expression { case value { statements } default { statements } }`
- `try { statements } catch error { statements }`
- `try { statements } finally { statements }`
- `break` inside loops
- `continue` inside loops

Top-level local function declarations are scanned before the script runs. They can be written before or after the main script body.

Line comments start with `//` outside string literals.

Example:

```text
full = this.FirstName + " " + this.LastName // combine names
return full
```

## Expressions

Supported literals:

- strings: `"hello"`
- escaped quote inside a string: `"He said ""hello"""`
- integers: `42`
- floating-point numbers: `1.5`
- booleans: `true`, `false`
- null: `null`
- array literals: `["hello", "world"]`

Supported operators:

- unary `+` and `-` for numeric values
- `+` for numeric addition and string concatenation
- `-`, `*`, `/` for numeric arithmetic
- `==`, `!=`, `>`, `<`, `>=`, `<=`
- `and` and `&&`
- `or` and `||`
- `not` and `!` for boolean negation

Single `&` and `|` are not ReflectionScript boolean operators.

Example:

```text
if this.Age >= 18 and this.Role == "Person" and not (this.FirstName == "Grace") {
    return "allowed"
}
return "blocked"
```

`/` is numeric division, not integer division. Use `cast({Type}, value)` when a specific result type is needed:

```text
whole = cast({int}, 7 / 2) // returns 3
text = cast({string}, whole)
negative = -whole
```

## Member Access

Member paths use dots.

Examples:

```text
return this.FirstName
return host.MyExtensionMember
return root.DataType.FullName
return this.FirstName.ToUpper()
```

Resolution prefers AutoWin dynamic members where applicable:

- current-host extension members
- attached/projection members
- data members from `DynClass`
- CLR members allowed by policy

Indexer access uses brackets:

```text
return this.FirstName[0]
return items[1]
return dict["key"]
```

Assignments can target variables, writable members, and writable indexers:

```text
name = this.FirstName
this.City = "London"
items[0] = "changed"
```

Assignments to typed data members, CLR members, static writable members, stored EM properties, arrays, and generic `List<T>`/`Dictionary<TKey,TValue>` indexers use the same broad conversion rules as `cast({Type}, value)`.

## Built-In Host Helpers

Built-in helpers are reached through the script context:

- `host.em` inspects and manages ReflectionScript extension members.
- `host.emReceptor` inspects and manages incoming peer-share EM offers.
- `results` and `host.results` read or write the shared RunResult clipboard.
- `host.app` explains or starts allowed external applications.
- `host.policy` exposes limited policy status and approved preset application.

Foreign hosts use a separate helper-access profile in addition to normal Dyn/CLR member access. The standard foreign profile allows inspection (`host.em`, `host.emReceptor`, `results`) and app launch checks governed by app allow rules. Mutating helpers such as EM creation/import, stored EM value writes, receptor receive/accept/trial/manage operations, policy preset application, and RunResult writes must be explicitly enabled by policy. App start still requires a matching app launch allow rule.

| Helper/API surface | Required foreign helper access |
| --- | --- |
| `host.em.Names`, `Count`, `GetMeta`, `GetClone`, `Preview*`, `CheckSafety*`, `GetPreviewReport`, `GetSafetyReport`, `ListMeta`, `GetValue` | `EmInspect` |
| `host.em.SetValue` | `EmWrite` |
| `host.em.AddProperty`, `AddMethod` | `EmCreate` |
| `host.em.ImportClone`, `ImportClones`, `ImportWithDependencies` | `EmImport` |
| `host.emReceptor.Count`, `Pending`, `Get*`, `Find*`, `Preview`, `GetReport`, `GetSafetyReport`, `CheckSafety`, `RefreshAllPreviews` | `ReceptorInspect` |
| `host.emReceptor.ReceiveFrom`, `ReceiveClone`, `ReceiveClones` | `ReceptorReceive` |
| `host.emReceptor.TryRun*` | `ReceptorTrial` |
| `host.emReceptor.Accept*`, `TryAcceptAfterTrial*` | `ReceptorAccept` |
| `host.emReceptor.Reject`, `PassTo`, `Remove`, `Clear` | `ReceptorManage` |
| `results.Count`, `Latest`, `All`, `Get`, `FindByType` | `ResultsRead` |
| `results.Add`, `Clear`, `MaxResults` setter | `ResultsWrite` |
| `host.app.CanStart`, `Explain`, audit inspection/clear | `AppExplain` |
| `host.app.Start` | `AppStart` plus an app launch allow rule |
| `host.policy.IsForeignHost`, `RequireSafeReflectionScriptForForeignExtensionMembers`, `ForeignHelperAccess` | `PolicyInspect` |
| `host.policy.ApplyForeignEmExchangeStrict()` | `PolicyApply` |

`host.policy.ApplyForeignEmExchangeStrict()` marks the current host foreign and attaches the same strict exchange policy used by the editor preset. It requires local execution or `PolicyApply` helper access. The resulting policy enables safe ReflectionScript EM import/receptor exchange helpers and does not enable app launch, EM creation, or further policy helper access.

Policy helper examples:

```text
message = policy.ApplyForeignEmExchangeStrict()
return message
```

```text
return host.policy.IsForeignHost + ":" + host.policy.RequireSafeReflectionScriptForForeignExtensionMembers
```

A foreign host without `PolicyInspect` can still be denied from reading policy status:

```text
// Expected error when PolicyInspect is not enabled:
return host.policy.IsForeignHost
```

## Type Literals And Constructors

Type literals use braces:

```text
{System.Math}
{System.DateTime}
{string}
{List<string>}
{Dictionary<string,int>}
{HashSet<string>}
{Queue<int>}
{Stack<int>}
{ArrayList}
{Hashtable}
```

Constructors use `new {TypeName}(args)`.

Examples:

```text
tags = new {System.Collections.ArrayList}()
tags.Add("hello")
tags.Add("world")
return tags.Count
```

```text
names = new {List<string>}()
names.Add("Ada")
return names[0]
```

```text
seen = new {HashSet<string>}()
seen.Add("Ada")
return seen.Contains("Ada")
```

Static members are accessed through a type literal:

```text
return {System.Math}.Max(2, 5)
return {System.DateTime}.Now
```

Static writes require explicit policy and `[ReflectionScriptWritableStaticDyn]` where applicable.

## Method Calls

Method calls use parentheses.

```text
return this.FormatGreeting("Hello")
```

Optional parameters may be omitted.

Parameter arrays can receive normal comma-separated arguments.

Enum parameters can receive enum literal values or convertible names/numbers:

```text
return this.FormatGreetingByTone({AutoWin.Display.Support.Demos.DemoGreetingTone}.Formal)
return this.FormatGreetingByTone("Brief")
```

When writing hints or documentation for methods, include parameter names and types for readability, but script source should pass only argument expressions.

Copy-paste checks for optional and default arguments:

```text
options = emOptions()
options.ArgDefaultValues = ["!"]
greeting = method(prefix: {string}, suffix: {string}) {
    return prefix + this.FirstName + suffix
}
host.em.AddMethod("DynamicGreeting", greeting, {string}, options)
return host.DynamicGreeting("Hi ")
```

```text
return {string}.Join("-", ["Ada", "Grace"])
```

If no overload can bind the supplied arguments, diagnostics include the actual argument types and candidate signatures so the mismatch is easier to repair.

## Control Flow

`if` conditions may be written with or without parentheses:

```text
if this.Age >= 18 {
    return "adult"
} else {
    return "minor"
}
```

```text
if (this.Age >= 18) {
    return "adult"
}
```

`else` can be placed on a new line.

`foreach` iterates any enumerable expression:

```text
text = ""
foreach item in ["hello ", "world"] {
    text = text + item
}
return text
```

Use `break` and `continue` only inside loops.

`while` repeats while the condition is true. Conditions may be written with or without parentheses:

```text
i = 0
total = 0
while i < 5 {
    total = total + i
    i = i + 1
}
return total
```

```text
while (i < 10)
{
    i = i + 1
}
```

Use `break` and `continue` inside `foreach` or `while`.

`for` is useful for bounded repeated work. The initializer runs once, the condition is checked before each iteration, and the updater runs after each completed or continued iteration.

```text
total = 0
for i = 0; i < 5; i = i + 1 {
    total = total + i
}
return total
```

The opening brace may also be placed on the next line:

```text
for (i = 0; i < 3; i = i + 1)
{
    sleep(100)
}
```

The built-in `sleep(milliseconds)` pauses script execution. It is intended for local polling loops, such as waiting briefly for another application's UI to refresh.

The built-in `print(value1, value2, ...)` appends a line to the script output area in the editor. Values are joined with spaces.

The built-in `cast({Type}, value)` converts a value to the target CLR type. Numeric casts to integral types truncate toward zero, which is useful when an integer result is wanted after division. Assignment to typed targets uses the same conversion path.

The built-in `results` object and `host.results` expose the shared AutoWin RunResult clipboard. Common members are `Count`, `MaxResults`, `Latest`, `All`, `Get(index)`, `GetValue(index)`, `GetLatestValue()`, `FindByType({Type})`, `FindValuesByType({Type})`, `Add(value, name, note)`, and `Clear()`.

`host.app` exposes policy-checked app launch helpers: `CanStart(appPath)`, `Explain(appPath)`, and `Start(appPath, arguments?)`.

Built-in functions:

| Function | Result | Notes |
| --- | --- | --- |
| `print(value1, value2, ...)` | `null` | Appends a diagnostic line to the editor output. |
| `sleep(milliseconds)` | `null` | Pauses the current script. Useful for local polling loops. |
| `cast({Type}, value)` | converted value | Converts to common CLR targets including numeric types, `string`, `bool`, `DateTime`, `Guid`, enums, and one-dimensional arrays. Integral numeric casts truncate toward zero. |
| `emOptions()` | EM options object | Creates metadata/options for `host.em.AddProperty(...)` or `host.em.AddMethod(...)`. |

```text
for i = 0; i < 3; i = i + 1 {
    print("i", i)
}

whole = cast({int}, 7 / 2)
when = cast({System.DateTime}, "2026-05-09")
id = cast({System.Guid}, "11111111-1111-1111-1111-111111111111")
```

Loop execution is checked against the current `ReflectionScriptExecutionBudget`.

Local hosts are unlimited by default and should not have their capability blocked or reduced by ReflectionScript. Foreign hosts use a strict default budget of 10,000 interpreted instruction steps and 5 seconds unless an explicit execution budget is supplied.

An EM can carry `ReflectionScriptExecutionBudgetDynAttribute` when a specific budget is desired. Budgets prevent many accidental infinite script loops, but they cannot interrupt a long-running CLR or host method call that has already been invoked.

## Error Handling

Runtime errors can be handled with `try`, `catch`, and `finally`.

```text
try {
    return this.MissingMember
} catch error {
    print(error.Kind, error.MemberName, error.Message)
    return null
}
```

`catch error` creates a block-local variable. The variable name may be changed:

```text
try {
    value = host.RiskyMember()
} catch problem {
    return problem.Code + ": " + problem.Message
}
```

The caught error object has:

- `Message`
- `Code`
- `Kind`
- `MemberName`
- `HostId`
- `Location`
- `IsPolicyDenied`

Common error kinds and codes:

| Kind | Common Code | Meaning |
| --- | --- | --- |
| `Policy` | `RS_POLICY_DENIED` | The current access policy blocked the operation. |
| `Member` | `RS_MEMBER_NOT_FOUND`, `RS_MEMBER_NOT_WRITABLE`, `RS_MEMBER_SET_ERROR`, `RS_MEMBER_NOT_INVOKABLE`, `RS_INVALID_HOST_EM_CALL` | A requested member or symbol was not found, could not be written, failed while setting, could not be invoked, or an invalid `host.em` helper was called. |
| `Function` | `RS_FUNCTION_NOT_FOUND`, `RS_FUNCTION_ARGUMENT_ERROR`, `RS_RECURSIVE_FUNCTION` | A local function call could not be resolved, had wrong arguments, or attempted recursion. |
| `Constructor` | `RS_CONSTRUCTOR_NOT_FOUND`, `RS_CONSTRUCTOR_ERROR` | Constructor binding or execution failed. |
| `Invocation` | `RS_INVOCATION_ERROR` | A host, EM, attached, CLR, or static method call threw or failed during invocation. |
| `Conversion` | `RS_CONVERSION_ERROR` | A cast or typed assignment conversion failed. |
| `Argument` | `RS_ARGUMENT_ERROR`, `RS_ARGUMENT_COUNT_ERROR`, `RS_OVERLOAD_NOT_FOUND`, `RS_AMBIGUOUS_OVERLOAD` | A built-in/helper argument was invalid, argument count was wrong, no overload matched, or overload binding was ambiguous. |
| `Indexer` | `RS_INDEXER_ERROR` | Indexed get/set failed, such as a bad index argument or out-of-range index. |
| `Arithmetic` | `RS_ARITHMETIC_ERROR` | Arithmetic operands or division were invalid. |
| `Expression` | `RS_EXPRESSION_ERROR` | An expression was incomplete or had an invalid operator operand. |
| `Type` | `RS_NOT_ENUMERABLE`, `RS_TYPE_NOT_FOUND` | A runtime value did not support the requested type behavior, or a type literal could not be resolved. |
| `Dependency` | `RS_EM_DEPENDENCY_MISSING`, `RS_EM_DEPENDENCY_CYCLE`, `RS_EM_DEPENDENCY_SELF`, `RS_EM_DEPENDENCY_UNSUPPORTED`, `RS_EM_DEPENDENCY_AMBIGUOUS` | Extension member dependency validation failed. |
| `ExtensionMember` | `RS_EM_NOT_FOUND`, `RS_EM_IMPORT_INVALID`, `RS_EM_IMPORT_NON_SCRIPT`, `RS_EM_IMPORT_INCOMPATIBLE_DATA_TYPE`, `RS_EM_IMPORT_PRIVATE_CONFLICT`, `RS_EM_IMPORT_INCOMPATIBLE_CONFLICT` | Extension member lookup or import/share validation failed. |
| `AppLaunch` | `RS_APP_DENIED`, `RS_APP_START_ERROR` | App launch policy denied a request, or a launch attempt failed. |
| `ControlFlow` | `RS_CONTROL_FLOW_ERROR` | `break` or `continue` was used outside a loop. |
| `Unsupported` | `RS_UNSUPPORTED_STATEMENT` | A statement form was recognized but not supported in that location. |
| `Parse` | `RS_PARSE_ERROR`, `RS_METHOD_DEFINITION_ERROR`, `RS_PROPERTY_DEFINITION_ERROR` | Analyzer/parser validation failed before the script body ran. |
| `Budget` | `RS_BUDGET_EXCEEDED` | The current execution budget was exceeded. |
| `Thrown` | `RS_THROWN_ERROR` | The script raised an error with `throw`. |
| `Runtime` | `RS_RUNTIME_ERROR` | Runtime failed outside a more specific category. |

Use `Kind` for broad branching and `Code` when a judge or workflow needs a stable machine-readable reason:

The CLR catalog `{AutoWin.ReflectionScript.ReflectionScriptDiagnosticCatalog}` exposes the same code list through `All`, `Codes`, and `Find(code)` for AI prompts, editor tooling, and scripts that need to inspect available diagnostics.

```text
try {
    return host.CandidateAction()
} catch error {
    if error.Kind == "Policy" or error.Kind == "Invocation" {
        print(error.Code, error.Location, error.Message)
        return false
    }

    throw error.Message
}
```

`finally` runs after the `try` or `catch` block, including when the block returns, breaks, or continues. If `finally` itself returns, breaks, continues, or fails, that result wins.

```text
try {
    return this.FirstName
} finally {
    print("finished")
}
```

Catchable errors are runtime failures such as missing members, policy denial, bad calls, conversion failures, constructor failures, expression/type failures, and script EM failures. Parse and analyzer errors happen before the script runs and are not catchable, even though diagnostics classify them as `Parse`. Budget errors are reported as `Budget`; a very small exhausted instruction budget may stop the script before a catch block has enough remaining instructions to run. Error handling does not roll back assignments or EM changes that already happened.

Use `throw expression` to raise a script-defined runtime error:

```text
try {
    throw "not ready"
} catch error {
    return error.Kind + ": " + error.Message
}
```

Thrown errors have `Kind` of `Thrown` and `Code` of `RS_THROWN_ERROR`.

For judge-like scripts that run host behavior, prefer a small wrapper function that returns data rather than letting errors escape:

```text
function safeScore(scores, name) {
    try {
        if !scores.ContainsKey(name) {
            throw "missing score"
        }
        return cast({string}, scores[name])
    } catch error {
        return error.Code
    }
}
```

When a script combines collections, casts, loops, params-array calls, and error handling, keep type intent explicit:

```text
names = ["Ada", "Grace", "Missing"]
scores = new {Dictionary<string, int>}()
scores["Ada"] = "1"
scores["Grace"] = 2
parts = new {List<string>}()

foreach name in names {
    parts.Add(name + ":" + safeScore(scores, name))
}

return {string}.Join("|", cast({string[]}, [parts[0], parts[1], parts[2]]))

function safeScore(scores, name) {
    try {
        if !scores.ContainsKey(name) {
            throw "missing score"
        }
        return cast({string}, scores[name])
    } catch error {
        return error.Code
    }
}
```

## Local Functions

Local functions are execution-local helpers for repeated script work.

Format:

```text
function name(parameter1, parameter2) {
    return parameter1 + parameter2
}
```

They are top-level only and are hoisted, so this is valid:

```text
return formatName(this)

function formatName(person) {
    return person.FirstName + " " + person.LastName
}
```

Local functions can read `this`, `host`, `root`, and variables known at call time. Parameters shadow outer variables. Assignments inside a local function are local to that function call and do not update the caller's variables.

Function parameters may optionally declare a type for editor hints:

```text
function formatName(person: {AutoWin.Display.Support.Demos.DemoPerson}) {
    return person.FirstName + " " + person.LastName
}
```

Typed parameters are still dynamically evaluated at runtime. The type annotation is used by the analyzer and editor completion so `person.` can show the declared type's members. Untyped parameters are inferred from call arguments when the editor can determine the argument type; otherwise they are treated as `object` for hints.

Function names must be unique within one script. ReflectionScript local functions do not currently support return type declarations, overloads, nested declarations, or recursion.

## Extension Members

Extension members are durable members stored on `DynHost.ExtensionMembers`.

Script-backed extension members are:

- `ReflectionScriptDynProperty`
- `ReflectionScriptDynMethod`

A script property has a name, return type, source, and metadata. A simple property source is a getter body:

```text
return this.FullName
```

For custom writable properties, use explicit accessor blocks:

```text
get {
    return this.FirstName
}

set value {
    this.FirstName = value
}
```

When a property EM source uses explicit accessors, only `function` declarations, `get` blocks, `set` blocks, and comments are allowed at the top level. Local functions may be placed before or after the accessor blocks. The setter value variable is named by the setter declaration; `set value { ... }` makes `value` available inside the setter.

A stored script property is a `ReflectionScriptDynProperty` with `IsStored = true` and a durable `Value`. It behaves like a writable EM field:

```text
host.StoredNote = "updated"
return host.StoredNote
```

Stored values are field-like runtime values. Assignment accepts any value that matches the property return type, including non-serializable runtime objects. When a host is serialized, serializable stored values are persisted and non-serializable stored values are skipped; the EM survives the save/load round trip and reloads with `null` for that value. `DynHost.AddExtensionMember` stores a cloned durable EM, so non-serializable initial values supplied before the EM is added are also skipped; assign runtime-only values after the EM exists on the host. Use `IsStoredValueSerializable` and `WasStoredValueSkippedOnSerialization` metadata when a tool needs to explain this behavior.

A script method also has parameters. Parameters become script variables during execution.

Example method body:

```text
return prefix + this.FirstName
```

## EM Authoring Checklist

When creating or updating a ReflectionScript EM, define:

- name: use a stable functional root such as `Name`, or `Name__fork` when intentionally testing an alternate fork
- kind: property or method
- return type: use a CLR type name such as `string`, `int`, or `System.Object`
- parameters: method-only, with names and CLR type names
- source: ReflectionScript body
- summary: one sentence describing intent
- usage: a short example such as `host.MemberName(args)`
- notes: constraints, policy expectations, and important side effects
- dependencies: same-host EM names used through `host.MemberName`
- peer-share intent: whether another host may clone this EM's code
- test values: editor-only assignments for method parameters or local variables
- stored property value: for field-like properties, choose stored mode and provide an initial value; non-serializable runtime values are allowed but are not persisted

Before saving or sharing:

- run the script against a representative host
- review editor diagnostics
- review dependency suggestions and manually add missing EM dependencies
- decide whether the EM should be private or peer-shareable
- avoid direct access to denied foreign-host members
- keep side effects intentional and documented
- prefer `ReflectionScriptPortableDynAttribute` only when the EM is intentionally independent of `this`

For AI-generated EMs, also include minimal examples, expected result type and sample result, and any policy rules the EM requires.

AI-oriented EM proposal checklist:

1. Use `Name` for the main EM or `Name__fork` for an explicit alternate fork.
2. Add `Summary`, `Usage`, and `Notes`.
3. Declare every same-host EM dependency.
4. Set peer-share only when host-to-host code exchange is intended.
5. Prefer portable code only when it does not rely on current data members.
6. Include test arguments or test assignments.
7. Avoid denied members and explain any policy-sensitive operation.
8. Use the receptor workflow for host-to-host exchange instead of direct copying.

## EM Metadata

Extension member metadata should help both humans and AI models.

Important metadata:

- summary
- usage
- notes
- source version
- dependencies
- execution budget
- access attributes
- additional `DynAttribute` metadata for display/action behavior

The editor can attach extra member-level `DynAttribute` values with JSON. Use this for generic AutoWin metadata such as display names, order, tooltips, peer access, or future icon/button attributes.

Format:

```json
[
  {
    "type": "DisplayMemberDyn",
    "properties": {
      "DisplayName": "Greeting",
      "DisplayOrder": -10,
      "Tooltip": "Shown by the displayer."
    }
  },
  {
    "type": "PeerAccessibleDyn"
  }
]
```

`type` may be a full type name or a short DynAttribute name. `args` may be added for attributes that need constructor arguments, and `properties` sets public writable properties or fields. Do not include ReflectionScript-managed metadata such as source, docs, generated name, dependencies, or projection markers in this JSON.

The metadata dialog has preset buttons for common extra attributes:

- `Add Display` inserts `DisplayMemberDyn`
- `Add Peer Access` inserts `PeerAccessibleDyn`
- `Add Budget` inserts `ReflectionScriptExecutionBudgetDyn`
- `Add Inline Action` inserts `InlineActionDyn`
- `Validate` checks the JSON without closing the dialog
- `Attribute Types` opens a generated catalog of loaded `DynAttribute` types, constructors, and writable fields/properties

Peer-share is not a DynAttribute. It is an access-policy capability, so set it from the policy controls or AI proposal peer-share flag.

## Dependencies

Dependencies are metadata, not executable import lines.

When an EM depends on another EM, use `ReflectionScriptDependencyDynAttribute`.

Dependency metadata helps AutoWin:

- validate EMs before execution
- explain EM relationships to users
- serialize and migrate EM graphs
- build AI prompts
- later compile or transform EMs

The script editor metadata dialog can attach dependencies when saving an EM. Before Save To and Save As, the editor scans the source for same-host `host.Member` references and preselects detected dependency checkboxes. The user may adjust the final dependency list manually before saving.

Save To and Save As validate the selected dependency graph before writing the EM. Missing dependencies, self-dependencies, dependency paths, and cycles are reported as dependency errors and block the save. If an existing EM already has a missing dependency, the metadata dialog keeps it visible as a selected `(missing)` dependency so it can be fixed deliberately.

When running an opened EM from the editor, the editor also validates that EM's saved dependency metadata before execution and reports dependency errors in the output area.

When the editor title ends with `*`, the visible script has unsaved edits. Opening another member from the same editor asks before discarding those edits.

## Editor Diagnostics

The ReflectionScript editor analyzes source while you type.

Diagnostics currently include:

- syntax-level local function errors, such as duplicate function names or incomplete function bodies
- warnings for likely unresolved bare local function calls, such as `formtName(this)` when only `formatName(person)` exists
- detected same-host EM dependency candidates

Analyzer diagnostics include line/column information when the analyzer can identify a source location.

Analyzer errors disable Save To and Save As until resolved. Analyzer warnings do not block saving.

Run remains available even when warnings are present. After Run, the output includes execution diagnostics:

- status
- elapsed time in milliseconds
- optional test-value setup time
- host type
- current EM key
- return type and value, or runtime error with line/column information when available
- variables created or updated during the run

Editor-only test assignments run before Run and Run Selection. They are useful for method parameter testing and are not saved as EM source.

Run Options can append successful return values to the shared AutoWin RunResult clipboard. This keeps the raw returned objects available to other AutoWin result pickers and compatible-argument helpers. The default maximum is 1000 results; use `Set Max RunResults...` to change it. Run diagnostics show whether the return value was added, the current RunResult count/max, and structured error kind/code/member/location when a run fails.

In the editor, `Ctrl+Space` shows hints for the current caret context. At a root expression position, it includes language keyword snippets, literals, built-in functions, local functions, known variables, and `this`/`host`/`root`.

Hint list controls:

- type `.` after an expression to open member hints
- type `{` in a type-literal position to open type hints
- type letters to filter hints; starts-with matches sort above contains matches
- click a hint to insert it
- use Up/Down/PageUp/PageDown while hints are open to choose a hint, then Tab to insert it
- Esc closes the current hint list
- a no-hints message means the editor recognized a completion context but found no matching visible member

Root snippets include typed and untyped local-function templates:

```text
function name(parameters) {
    
}

function name(arg: {Type}) {
    
}
```

Root snippets also include supported control-flow and EM-definition templates, including:

```text
try {
    
} catch error {
    print(error.Kind, error.Code, error.Message)
} finally {
    
}

property {
    get {
        return expression
    }

    set value {
        
    }
}

method(arg: {Type}) {
    return expression
}
```

When writing a typed function parameter, `{` after `:` opens type hints:

```text
function formatName(person: {AutoWin.Display.Support.Demos.DemoPerson}) {
    return person.FullName
}
```

Editor hints use best-effort type inference. The editor can infer:

- simple assignment types, including `name = "Ada"`, `count = 3`, `items = ["Ada", "Grace"]`, and `value = cast({Type}, expression)`
- local function return types when return paths are clear
- untyped local function parameters from call arguments, such as `result = echo("hello")`
- `foreach` loop variable type inside an open loop body when the enumerable type is known

The editor is conservative with control flow. If `if` branches assign different types, the variable is treated as unknown. Assignments inside completed `for`, `while`, and `foreach` loop bodies are treated as uncertain because a loop may run zero times. Use `cast({Type}, value)` when you want explicit hints for a value that is currently ambiguous or `null`.

By default, the diagnostics line focuses on analyzer status and inferred variables. The Tools menu has `Show Completion Diagnostics` when parser-state details are needed, `Copy Diagnostics` for reporting, and `Open Manual` for the full language reference:

```text
completion: root target='' partial='fo' replaceStart=0 hints=4
```

Useful modes include `none`, `root`, `type`, `constructor`, and `member:<target>`.

When the caret is inside call arguments, the diagnostics line may also show signature help and active argument position:

```text
signature: FormatGreeting(prefix : String) : String [arg 1/1]
```

## Demo EM Examples

The ReflectionScript demo editor opens a DemoPerson host with example EMs.

Example property:

```text
ScriptDisplayName : string
return this.FullName + " from " + this.City
```

Example parameterless method:

```text
ScriptIntroduce() : string
return this.Introduce()
```

Example parameterized method:

```text
ScriptGreeting(prefix : string, suffix? : string = "!") : string
return prefix + ", " + this.FullName + suffix
```

In script source, access these through `host`:

```text
return host.ScriptDisplayName
return host.ScriptIntroduce()
return host.ScriptGreeting("Hello")
return host.ScriptGreeting("Hello", "!!")
```

## EM Inspection

`host.em` is an extension-member inspector and management surface.

It does not replace direct EM access:

```text
return host.ScriptGreeting("Hello")
```

Use `host.em` when script or AI assistance needs metadata:

```text
return host.em.Names
return host.em.All
return host.em.Has("ScriptGreeting")
return host.em.GetMeta("ScriptGreeting").Summary
return host.em.IsReflectionScript("ScriptGreeting")
return host.em.IsStoredProperty("StoredNote")
host.em.SetValue("StoredNote", "updated")
return host.em.GetValue("StoredNote")
return host.em.GetClone("ScriptGreeting").Source
return host.em.PreviewClone(host.em.GetClone("ScriptGreeting")).Report
return host.em.ImportClone(host.em.GetClone("ScriptGreeting")).ImportedCount
previews = host.em.PreviewClones([host.em.GetClone("ScriptName"), host.em.GetClone("ScriptGreeting")])
return host.em.GetPreviewReport(previews)
return host.em.ImportClones([host.em.GetClone("ScriptName"), host.em.GetClone("ScriptGreeting")]).ImportedCount
previews = host.em.PreviewWithDependencies(otherHost, "ScriptGreeting")
return host.em.ImportWithDependencies(otherHost, "ScriptGreeting").ImportedCount
return host.em.ListImportableFrom(otherHost)[0].LocalName
return host.em.GetAllMeta()[0].LocalName
```

Default script and editor completion treat the EM root/main fork as the human surface. For example, the main EM `ScriptGreeting` is available as `host.ScriptGreeting()`. Non-main forks such as `ScriptGreeting__experiment` are intentionally not shown in normal `host.` hints. Use explicit `host.em` calls such as `host.em.GetMeta("ScriptGreeting__experiment")`, `host.em.GetValue("ScriptGreeting__experiment")`, or `host.em.GetClone("ScriptGreeting__experiment")` when a script is deliberately testing a fork.

Code identity is stored as fingerprint metadata: a 32-byte SHA-256 hash of normalized source. During import, an EM with the same signature group and fingerprint is skipped as a duplicate; an EM with the same signature group and a different fingerprint is imported as a host-local fork.

The metadata editor shows the parsed identity as root and fork while naming an EM. It rejects malformed identity names such as an empty fork (`Name__`). Dependency suggestions prefer stable root/main names such as `ScriptGreeting` when the script uses `host.ScriptGreeting`; if the script explicitly names a fork such as `host.ScriptGreeting__experiment`, that explicit dependency name is preserved.

AI proposal import uses the same identity validation and dependency normalization rules as the editor. The editor's Member menu also includes `Identity Report`, which lists roots, forks, malformed names, and suggested reclassification targets without changing the host.

Example identity workflow:

```text
options = emOptions()
options.Summary = "Main greeting fork."
options.Usage = "host.Greet()"
options.PeerShare = true

main = method() {
    return "Hello " + this.FirstName
}
host.em.AddMethod("Greet", main, {string}, options)

trialOptions = emOptions()
trialOptions.Summary = "Experimental greeting fork."
trialOptions.Usage = "host.em.GetClone(\"Greet__trialA\")"
trialOptions.PeerShare = true

trial = method() {
    return "Hi " + this.FirstName
}
host.em.AddMethod("Greet__trialA", trial, {string}, trialOptions)

return host.Greet() + " | " + host.em.GetMeta("Greet__trialA").Name
```

`host.em.GetMeta(name)` returns metadata such as name, identity text/root/fork/main-fork flag, script fingerprint hex/short values, kind, signature, return type, parameter text/names/types, access text (`RWXS`), summary, usage, notes, dependencies, dependency status/error, source version/length, `IsReflectionScript`, `IsStoredProperty`, stored-value diagnostics, `CanRead`, `CanWrite`, `CanExecute`, `CanPeerShare`, `CanExposeSource`, and extra DynAttribute summaries.

`host.em.GetValue(name)` returns the current value of a visible property EM. `host.em.SetValue(name, value)` writes a writable same-host property EM directly. This is useful for stored ReflectionScript properties because runtime-only non-serializable values stay attached to the live EM. `host.MemberName = value` uses the same in-place behavior for current-host stored EMs.

Convenience checks are available as `host.em.IsReflectionScript(name)`, `host.em.IsStoredProperty(name)`, `host.em.IsStoredValueSerializable(name)`, and `host.em.WasStoredValueSkippedOnSerialization(name)`.

## Prototype Export And Hot-Swap

The script editor can export current-host ReflectionScript EMs as a prototype package. The package stores generated C# source, a `prototype.json` manifest, all current-host script sources, and per-EM metadata. The generated class carries `ProtoTypeDyn`, and each generated script-backed member carries `ScriptSourceDyn` with the 32-byte normalized-source hash.

Default inherited-class exports use a prototype-hash name: `<BaseTypeName>__<prototypeHash12>`, for example `DemoPerson__a8f31c2d9b7e`. The full prototype hash is stored in `prototype.json` and `generated/generated.manifest.json`. The hash is computed from the prototype-relevant host shape: root data type, generation mode, generated member selection, script inventory/forks, normalized script hashes, selected metadata, dependencies, and stored EM values when available. If the prototype can be binary-serialized, export also writes `prototype.snapshot.bin` plus its hash; non-serializable prototype state is reported in `PrototypeSnapshotError` without blocking source export.

Generated source can be compile-verified before promotion with `ReflectionScriptGeneratedSourceCompileVerifier`. The verifier creates a temporary SDK project, adds the generated `.cs` file, attaches the requested references, runs `dotnet build`, and returns the build output.

Prototype packages can be compiled and loaded with `ReflectionScriptPrototypeCompiler.CompilePackage(packageDirectoryOrPrototypeJsonPath)`. The compiler reloads the package, builds the generated source into `compiled/<prototypeHash16>/`, writes `compiled/compile.manifest.json`, loads the assembly through `RuntimeAssemblyCatalog` by default, and returns the generated type. The generated type can then be instantiated directly or passed to the hot-swap service when it inherits from the host's definition type. Compile failures include structured diagnostics mapped back to generated line/column, generated member, script hash, package `.rs` source file, and per-EM metadata when possible. The editor also has `Tools > Compile Prototype Package...` for selecting a `prototype.json` and loading the compiled generated type.

Compiled candidates can be discovered with `ReflectionScriptPrototypeCandidateRegistry`. It scans a prototype package root for packages that have `compiled/compile.manifest.json`, reports package/type/hash/snapshot/assembly details, and can load the generated type. Candidate rows include the prototype hash, prototype recsite, recsite history count, and a relation label: `same hash`, `same lineage`, `related lineage`, `unrelated`, or `not checked`. In the editor, `Tools > Prototype Candidates...` lists compiled candidates compatible with the current host; use `Inspect` to see the full candidate/package/snapshot/promotion report details, or `Promote` to shallow-copy state into the compiled type.

Old compiled candidates can be removed with `ReflectionScriptPrototypeCandidateRegistry.DeleteCandidatePackage(candidate, packageRoot)`. It refuses to delete folders outside the selected prototype root or folders that do not look like compiled prototype packages. `ReflectionScriptPrototypeCandidateDeleteOptions` can restrict deletion by prototype hash prefix, prototype recsite prefix, and compile age. `FilterDeleteCandidates(...)` can also keep the newest compiled package per prototype hash while pruning older matching packages. In the editor, `Tools > Prune Prototype Candidates...` offers these filters before listing compiled package candidates and deletes selected package folders after confirmation.

Non-editor runtimes can use `ReflectionScriptPrototypeRuntimeService` to scan a prototype package root, load compiled candidates, and promote a host to a selected compiled type. `ReflectionScriptPrototypeRuntimePromotionPolicy` can filter candidates by prototype hash, prototype recsite, generated type name, fallback-member count, minimum compile time, and candidate ordering. This is the server/runtime path for using the same compiled prototype packages without opening the script editor.

For the common loop, `Tools > Build Prototype Candidate...` combines export and compile into one command. After it succeeds, the compiled candidate is registered by its package/compile manifests and appears in `Prototype Candidates...`. `Tools > Build and Promote Prototype...` runs the same export/compile path and immediately promotes the current editor host to the generated compiled type when the build succeeds. `Tools > Load External Prototype Candidate...` can load an external `prototype.json` package or a compiled `.dll`; package-backed candidates keep full source lookup/reconciliation support, while DLL-only candidates can still be inspected and promoted when their type is compatible.

Each successful promotion records a promotion report on the live host and, when a package directory is known, writes `promotions/<timestamp>.promotion.json` inside that package. The report records promotion time, package path, prototype hash, prototype recsite, generated type, source/replacement types, state-copy counts, and EM reconciliation counts. `Tools > Host Evolution History` shows the current host recsite history plus attached promotion reports. `Tools > Rollback Last Promotion...` uses the latest attached promotion report to load `prototype.snapshot.bin`, replace the current `DynHost.Data` with the saved snapshot object, and restore the snapshot EM inventory. Rollback depends on the package snapshot; DLL-only promotions without a package cannot be rolled back this way.

Prototype packages can be reloaded with `ReflectionScriptPrototypePackageService.LoadPackage(packageDirectoryOrPrototypeJsonPath)`. Reload returns the prototype manifest, generated manifest/source, script inventory, per-script metadata, snapshot file path, recorded snapshot hash, computed snapshot hash, hash-match status, and any missing/corrupt file issues. `LoadPrototypeSnapshotHost(...)` deserializes `prototype.snapshot.bin` back to the saved prototype `DynHost` when the snapshot exists. In the editor, `Tools > Inspect Prototype Package...` shows this audit report and can open the snapshot host in a separate ReflectionScript editor. `Tools > Restore From Prototype Snapshot...` loads a package snapshot and shallow-copies saved snapshot state into the current host data instance without replacing the current object reference.

Compiled member source can be traced with `ReflectionScriptPrototypeSourceLocator`. Given a `ScriptSourceDyn` member attribute or a script hash, the locator searches one package or a package root, reloads matching packages, and returns the `.rs` source file, per-EM metadata, generated member name, package path, and prototype manifest details. In the editor, `Tools > Locate Script Source...` lists script-backed members on the current or last compiled generated type, or accepts a pasted hash when no generated type is available, then prints the matching package/source details.

Export includes every current-host ReflectionScript fork in the script inventory. Generated C# members default to the main fork for each EM root. Non-main forks remain in the package so later evolution can inspect, compare, or promote them.

Export can also update an optional shared EM library by setting `ReflectionScriptPrototypePackageOptions.EmLibraryRoot`. The library stores one `.rs` copy per script hash under `scripts/<hash-prefix>/` plus `index.json` references back to prototype packages and EM keys. Prototype packages still keep their own script files, so the library is an index/cache for search and reuse rather than the source of truth. Library references include the EM signature when written by current builds; older entries can recover signatures from their referenced package metadata when the package is still available. Editor prototype export updates the default library under `AutoWin.EMLibrary`; `Tools > Inspect EM Library...` can choose a library root and search by hash, EM name, package path, or source text. `Tools > Open EM Library Script...` searches the same library, shows matching script/package references, compares the selection with any current-host match, and opens the selected source as a Save As draft with recovered method/property signature metadata.

When exporting, the editor offers two generation shapes:

- create a new inherited class with a suggested name such as `CustomerEvolved`
- extend the current class by generating a partial class with the current type name

Inherited class generation is the default. It preserves base-class behavior and emits only the script EM members, since normal data members already live on the base class. Partial-current-class generation is useful only when the original type source is available and declared partial.

For inherited classes, generated source forwards accessible base constructors. If a compiled evolved type has no default constructor, prototype promotion can infer constructor arguments from the current source object by matching constructor parameter names to source properties or fields, such as `firstName` to `FirstName`. Explicit constructor arguments may still be supplied through `ReflectionScriptPrototypeHotSwapOptions.ConstructorArguments`.

The export dialog shows class name, namespace, package root, package name, generated main-fork count, full script inventory count, and each current-host script EM row. Main forks are marked as generated; non-main forks are kept as inventory.

Native C# conversion covers the normal C#-like ReflectionScript subset used for efficient EM promotion: return statements, expression statements, local variable assignments, member/indexer assignments, `if`/`else`, `switch`/`case`/`default`, `while`, `do`/`while`, `for`, `foreach`, `try`/`catch`/`finally`, `break`, `continue`, `throw`, `this` access, `host.Member` access as `this.Member`, type literals, constructors, array literals, `cast(...)`, and `and`/`or`/`not` operator spelling. Stored ReflectionScript properties become normal auto-properties. Source that uses runtime helper surfaces such as `host.em`, `host.app`, `host.policy`, `host.emReceptor`, `root`, `results`, `print`, `sleep`, local functions, or property/method definition helpers still exports with runtime fallback until those semantics are mapped safely.

The remaining runtime-fallback boundary is intentional. The compiler does not yet translate local functions, helper-backed host surfaces (`host.em`, `host.app`, `host.policy`, `host.emReceptor`), global graph/runtime variables (`root`, `results`, `policy`, `otherHost`), utility calls (`print`, `sleep`), or script-created EM definition helpers (`method(...)`, `property(...)`, `emOptions(...)`). These paths require runtime policy, graph context, or EM metadata semantics that are broader than direct C# statement conversion.

Hot-swapping is optional. Long-running hosts may create an instance of an evolved class, copy the current prototype instance state into it, and replace `DynHost.Data`. `ReflectionScriptPrototypeStateCloneUtility.CopyInstanceState(source, target)` performs shallow instance state transfer: it walks fields through the inheritance chain, includes private fields by default, skips static fields, does not deep-clone referenced objects, and returns a report of copied, skipped, or failed members. `ReplaceHostData(host, replacementData)` copies state and then installs the replacement as the host data.

`ReflectionScriptPrototypeHotSwapService` wraps this as the runtime replacement workflow. `PreviewHotSwap(...)` creates or accepts an evolved replacement instance, verifies type/container compatibility, shallow-copies state into the replacement without touching `DynHost.Data`, and returns the copied/skipped/error member report. `HotSwap(...)` runs the same checks and then assigns `DynHost.Data`. The editor promotion commands show the preflight report before confirmation. This updates the known `DynHost`/container owner only; arbitrary external CLR references to the old object are not discovered or rewritten.

After successful promotion, `ReflectionScriptPrototypePromotionReconciler` can remove dynamic ReflectionScript EMs that are now represented by translated compiled members. It compares current-host script EM fingerprints with generated members carrying `ScriptSourceDyn`, verifies package metadata says the generated member was translated and not runtime fallback, then removes that main EM and its forks. Main EMs without a translated compiled match remain dynamic, and forks remain only when their main fork remains.

Scripts can create a property definition object with `property { ... }` and add it to the current host:

```text
p = property {
    get {
        return this.FirstName
    }

    set value {
        this.FirstName = value
    }
}

host.em.AddProperty("DynamicFirstName", p, {string})
```

The third `AddProperty` argument is optional and defaults to `object`. It may be a type literal such as `{string}` or a type name string.

Scripts can also create a method definition object with `method(...) { ... }` and add it to the current host:

```text
m = method(prefix: {string}) {
    return prefix + ", " + this.FullName
}

host.em.AddMethod("DynamicGreeting", m, {string})
return host.DynamicGreeting("Hello")
```

Method-definition parameters may omit types, in which case they default to `object`. The third `AddMethod` argument is optional and defaults to `object`.

Use `emOptions()` to attach metadata when a script creates an EM. The options object supports `Summary`, `Usage`, `Notes`, `SourceVersion`, `Dependencies`, `ArgDefaultValues`, `PeerShare`, `DisplayName`, `Tooltip`, and `DisplayOrder`. Pass it as the last argument:

```text
options = emOptions()
options.Summary = "Dynamic greeting after an encounter."
options.Usage = "host.DynamicGreeting(\"Hello\")"
options.Dependencies = ["ScriptName"]
options.ArgDefaultValues = ["!"]
options.PeerShare = true
options.DisplayName = "Dynamic Greeting"

m = method(prefix: {string}, suffix: {string}) {
    return prefix + ", " + this.FullName + suffix
}

host.em.AddMethod("DynamicGreeting", m, {string}, options)
return host.DynamicGreeting("Hello")
```

`ArgDefaultValues` supplies trailing method-parameter defaults. For a method `(prefix, suffix)`, `["!"]` makes only `suffix` optional; `["Hello ", "!"]` makes both parameters optional. Non-trailing optional parameters are not supported by the metadata editor and should be avoided in generated scripts.

The object returned by `property { ... }` is a CLR `ReflectionScriptPropertyDefinition`. The object returned by `method(...) { ... }` is a CLR `ReflectionScriptMethodDefinition`.

`host.em.All`, `host.em.ListMeta()`, and `host.em.GetAllMeta()` return metadata for all visible same-host EMs.

Script source is exposed through `meta.Source` only for local hosts or for foreign-host EMs that are peer-shareable. Check `meta.CanExposeSource` before relying on source availability.

`host.em.GetClone(name)` returns a deep-cloned `DynMember`, not the live host member. Local hosts can clone visible EMs. Foreign hosts can clone only ReflectionScript EMs whose source may be exposed. Missing, hidden, private, or non-shareable foreign EMs return `null`.

`host.em.PreviewClone(member)` previews a cloned `DynMember` import without changing the host. It returns a `ReflectionScriptExtensionMemberPeerSharePreviewItem` with fields such as `CanImport`, `ActionText`, `Kind`, `Signature`, `ReturnTypeName`, `ParameterText`, `Dependencies`, `DependencyStatus`, `IdentityText`, `IdentityRootName`, `IdentityForkName`, `IdentityIsMainFork`, `ScriptFingerprintShort`, `ScriptFingerprintHex`, `SourceFingerprintHex`, `HasSource`, `SourceLength`, `Message`, and `Report`. Preview rows also include safety preflight fields: `SafetyStatus`, `SafetySummary`, `SafetyProblemLocation`, `SafetyProblemLine`, `SafetyProblemColumn`, `SafetyProblemUsage`, and `SafetyProblemMessage`. If safe-ReflectionScript enforcement is enabled for a foreign receiver, denied or unknown safety rows are shown as `skip safety` and cannot be selected for import or trial.

`host.em.ImportClone(member)` imports a cloned `DynMember` into the current host through the same peer-share import gate used by host-to-host exchange. It deep-clones before storing, imports only ReflectionScript EMs, validates dependencies, respects private conflicts, and returns a `ReflectionScriptExtensionMemberPeerShareResult`.

Import results keep the original count fields and also expose `Items`, a per-member row array. Each row includes `Name`, `LocalName`, `IdentityText`, `IdentityRootName`, `IdentityForkName`, `IdentityIsMainFork`, `ScriptFingerprintShort`, `ScriptFingerprintHex`, `SourceFingerprintHex`, `Kind`, `Signature`, `ReturnTypeName`, `ParameterText`, `DefaultParameterText`, `ActionText`, `CanImport`, `Selected`, `Imported`, `Skipped`, `CompatibilityOverride`, `ErrorKind`, `ErrorCode`, `ErrorMember`, `Message`, `DependencyStatus`, `CompatibilityStatus`, `SafetyStatus`, `SafetySummary`, `SafetyProblemLocation`, `SafetyProblemUsage`, `SafetyProblemMessage`, `HasSource`, `SourceLength`, and `Report`. Result-level safety fields include `SkippedSafetyCount`, `SafetyStatus`, and `SafetySummary`.

Use `host.em.PreviewClones(members)`, `host.em.GetPreviewReport(previews)`, `host.em.GetSafetyReport(previews)`, and `host.em.ImportClones(members)` for batch exchange. Batch preview/import validates dependencies across the full cloned set, which is important when one EM depends on another EM in the same exchange. `GetSafetyReport` returns a compact safety-only report with allowed/denied/unknown counts and first problem location/usage for each row.

Use `host.em.PreviewWithDependencies(sourceHost, name)` and `host.em.ImportWithDependencies(sourceHost, name)` when importing one EM by name from another host. They clone the named ReflectionScript EM plus any dependency EMs named by `ReflectionScriptDependencyDynAttribute`, then preview/import that dependency closure as one batch. Dependency grafting imports as few dependencies as possible: if the receiver already has a matching exact, minor-stem, or main-fork dependency, the source dependency is not imported. Ambiguous receiver/source stems block preview with dependency diagnostics.

Dependency grafting example:

```text
// Receiver already has Greet.
// Source has Greet and EncounterLine.
// EncounterLine depends on Greet.
previews = host.em.PreviewWithDependencies(sourceHost, "EncounterLine")
print(host.em.GetPreviewReport(previews))

// The preview imports EncounterLine but skips source Greet because
// the receiver's local main fork already satisfies dependency Greet.
result = host.em.ImportWithDependencies(sourceHost, "EncounterLine")
return result.Items[0].DependencyGraftingText
```

Preview/result rows expose `DependencyGraftingNotes` and `DependencyGraftingText` so scripts and AI prompts can explain whether a dependency was satisfied by exact match, fork stem, or main fork.

Use `host.em.ListImportableFrom(sourceHost)` to list source-host ReflectionScript EM metadata that can be cloned for import under the current policy.

Use `host.em.CheckSafety(name)`, `CheckCloneSafety(member)`, `CheckClonesSafety(members)`, or `CheckWithDependencies(sourceHost, name)` to statically check a ReflectionScript EM closure before running or importing it. Safety checking requires every EM in the dependency closure to be ReflectionScript-backed and checks referenced CLR types/members, host data/EM members, host helpers, built-ins, and unresolved dynamic references against the current access policy. `Allowed` means no denied or unknown rows were found; `Unknown` means the analyzer could not prove safety statically.

Safety results expose `Status`, `Summary`, `AllowedCount`, `DeniedCount`, `UnknownCount`, `ProblemItems`, `FirstProblem`, and `Report`. Each item has `ReportLine`, `DisplayTarget`, `DisplayLocation`, and `DisplayUsage` so scripts, AI prompts, and UI code can show the same per-usage diagnostic text.

If `ReflectionScriptAccessPolicy.RequireSafeReflectionScriptForForeignExtensionMembers` is true on a foreign host, EM import and receptor trial-import enforce the safety result. Denied or unknown safety rows skip the EM with `RS_EM_SAFETY_DENIED` or `RS_EM_SAFETY_UNKNOWN`.

Safety report examples:

```text
// Denied example: a script EM uses a static member that the receiver policy blocks.
previews = host.em.PreviewWithDependencies(otherHost, "UnsafeProcessStart")
return host.em.GetSafetyReport(previews)
// Report includes Denied > 0 and a usage such as {System.Diagnostics.Process}.Start.
```

```text
// Unknown example: a script EM uses a dynamic type name that cannot be proven safe.
previews = host.em.PreviewWithDependencies(otherHost, "DynamicTypeUse")
return host.em.GetSafetyReport(previews)
// Report includes Unknown > 0 and the unresolved usage/location.
```

```text
offer = host.emReceptor.ReceiveFrom(otherHost, "SharedSkill")
return host.emReceptor.GetSafetyReport(offer.OfferId)
```

The editor policy preset `Foreign EM Exchange Strict` marks the host foreign, enables strict Dyn/CLR/approved-assembly rules, requires safe ReflectionScript EMs, and enables only the helper set needed for EM exchange inspection/import plus receptor receive/trial/accept. It does not enable app launch or EM creation by default.

Replacing an existing peer-shareable EM is allowed only when the incoming EM has the same member kind, return type, parameter count, parameter names, and parameter types. Private conflicts and incompatible replacements are skipped and shown in the preview report.

## EM Receptor

`host.emReceptor` is a pending inbox for EM exchange. Receiving an offer clones EM code into the receptor and does not change the host's live EMs until the offer is accepted.

```text
offer = host.emReceptor.ReceiveFrom(otherHost, "SharedSkill", "encounter")
print(offer.Report)
result = host.emReceptor.Accept(offer.OfferId)
row = result.Items[0]
return result.ImportedCount + ":" + row.LocalName + ":" + row.Imported + ":" + row.ErrorCode
```

Common members:

- `host.emReceptor.Count` and `PendingCount`
- `host.emReceptor.Offers` and `Pending`
- `host.emReceptor.GetLatest()` and `GetLatestPending()` return the newest offer, or `null`
- `host.emReceptor.FindByMember(name)` and `FindPendingByMember(name)` return the newest offer containing an EM by full key or local name
- `host.emReceptor.FindImportableByMember(name)` returns the newest pending offer whose current preview can import that EM
- `host.emReceptor.FindTrialableByMember(name, allowCompatibilityOverride? : bool)` returns the newest pending offer that can trial-run that EM
- `host.emReceptor.GetImportableOffers()` returns pending offers with at least one importable current preview row
- `host.emReceptor.GetTrialableOffers(allowCompatibilityOverride? : bool)` returns pending offers with at least one trialable current preview row
- `host.emReceptor.ReceiveFrom(sourceHost, name, note)` receives one ReflectionScript EM plus its declared dependencies
- `host.emReceptor.ReceiveClone(member)` and `ReceiveClones(members)` receive already-cloned EMs
- `host.emReceptor.Preview(offerId)` refreshes the import preview against current host state
- `host.emReceptor.GetReport(offerId)` returns the full import preview report for an offer
- `host.emReceptor.GetSafetyReport(offerId)` returns the compact safety-only report for an offer
- `host.emReceptor.GetCompatibilitySummary(offerId)` refreshes preview and returns a compact summary with counts and status
- `host.emReceptor.CheckSafety(offerId)` returns a static safety result for the whole offer
- `host.emReceptor.RefreshAllPreviews()` refreshes every pending offer, useful after loading a serialized host
- `host.emReceptor.Accept(offerId)` imports selected/importable preview rows
- `host.emReceptor.AcceptWithCompatibilityOverride(offerId)` imports with an explicit data-type compatibility override
- `host.emReceptor.TryRun(offerId, memberName, arg1?, arg2?)` temporarily overlays an offer, runs one EM against the live host, then restores the overlaid EM keys
- `host.emReceptor.TryRunArgs(offerId, memberName, args)` trial-runs with an array/list of arguments, useful when argument count is decided by script
- `host.emReceptor.TryRunWithCompatibilityOverride(offerId, memberName, arg1?, arg2?)` trial-runs with an explicit data-type compatibility override
- `host.emReceptor.TryRunArgsWithCompatibilityOverride(offerId, memberName, args)` combines array/list arguments with the compatibility override
- `host.emReceptor.TryAcceptAfterTrial(offerId, memberName, args, rejectOnFailure? : bool)` trial-runs first, accepts on success, and optionally rejects on failure
- `host.emReceptor.PassTo(targetHost, offerId, note)` copies a received offer to another host's receptor without importing it
- `host.emReceptor.Reject(offerId, reason)`, `Remove(offerId)`, and `Clear()`

Accepting an offer requires the receiving host's data type to satisfy the EM's defining data type. For example, an EM created for `Person` can be accepted by a `Student : Person` host, but an EM created for `Student` is blocked on a plain `Person` host. The blocked offer can still remain in the receptor and be passed to a compatible child or peer host. Add `ReflectionScriptPortableDynAttribute` only when an EM is intentionally independent of `this` and the donor data surface. Use `AcceptWithCompatibilityOverride` only when a host intentionally wants to try the EM anyway; runtime can still fail if the script uses missing `this` members.

Offer fields include `OfferId`, `ReceivedAt`, `SourceHostId`, `SourceHostTypeName`, `Status`, `Note`, `MemberCount`, `PreviewItems`, `Report`, `Result`, `TrialCount`, and `LastTrial`. Accepted offers remain in the receptor for history; remove or clear them when no longer needed.

Importable/trialable receptor filters use current `PreviewItems`. After loading a serialized host, call `host.emReceptor.RefreshAllPreviews()` before using those filters. Stored summaries are still available before refresh through `offer.GetStoredMemberSummary(name)`.

In the editor Receptor tab, the `Safety` button fills the receptor report pane with `host.emReceptor.GetSafetyReport(selectedOfferId)`.

Offer helper methods make encounter logic easier to write:

- `offer.HasMember(name)` checks whether the offer contains an EM by full key or local name
- `offer.GetMemberNames()` returns the local EM names in the offer
- `offer.GetImportableMemberNames()` returns local names from the current preview rows that can be imported
- `offer.GetBlockedMemberNames()` returns local names from the current preview rows that are blocked
- `offer.GetAction(name)` returns the current preview action text for one offered EM
- `offer.CanImport(name)` returns whether the named EM can be accepted/imported under the current preview
- `offer.CanTryRun(name)` returns whether the named EM can be trial-run without a compatibility override
- `offer.CanTryRun(name, true)` also treats data-type-incompatible ReflectionScript EMs as trialable with compatibility override
- `offer.GetBlockedReason(name)` returns a direct reason for a blocked preview row, or empty text if it is importable
- `offer.GetMemberSummary(name)` returns a compact line with action, import/trial flags, signature, defaults, dependency status, source length, and blocked reason
- `offer.GetStoredMemberSummary(name)` returns the receive-time serialized summary snapshot, useful after loading a host before refreshing previews
- `offer.GetCompatibilitySummary()` returns a compact summary from current preview rows
- `offer.GetTrialSummary()` and `offer.GetTrialSummary(name)` return the most recent compact trial report, or the durable short trial summary if no detailed report exists

```text
offer = host.emReceptor.ReceiveFrom(otherHost, "Greet")
print(offer.GetMemberSummary("Greet"))
print(offer.GetStoredMemberSummary("Greet"))
if offer.CanTryRun("Greet") {
    trial = host.emReceptor.TryRunArgs(offer.OfferId, "Greet", ["Hello "])
    print(offer.TrialCount + ":" + offer.LastTrial.Success)
    print(trial.ReturnValue)
} else if offer.CanTryRun("Greet", true) {
    trial = host.emReceptor.TryRunArgsWithCompatibilityOverride(offer.OfferId, "Greet", ["Hello "])
} else {
    print(offer.GetBlockedReason("Greet"))
}
```

Each `offer.Members` row stores a serialized receive-time snapshot: `LocalName`, `ActionText`, `CanImport`, `CanTryRun`, `CanTryRunWithCompatibilityOverride`, `Signature`, `DefaultParameterText`, `DependencyStatus`, `SourceLength`, `BlockedReason`, and `StoredSummary`. `PreviewItems` are runtime-only and may be empty after serialization until the receptor refreshes previews, but the stored member summary remains available.

### Encounter Workflow

The usual host encounter flow is:

1. Find an existing pending offer for the desired EM, or receive it from `otherHost`.
2. Refresh/read compatibility summary.
3. Trial-run the member with the arguments that match its signature.
4. Accept on success, reject or leave pending on failure.
5. Use persisted offer history after serialization to remember what happened.

```text
skillName = "SharedImportGreeting"
offer = host.emReceptor.FindPendingByMember(skillName)
if offer == null {
    offer = host.emReceptor.ReceiveFrom(otherHost, skillName, "encounter")
}

summary = host.emReceptor.GetCompatibilitySummary(offer.OfferId)
print(summary.Message)

decision = host.emReceptor.TryAcceptAfterTrial(offer.OfferId, skillName, ["Encounter"], true)
if decision.Accepted {
    return decision.Trial.ReturnValue
} else {
    return "Not accepted: " + decision.ErrorMessage
}
```

If a blocked offer should be tried by a compatible child or peer host instead, use `host.emReceptor.PassTo(targetHost, offer.OfferId, note)`.

For script-controlled encounters, the receptor filters let a host ignore unrelated pending offers and act only on offers that are currently usable:

```text
host.emReceptor.RefreshAllPreviews()

skillName = "SharedSkill"
offer = host.emReceptor.FindImportableByMember(skillName)
if offer != null {
    decision = host.emReceptor.TryAcceptAfterTrial(offer.OfferId, skillName, ["Encounter"])
    if decision.Accepted {
        return "accepted: " + host.SharedSkill("Again ")
    }
}

trialOffer = host.emReceptor.FindTrialableByMember("PortableTrial", true)
if trialOffer != null {
    trial = host.emReceptor.TryRunWithCompatibilityOverride(trialOffer.OfferId, "PortableTrial")
    print("trial only: " + trial.ReturnValue)
}
```

`FindImportableByMember` is for offers that can be accepted now. `FindTrialableByMember(name, true)` is broader: it also includes ReflectionScript EMs blocked only by donor/receiver data-type compatibility, so a host can trial-run them before deciding whether to pass, reject, or explicitly override compatibility.

Safety results include `Allowed`, `Status`, `Summary`, `AllowedCount`, `DeniedCount`, `UnknownCount`, and `Items`. Each item includes `Status`, `SourceMemberName`, `Kind`, `Target`, `Capability`, `Message`, `ErrorCode`, `SourceLocation`, `Line`, `Column`, and `Usage`. Denied and unknown summaries include the first problem location when the analyzer can tie it to source text.

Trial results include `Success`, `ReturnValue`, `ReturnTypeName`, `ErrorMessage`, `ErrorKind`, `ErrorCode`, `ErrorMember`, `WasLiveRun`, `RestoredExtensionMemberOverlay`, `Warning`, `MemberName`, `Signature`, `DefaultParameterText`, `DependencyStatus`, `SafetyStatus`, `SafetySummary`, `SafetyProblemLocation`, `SafetyProblemUsage`, `SafetyProblemMessage`, `CompatibilityStatus`, `CompatibilityMessage`, `SourceLength`, `CanImport`, `CanTryRun`, `ArgumentTypesText`, `Report`, `ImportedCount`, `CompatibilityOverrideCount`, and `SkippedIncompatibleDataTypeCount`. Trial runs are not a sandbox: they restore the temporary EM overlay, but script side effects on the live host data, external applications, or referenced objects are not rolled back. If safe-ReflectionScript enforcement is enabled for a foreign receiver, denied or unknown safety preview rows fail before live trial execution with `WasLiveRun=false`. `offer.LastTrial` is runtime-only; durable trial history fields are `TrialCount`, `LastTrialAt`, `LastTrialSuccess`, `LastTrialReturnTypeName`, `LastTrialReturnText`, `LastTrialErrorMessage`, `LastTrialSummary`, and `LastTrialReport`.

Example trial report usage:

```text
offer = host.emReceptor.ReceiveFrom(otherHost, "SharedGreeting")
if offer.CanTryRun("SharedGreeting") {
    trial = host.emReceptor.TryRunArgs(offer.OfferId, "SharedGreeting", ["Hi "])
    print(trial.Report)
    return offer.GetTrialSummary("SharedGreeting")
}
return "Cannot trial: " + offer.GetAction("SharedGreeting")
```

`TryAcceptAfterTrial` returns a runtime decision object with `TrialSucceeded`, `Accepted`, `Rejected`, `Status`, `ErrorMessage`, `Trial`, `AcceptResult`, and `ImportedCount`. The durable decision history fields on the offer are `LastDecisionAt`, `LastDecisionStatus`, `LastDecisionTrialSucceeded`, `LastDecisionAccepted`, `LastDecisionRejected`, `LastDecisionImportedCount`, `LastDecisionErrorMessage`, and `LastDecisionSummary`.

## Goal Statements

A root host may carry one or more goal statement EMs.

Recommended names:

```text
GoalStatement
GoalStatement__experiment
```

A goal statement describes the current intended direction for the host graph. AI prompt generation includes root goal statements when policy allows it.

The AI Assist dialog has a `Goal` button that creates or edits a root `GoalStatement` attached-value EM.

Goal statements should usually be private by default and peer-shareable only when the user explicitly allows it.

## Access Policy

ReflectionScript distinguishes local hosts from foreign hosts.

Local hosts may use the normal AutoWin dynamic/reflection surface.

Foreign hosts are restricted by `ReflectionScriptAccessPolicy`.

Access capabilities:

- `R`: read
- `W`: write
- `E`: execute
- `C`: construct
- `SR`: static read
- `SW`: static write
- `SE`: static execute
- `S`: peer-share

Attributes:

- `[PeerAccessibleDyn]` allows peer access
- `[PeerInaccessibleDyn]` blocks peer access
- `[ReflectionScriptWritableStaticDyn]` marks static members that may be writable when policy allows static write

Denied members may appear in editor policy views and AI prompt context so humans and AI models can avoid prohibited access.

### App Launch Policy

Use `host.app` for external application launch decisions:

```text
decision = host.app.Explain("excel.exe")
print(decision.Status, decision.Reason)

if host.app.CanStart("excel.exe") {
    launch = host.app.Start("excel.exe")
    return launch.Status
}

return "not allowed"
```

Local hosts are unrestricted by this helper. Foreign hosts are denied by default and require an explicit app launch allow rule in the host's `ReflectionScriptAccessPolicy`. Rules may be an executable name such as `excel.exe` or a full executable path. Full paths are safer when the exact executable matters.

`host.app.Start(appPath, arguments)` keeps the executable path and arguments separate. Foreign-host app rules can also restrict arguments:

- `AnyArguments`: the app may be launched with or without arguments
- `NoArguments`: the app may be launched only when the argument string is empty
- `StartsWith`: the argument string must start with the configured prefix

The editor Policy tab exposes these through the app rule box, argument mode selector, and argument/prefix box. `Test App` checks the policy decision without starting the app.

The editor warns before adding an `AnyArguments` rule for argument-sensitive app names such as `cmd.exe`, `powershell.exe`, `pwsh.exe`, `python.exe`, `wscript.exe`, `cscript.exe`, and `mshta.exe`. This is guidance only; the runtime still follows the explicit policy rule you choose. Prefer `NoArguments` or `StartsWith` for these apps unless broad argument access is intentional.

`host.app.Explain(appPath, arguments?)` returns `Allowed`, `ArgumentsAllowed`, `Status`, `IsForeignHost`, `AppPath`, `AppName`, `Arguments`, `MatchedRule`, `MatchedArgumentRule`, `ArgumentMode`, `ArgumentPrefix`, and `Reason`. `host.app.Start(...)` returns those fields plus `Started`, `ProcessId`, and `ErrorMessage`.

App launch checks and start attempts are audited on the host. Use `host.app.AuditCount`, `host.app.MaxAuditEntries`, `host.app.GetAudit()`, `host.app.GetLatestAudit()`, and `host.app.ClearAudit()`. The default audit limit is 100 entries. Audit entries include UTC time, action (`Explain` or `Start`), host id/type, app path/name, arguments, allowed/started state, matched rules, reason, error message, and process id when available.

Policy-safe helper examples:

```text
decision = host.app.Explain("excel.exe", "C:\Approved\book.xlsx")
print(decision.Status, decision.Reason)
return decision.Allowed
```

```text
launch = host.app.Start("notepad.exe")
if launch.Started {
    return "started " + launch.ProcessId
}

return launch.Status + ": " + launch.ErrorMessage
```

```text
host.app.Explain("cmd.exe", "/c echo hi")
entry = host.app.GetLatestAudit()
return entry.Action + ": " + entry.Status + ": " + entry.Reason
```

Prefer app policy rules like:

```json
{
  "AppLaunchRules": [
    {
      "AppPath": "notepad.exe",
      "ArgumentMode": "NoArguments"
    },
    {
      "AppPath": "excel.exe",
      "ArgumentMode": "StartsWith",
      "ArgumentPrefix": "C:\\Approved\\"
    }
  ]
}
```

Avoid broad `AnyArguments` rules for shell, scripting, browser, installer, or interpreter executables unless that broad launch surface is intentional and reviewed.

## Peer Share

Peer-share controls whether an EM may be cloned to another foreign host.

Peer-share is separate from ordinary read/write/execute access.

Use peer-share when two DynHosts should exchange public EM behavior while keeping private EMs untouched.

EM code exchange is ReflectionScript-only. Peer-share export/import clones only `ReflectionScriptDynProperty` and `ReflectionScriptDynMethod`. Non-script EMs may still be visible as metadata when policy allows it, but they are skipped during code exchange.

Current access model intentionally does not include extra attributes such as trial-only, visible-only, child-only, or same-type-only sharing. Use existing peer-share policy, compatibility summaries, and explicit trial/accept decisions first. Add new attributes only after a concrete use case proves that reporting and policy rules are not enough.

Receiving peer-shared EMs from the editor opens an import preview first. The preview shows each EM name, kind, signature, peer-share status, dependency status, source preview, and import action such as `new`, `replace`, `blocked dependency`, `skip private conflict`, `skip non-script`, or `invalid`.

Incoming EMs with missing or cyclic dependencies are disabled in the preview. The editor also validates the final selected batch before import, so deselecting a required dependency produces an error instead of creating a broken partial import.

The preview also includes a copyable import report with totals, selected/importable counts, action counts, and blocked-row reasons. This report is useful as a compact diagnostic note for humans or AI assistance.

Host-to-host exchange can use the same pipeline without clipboard JSON. Use `PreviewPeerShareImport(targetHost, sourceHost, sourcePolicy, targetPolicy)` for one-way encounter previews, `PreviewPeerShareExchange(firstHost, secondHost, firstPolicy, secondPolicy)` for two-way previews, and `ImportSelectedPeerShareItems(targetHost, previewItems, targetPolicy)` to apply selected importable rows.

Prompt generation may include source/value details for peer-shareable EMs in foreign context. Private or inaccessible EM source should be omitted.

## Human And AI Contract

ReflectionScript is intentionally readable as a small workflow language. Humans and AI models should rely on the same visible contract:

- `this`, `host`, and `root` define the execution context
- `host.em` is metadata and code-exchange inspection, not normal EM execution
- direct EM use goes through `host.MemberName`
- dependencies are metadata attached to EMs, not import statements in source
- policy determines what a foreign host can read, write, execute, construct, or peer-share
- errors should be reported as clear messages, not hidden or silently ignored
- generated EM proposals should be previewed and user-approved before saving

When asking an AI model for help, provide:

- current host data type and policy mode
- current EM signature, source, metadata, and dependencies
- available accessible members and denied members if relevant
- root goal statement if one exists and policy allows it
- the user's requirement
- any test values or sample expected output

For continued AI help, the editor may omit the manual excerpt to keep repeated prompts smaller. Do this only when the AI conversation already has the ReflectionScript rules; keep the current host, EM metadata, policy, dependency, and test-value context in the prompt.

When an AI model answers, prefer ReflectionScript source plus metadata. C# conversion or compiled EMs should be treated as a later optimization unless the user explicitly asks for it.

## AI Guidance

When generating ReflectionScript:

- prefer small EMs with clear names
- include summary, usage, notes, dependencies, and return type
- use stable root names, or explicit `Name__fork` names when testing alternatives
- respect the access policy surface
- do not use denied members
- prefer ReflectionScript EMs before proposing C# or compiled members
- use local functions for repeated script operations inside one EM
- add typed local-function parameters when they help hints, for example `person: {Namespace.TypeName}`
- keep scripts simple and testable
- include test values for method parameters when useful
- use `host.MemberName` for same-host EM access
- use `while` for bounded repeated operations and update the loop variable inside the body
- use `for` for simple counted loops
- use `sleep(milliseconds)` sparingly for local polling loops
- use `print(...)` for short diagnostic output while testing
- use `try/catch/finally` around risky host, EM, or policy-dependent calls when judging or running another host's behavior
- inspect `error.Kind`, `error.Code`, and `error.Location` when a script judges or reports another host's behavior
- use `throw "message"` when a script intentionally rejects an invalid state
- use `host.app.Explain(...)` before `host.app.Start(...)` when app launch policy or arguments may be denied
- review editor diagnostics and dependency suggestions before saving
- do not assume generated code has been saved or executed

When proposing an EM, include:

```json
{
  "members": [
    {
      "name": "formatGreeting_11111111111111111111111111111111",
      "kind": "Property",
      "returnType": "string",
      "parameters": [],
      "source": "return this.FirstName + \" \" + this.LastName",
      "summary": "Formats a full greeting name.",
      "usage": "return host.formatGreeting_11111111111111111111111111111111",
      "notes": "Generated proposal; review before applying.",
      "dependencies": [],
      "peerShare": false
    }
  ]
}
```

The AI Assist dialog has a `Proposal` button for paste, validation, preview, and user-approved apply. Dependencies must be same-host extension member names. Generated EM names may use identity grafting: `Name` for the main fork or `Name__fork` for an explicit fork. Code identity is stored in script fingerprint metadata, not in the name. A dependency can name the root name (`Name`) or an explicit fork (`Name__fork`). Root names resolve only to the main-fork EM and do not match non-main forks.

## Runtime Problem Backlog

The EM, metadata, policy, editor, and peer-share foundations are now strong enough to shift attention toward language runtime problems.

Good next runtime targets:

- parsing consistency: keep multiline blocks, `else`, `try/catch/finally`, loops, and local functions predictable
- expression coverage: improve numeric conversion, nullable handling, method overload selection, and error locations
- assignment behavior: verify member/indexer writes and side effects are clear under local and foreign policy
- collection support: make array/list/dictionary construction and common generic aliases comfortable without expanding into full C#
- function behavior: decide whether recursion, return type annotations, or function-level diagnostics are worth adding
- runtime diagnostics: continue improving line/column reporting and caught error fields for edge cases not yet covered by missing members, policy denial, conversion, indexer, constructor, and host-call failures
- execution budgets: preserve local-host freedom while keeping foreign-host scripts bounded
- IntelliSense correctness: keep hints aligned with actual runtime resolution, especially variables, function parameters, indexers, generics, and `host.em`

These are language/runtime concerns rather than EM storage or exchange concerns.

## Current Limitations

ReflectionScript currently does not support:

- classes inside a script
- general-purpose modules/imports
- full C# expression syntax
- rollback for failed EM changes
- a sandbox security boundary
- reliable termination of long-running host calls after the call has started
- catching parse or analyzer errors inside script source

Keep language growth guided by real AutoWin and `DynHost` workflows.

# DynHost Serialization Plan

## Goal

Serialize durable, user-authored `DynHost` state without trying to freeze every reflected/runtime member that AutoWin can regenerate.

The durable state is:

- host identity and root display name
- host data when the data object itself is binary-serializable
- `DynHost.ExtensionMembers`

Runtime state is rebuilt:

- reflected fields/properties/methods
- skin-discovered members
- host-attached runtime actions
- attached member projections
- `ParentHost`, `DefDp` wrappers for child hosts, events, display nodes, and UI state

## Durable Store

`DynHost.ExtensionMembers` is the single durable extension-member dictionary:

```csharp
public Dictionary<string, DynMember> ExtensionMembers { get; }
```

Keys are full extension member paths from the current host context. The last path segment is the extension member name.

Examples:

- `Note`
- `Child.Note`
- `Child.Address.Note`
- `ListItem[1].Note`
- `DictItem[home].Note`

Values are cloned serializable `DynMember` instances.

## Attached Members

`AttachedProperties` and `AttachedMethods` are transient runtime projections used by display and invocation code.

Current-host extension members are projected from `ExtensionMembers` into attached lists. These projected clones are marked with `ProjectedExtensionMemberDynAttribute` so they can be rebuilt without disturbing unrelated runtime attached members.

Only `ExtensionMembers` is durable.

## Propagation

When an extension member is added or replaced on a downstream host, it propagates upstream with the host path segment prefixed.

Examples:

- child `Note` -> parent `Child.Note`
- child `Address.Note` -> parent `Child.Address.Note`
- list item `Note` at index `1` -> parent `ListItem[1].Note`
- dictionary item `Note` at key `home` -> parent `DictItem[home].Note`

When a downstream host is dynamically created from a parent, matching parent extension members are shifted into the child.

Examples:

- parent `Child.Note` -> child `Note`
- parent `Child.Address.Note` -> child `Address.Note`
- parent `ListItem[1].Note` -> list item host at index `1` gets `Note`

## Serialization Behavior

`DynHost` uses binary serialization through `SerializeExt`.

Serialized:

- `HostId`
- `Data`
- root display name metadata
- `ExtensionMembers`

Not serialized directly:

- `ParentHost`
- `DefDp`
- `AttachedProperties`
- `AttachedMethods`
- `DataUpdated`
- `DynClass` runtime cache references

On deserialize, AutoWin rebuilds the display-name wrapper, runtime class references, and attached extension projections.

## Root Save/Load Workflow

The tree root save workflow now saves the selected root `DynHost`, not just `host.Data`.

Root load remains backward-compatible:

- if a file contains a `DynHost`, AutoWin loads it as a serialized host
- if a file contains an older data-only payload, AutoWin wraps the data in a root host as before

`SerializedRootHostFactory` still owns serialization filename metadata.

## Node Host Save/Load

Node context menu actions:

- `Show host`
- `Serialize host`
- `Deserialize host`

Deserializing into a root replaces the root host.

Deserializing into a child preserves the live parent/`DefDp` relationship, checks data compatibility, applies compatible data, replaces that node's extension members, and propagates extension-member changes upstream.

`DynHostSerializationApplyService` returns structured issues for failed apply operations.

## Durable Member Eligibility

Allowed durable members currently include serializable `DynProperty`/`DynMethod` implementations such as:

- `AttachedValueDynProperty` when its value is serializable
- `ReflectionScriptDynProperty`
- `ReflectionScriptDynMethod`
- `MemberPathDynProperty`

Rejected durable members:

- `DelegateDynProperty`
- `DelegateDynMethod`
- non-property/non-method `DynMember` subclasses

Delegate-backed members are runtime callbacks and should remain transient attached members.

## Current Limits

- Binary serialization depends on serializable host data and serializable extension members.
- List item paths are index-based, so list reordering can change which item receives an extension.
- Dictionary item paths use formatted key text. Keys that contain unusual path characters may need a stronger escaping/parsing format later.
- Already-open descendant visual nodes are conservatively rebuilt by display refresh rather than incrementally merged with origin tracking.

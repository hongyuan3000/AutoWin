# ItemFilter Usage

`ItemFilter` filters rows in list-style AutoWin pickers and displayers, including the type picker opened from `Data -> Create instance` on an object node.

## Filtering Loaded Classes

When creating an instance for an object node, AutoWin lists concrete loaded types that can be assigned to the node's declared type. For large type lists, prefer filtering the `Item` column instead of `*`.

Useful class/type filters:

- `PluginSample` matches type text containing `PluginSample`.
- `AutoWin & Display` requires both fragments.
- `AutoWin & !Tests` requires `AutoWin` and excludes `Tests`.
- `Plugin | Sample` matches either fragment.
- `System.Text & !Json` narrows namespace-like type text while excluding a branch.

The create-instance picker keeps item-member expansion off by default, so filtering loaded classes stays responsive even when many assemblies are loaded.

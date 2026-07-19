# Root Serialization Workflow

This note documents the current root save/load boundary. The goal is to keep root serialization understandable without making it part of the core dynamic object model.

## Responsibilities

- `TreeDisplayer` owns the WPF UI flow: menu handling, file/folder dialogs, result windows, and adding successfully loaded roots to the tree.
- `TreeRootSerializationService` owns non-UI orchestration: save-plan creation, save-path resolution, save plus metadata update, and load execution.
- Save helpers handle focused steps: `TreeRootSavePlanFactory`, `TreeRootSavePathResolver`, `TreeRootSaveConflictResolver`, `TreeRootSaveExecutor`, and `TreeRootSaveMetadataUpdater`.
- Load execution is file-by-file through `TreeRootLoadExecutor`, so a failed load does not stop later files from loading.
- `SerializedRootHostFactory` owns loaded-root creation and the `SerializationFilename` attached metadata.
- Save/load result windows intentionally use `WinListDisplayer`, so results remain inspectable through AutoWin's dynamic display model.

## Current Behavior

- Saving selected roots builds editable rows with `Index`, `Root Name`, `Host`, and `File Name`.
- Save writes the selected root `DynHost`, including durable `ExtensionMembers`.
- Blank save filenames are generated from `Root Name`; relative names are resolved under the selected root folder.
- Existing output files are handled by an explicit user choice: overwrite all or auto-suffix all.
- Successful saves update each root host's `SerializationFilename`, so the next save dialog can reuse the latest path.
- Failed saves preserve the previous `SerializationFilename`.
- Loading serialized roots records a result row for every selected file and adds only successful roots to the tree.
- Load accepts both serialized `DynHost` files and older data-only serialized files.
- Loaded `DynHost` roots rebuild transient attached extension projections from `ExtensionMembers`.

## Boundary Notes

- The serialization workflow now persists `DynHost` durable state while keeping reflected/runtime members rebuildable.
- `AttachedProperties` and `AttachedMethods` are transient runtime lists; durable extension members live in `DynHost.ExtensionMembers`.
- Dialog labels and button text live in `TreeRootSerializationDialogText` because several choices depend on exact button text.
- The result objects are plain display data; they are not intended to become the central result-history model.

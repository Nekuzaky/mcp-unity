# Tool reference

46 tools.

Generated from the `[McpTool]` attributes by `docs/brand/gen_tool_reference.py`. Do not edit by hand.

**read** tools never change the project and keep working in read-only mode. **write** tools can change it and are refused in read-only mode. **destructive** tools can lose work; they are flagged so clients can ask you to confirm. Tools marked **needs Full access** can run code, build or change packages: they are refused unless the Access level in the Server window is *Full access*. **reviewable** tools are the write tools that keep working while *[Review AI changes](Review.md)* is on.

## Scene

Objects are addressed by hierarchy path (`Parent/Child`) or by the `id` the tools return. Position and rotation are local unless a tool says otherwise; rotation is euler degrees.

### `get_hierarchy`

*read*

List the GameObjects of the open scenes as a tree: name, path, id, active state and children.

| Argument | Type | Description |
| --- | --- | --- |
| `root` | string | Path or id of the GameObject to start from. Omit for all open scenes. |
| `depth` | integer | How many levels to descend (default 3). |
| `include_components` | boolean | Also list the component types of each object (default false). |
| `max_nodes` | integer | Stop after this many objects (default 300). |

### `find_gameobjects`

*read*

Find GameObjects in the open scenes by name, tag or component type.

| Argument | Type | Description |
| --- | --- | --- |
| `name` | string | Case-insensitive part of the name. |
| `tag` | string | Exact tag. |
| `component` | string | Component type name, e.g. Rigidbody or UnityEngine.UI.Button. |
| `active_only` | boolean | Skip inactive objects (default false). |
| `limit` | integer | Maximum results (default 50). |

### `create_gameobject`

*write, reviewable*

Create a GameObject, empty or from a primitive, with optional parent, transform and components.

| Argument | Type | Description |
| --- | --- | --- |
| `name` (required) | string | Name of the new object. |
| `primitive` | string | Cube, Sphere, Capsule, Cylinder, Plane or Quad. Omit for an empty object. |
| `parent` | string | Path or id of the parent. |
| `position` | array | [x, y, z] local position. |
| `rotation` | array | [x, y, z] local euler angles in degrees. |
| `scale` | array | [x, y, z] local scale. |
| `components` | array | Component type names to add, e.g. ["Rigidbody", "AudioSource"]. |

### `delete_gameobject`

*write, destructive, reviewable*

Delete a GameObject and its children from the scene. Undoable in the Editor.

| Argument | Type | Description |
| --- | --- | --- |
| `target` (required) | string | Path or id of the GameObject. |

### `duplicate_gameobject`

*write, reviewable*

Duplicate a GameObject with its children.

| Argument | Type | Description |
| --- | --- | --- |
| `target` (required) | string | Path or id of the GameObject. |
| `name` | string | Name of the copy. Default: the original name. |

### `update_gameobject`

*write, reviewable*

Change the name, active state, tag, layer or static flag of a GameObject.

| Argument | Type | Description |
| --- | --- | --- |
| `target` (required) | string | Path or id of the GameObject. |
| `name` | string | New name. |
| `active` | boolean | Active state. |
| `tag` | string | Tag (must exist). |
| `layer` | string | Layer name (must exist). |
| `static` | boolean | Mark as static or not. |

### `set_transform`

*write, reviewable*

Set position, rotation (euler degrees) and scale of a GameObject. Only the given values change.

| Argument | Type | Description |
| --- | --- | --- |
| `target` (required) | string | Path or id of the GameObject. |
| `position` | array | [x, y, z] |
| `rotation` | array | [x, y, z] euler angles in degrees. |
| `scale` | array | [x, y, z] local scale. |
| `space` | string | 'local' (default) or 'world' for position and rotation. |

### `set_parent`

*write, reviewable*

Reparent a GameObject. Omit parent to move it to the scene root.

| Argument | Type | Description |
| --- | --- | --- |
| `target` (required) | string | Path or id of the GameObject. |
| `parent` | string | Path or id of the new parent. |
| `keep_world` | boolean | Keep the world position (default true). |

### `list_scenes`

*read*

List the open scenes and the scenes in the build settings.

No arguments.

### `open_scene`

*write*

Open a scene asset. Refuses to discard unsaved changes unless told to.

| Argument | Type | Description |
| --- | --- | --- |
| `path` (required) | string | Scene asset path, e.g. Assets/Scenes/Main.unity. |
| `additive` | boolean | Open next to the current scenes (default false). |
| `discard_changes` | boolean | Allow replacing scenes with unsaved changes (default false). |

### `save_scene`

*write*

Save the open scenes, or only the active one.

| Argument | Type | Description |
| --- | --- | --- |
| `active_only` | boolean | Save only the active scene (default false). |

### `create_scene`

*write*

Create a new scene and save it at a path.

| Argument | Type | Description |
| --- | --- | --- |
| `path` (required) | string | Where to save, e.g. Assets/Scenes/Level1.unity. |
| `empty` | boolean | Create without the default camera and light (default false). |
| `discard_changes` | boolean | Allow replacing scenes with unsaved changes (default false). |
| `overwrite` | boolean | Replace a scene that already exists at this path (default false). |

## Components

`get_properties` and `set_properties` read and write serialized fields by property path (`m_Mass`, `m_LocalPosition.x`, `myField`), the same paths the Inspector uses.

### `add_component`

*write, reviewable*

Add a component to a GameObject.

| Argument | Type | Description |
| --- | --- | --- |
| `target` (required) | string | Path or id of the GameObject. |
| `type` (required) | string | Component class name (Rigidbody) or full name (UnityEngine.Rigidbody). |

### `remove_component`

*write, destructive, reviewable*

Remove a component from a GameObject.

| Argument | Type | Description |
| --- | --- | --- |
| `target` (required) | string | Path or id of the GameObject. |
| `type` (required) | string | Component type name. |
| `index` | integer | Which one when there are several of the same type (default 0). |

### `get_properties`

*read*

Read the serialized properties of a component, a GameObject or an asset, with the property paths to use in set_properties.

| Argument | Type | Description |
| --- | --- | --- |
| `target` (required) | string | Path or id of a GameObject, or an asset path. |
| `component` | string | Component type name. Omit to read the GameObject or asset itself. |
| `index` | integer | Which one when there are several of the same type (default 0). |
| `prefix` | string | Only properties whose path starts with this, e.g. m_LocalPosition. |
| `limit` | integer | Maximum properties (default 200). |

### `set_properties`

*write, reviewable*

Set serialized properties on a component, a GameObject or an asset. Values: numbers, booleans, strings, [x,y,z] vectors, [r,g,b,a] or '#RRGGBB' colors, enum names, asset paths or object paths for references, null to clear.

| Argument | Type | Description |
| --- | --- | --- |
| `target` (required) | string | Path or id of a GameObject, or an asset path. |
| `properties` (required) | object | Map of property path to value, e.g. {"m_Mass": 2, "m_UseGravity": false}. |
| `component` | string | Component type name. Omit to edit the GameObject or asset itself. |
| `index` | integer | Which one when there are several of the same type (default 0). |

### `list_components`

*read*

List the components on a GameObject, in order.

| Argument | Type | Description |
| --- | --- | --- |
| `target` (required) | string | Path or id of the GameObject. |

## Assets

Asset paths start with `Assets/` or `Packages/`. Writes are limited to `Assets` and to embedded or local packages.

### `find_assets`

*read*

Search project assets with the Project window syntax, e.g. 't:Material Red' or 't:Prefab l:Enemy'.

| Argument | Type | Description |
| --- | --- | --- |
| `filter` (required) | string | AssetDatabase search filter. |
| `folders` | array | Folders to search in, e.g. ["Assets/Prefabs"]. Default: the whole project. |
| `limit` | integer | Maximum results (default 50). |

### `read_text_asset`

*read*

Read a text asset such as a C# script, shader, JSON, markdown or a YAML scene.

| Argument | Type | Description |
| --- | --- | --- |
| `path` (required) | string | Asset path. |
| `max_chars` | integer | Truncate after this many characters (default 100000). |

### `write_text_asset`

*write, destructive*

Create a text asset (script, shader, JSON...), or replace one with overwrite: true. Creates missing folders and imports the file. Writing a .cs file triggers a recompile and restarts this server.

| Argument | Type | Description |
| --- | --- | --- |
| `path` (required) | string | Asset path, e.g. Assets/Scripts/Player.cs. |
| `content` (required) | string | Full file content. |
| `overwrite` | boolean | Replace the file if it already exists (default false). |

### `create_folder`

*write*

Create a folder in the project, including missing parents.

| Argument | Type | Description |
| --- | --- | --- |
| `path` (required) | string | Folder path, e.g. Assets/Prefabs/Enemies. |

### `move_asset`

*write*

Move or rename an asset.

| Argument | Type | Description |
| --- | --- | --- |
| `from` (required) | string | Current asset path. |
| `to` (required) | string | New asset path. |

### `delete_asset`

*write, destructive*

Move an asset to the operating system trash.

| Argument | Type | Description |
| --- | --- | --- |
| `path` (required) | string | Asset path. |

### `refresh_assets`

*write*

Import changed files from disk and start compiling scripts if needed.

No arguments.

### `create_material`

*write*

Create a material asset with the project's default shader or a named one.

| Argument | Type | Description |
| --- | --- | --- |
| `path` (required) | string | Asset path ending in .mat. |
| `shader` | string | Shader name, e.g. Universal Render Pipeline/Lit. Default: the render pipeline's default. |
| `color` | array | [r, g, b, a] or '#RRGGBB'. |
| `overwrite` | boolean | Replace the material if it already exists (default false). |

### `instantiate_prefab`

*write, reviewable*

Place a prefab instance in the open scene.

| Argument | Type | Description |
| --- | --- | --- |
| `path` (required) | string | Prefab asset path. |
| `parent` | string | Path or id of the parent. |
| `position` | array | [x, y, z] local position. |

### `create_prefab`

*write*

Save a scene GameObject as a prefab asset and connect it.

| Argument | Type | Description |
| --- | --- | --- |
| `target` (required) | string | Path or id of the GameObject. |
| `path` (required) | string | Prefab asset path ending in .prefab. |
| `overwrite` | boolean | Replace the prefab if it already exists (default false). |

## Editor

State, Play Mode, the Console, menu items, selection, undo and screenshots.

### `get_editor_state`

*read*

Report Unity version, project, play and compile state, active scene and selection. Call this when a request fails or after writing scripts.

No arguments.

### `play_mode`

*write*

Enter, leave, pause or step Play Mode. Entering Play Mode can reload scripts and restart this server: wait and call get_editor_state.

| Argument | Type | Description |
| --- | --- | --- |
| `action` (required) | string | play, stop, pause, resume or step. |

### `get_console_logs`

*read*

Read recent Console messages captured since the Editor last reloaded scripts.

| Argument | Type | Description |
| --- | --- | --- |
| `count` | integer | How many of the latest entries (default 50). |
| `level` | string | all (default), error, warning or log. |
| `contains` | string | Only messages containing this text. |
| `include_stack` | boolean | Include stack traces (default false). |

### `clear_console`

*write*

Clear the Unity Console and the captured log buffer.

No arguments.

### `execute_menu_item`

*write*

Run an Editor menu item by its path, e.g. 'Assets/Refresh' or 'GameObject/Align With View'.

| Argument | Type | Description |
| --- | --- | --- |
| `path` (required) | string | Menu path. |

### `get_selection`

*read*

Return the GameObjects currently selected in the Editor.

No arguments.

### `set_selection`

*write, reviewable*

Select GameObjects in the Editor, or assets by path.

| Argument | Type | Description |
| --- | --- | --- |
| `targets` (required) | array | Paths or ids of GameObjects, or asset paths. Empty to clear. |

### `run_batch`

*write, destructive, reviewable*

Run up to 100 tool calls in one request, in order: one round trip, one undo step, one line in the activity list. All or nothing: if a step fails, the earlier ones are undone. Only read-only and reviewable tools can be steps. A later step can address what an earlier one created by its name or path.

| Argument | Type | Description |
| --- | --- | --- |
| `steps` (required) | array | The calls, e.g. [{"tool": "create_gameobject", "args": {"name": "Step_01", "primitive": "Cube"}}]. |

### `undo`

*write*

Undo or redo the last Editor action.

| Argument | Type | Description |
| --- | --- | --- |
| `action` | string | undo (default) or redo. |

### `screenshot`

*read*

Render the scene to an image. Returns a PNG you can look at.

| Argument | Type | Description |
| --- | --- | --- |
| `source` | string | 'game' for the main camera (default), 'scene' for the Scene view, or a Camera GameObject name. |
| `width` | integer | Pixels, 64 to 2048 (default 960). |
| `height` | integer | Pixels, 64 to 2048 (default 540). |

## Performance

Reads performance and graphics information, so the AI can judge what a level costs.

### `get_stats`

*read*

Report performance and graphics information: editor frame time, Game view render stats (draw calls, batches, triangles, set-pass calls), GPU and graphics API, render pipeline and quality settings, memory, system, and optionally counts of what the open scenes contain. Use it to judge level cost.

| Argument | Type | Description |
| --- | --- | --- |
| `include_scene` | boolean | Also count renderers, lights, colliders, mesh triangles and more in the open scenes (default false, can take a moment on big scenes). |

## Execution

Runs C# inside the Editor. Needs **Full access**.

### `execute_csharp`

*write, needs Full access*

Compile and run C# inside the Editor and return its result. The code is the body of 'static object Run()': use 'return value;' to send something back. UnityEngine, UnityEditor, System, System.IO, System.Linq and System.Collections.Generic are imported. Compile errors come back with line numbers relative to your code. Needs Full access.

| Argument | Type | Description |
| --- | --- | --- |
| `code` (required) | string | Statements to run, for example: return Selection.activeGameObject?.name; |
| `usings` | array | Extra namespaces to import, for example ["UnityEngine.UI"]. |

## Build

Builds the active build target. The build blocks the Editor until it ends: start it with `build_player`, read it with `get_build_report`. Needs **Full access** to start.

### `build_player`

*write, needs Full access*

Build a player for the active build target. The build runs after this call returns and blocks the Editor until it ends, so calls made meanwhile wait. Call get_build_report afterwards. Needs Full access.

| Argument | Type | Description |
| --- | --- | --- |
| `output` | string | Output path, relative to the project or absolute. Default: Builds/<target>/<product name>. |
| `development` | boolean | Development build with debugging enabled (default false). |
| `scenes` | array | Scene asset paths. Default: the enabled scenes of Build Settings. |

### `get_build_report`

*read*

Read the result of the last build_player run: state, result, output path, size, duration and errors.

No arguments.

## Tests

Needs the Unity Test Framework package in the project. `run_tests` needs **Full access**, because tests run project code.

### `run_tests`

*write, needs Full access*

Start the Unity Test Runner. It runs in the background: call get_test_results to follow it. Play Mode tests enter Play Mode and restart this server. Needs Full access, because tests run project code.

| Argument | Type | Description |
| --- | --- | --- |
| `mode` | string | editmode (default) or playmode. |
| `filter` | string | Regular expression matched against full test names, for example MyGame\.Combat. |
| `assembly` | string | Only tests of this test assembly, for example MyGame.Tests. |

### `get_test_results`

*read*

Read the state and result of the last run_tests: running or finished, totals and the failed tests with their messages.

No arguments.

## Packages

Package Manager operations. Adding or removing needs **Full access**, and usually recompiles.

### `list_packages`

*read*

List the packages the project uses, with version, source and whether the project depends on them directly.

| Argument | Type | Description |
| --- | --- | --- |
| `filter` | string | Only packages whose name or display name contains this text. |

### `add_package`

*write, needs Full access*

Add a package by name, name@version, git URL or file: path. Unity resolves it in the background and usually recompiles, which restarts this server. Needs Full access.

| Argument | Type | Description |
| --- | --- | --- |
| `id` (required) | string | For example com.unity.cinemachine, com.unity.cinemachine@3.1.2 or https://github.com/user/repo.git. |

### `remove_package`

*write, needs Full access*

Remove a package from the project. Unity usually recompiles afterwards. Needs Full access.

| Argument | Type | Description |
| --- | --- | --- |
| `name` (required) | string | Package name, for example com.unity.cinemachine. |

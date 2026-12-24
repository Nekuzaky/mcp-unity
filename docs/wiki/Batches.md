# Batches

`run_batch` runs several tool calls in one request. The AI makes one round trip instead of one per change, you get **one `Ctrl+Z`** and **one line** in the activity list, and the batch is **all or nothing**: if a step fails, the steps before it are undone.

It is the difference between placing fifty platforms with fifty calls and placing them with one.

```json
{
  "name": "run_batch",
  "arguments": {
    "steps": [
      { "tool": "create_gameobject", "args": { "name": "Ground", "primitive": "Cube", "scale": [10, 0.2, 4] } },
      { "tool": "create_gameobject", "args": { "name": "Platform_01", "primitive": "Cube", "position": [0, 1, 0] } },
      { "tool": "add_component", "args": { "target": "Platform_01", "type": "Rigidbody" } },
      { "tool": "screenshot", "args": { "source": "scene" } }
    ]
  }
}
```

You do not have to write this yourself. The server tells the AI to use a batch when it has several changes to make, and *"do it in one batch"* in your request works too.

## The reply

The reply is one JSON object with a result per step, in order. Screenshots follow it as images, and the step that took one says `image 1`, `image 2`, and so on.

```json
{ "steps": 4, "results": [ "...", "...", "...", "image 1" ] }
```

A later step can address what an earlier one created by its name or path. Ids are not known in advance. If two objects share a name, use the indexed path (`Platform[1]`).

## What can be a step

A step is a tool that only reads, or one that Unity can undo. In the [tool reference](Tool-Reference.md) these are the tools marked *read* or *reviewable*.

| Group | Can be a step | Call it on its own |
| --- | --- | --- |
| Scene | `get_hierarchy` `find_gameobjects` `list_scenes` `create_gameobject` `delete_gameobject` `duplicate_gameobject` `update_gameobject` `set_transform` `set_parent` | `open_scene` `save_scene` `create_scene` |
| Components | `get_properties` `list_components` `add_component` `remove_component` `set_properties` | |
| Assets | `find_assets` `read_text_asset` `instantiate_prefab` | `write_text_asset` `create_folder` `move_asset` `delete_asset` `refresh_assets` `create_material` `create_prefab` |
| Editor | `get_editor_state` `get_console_logs` `get_selection` `set_selection` `screenshot` | `play_mode` `clear_console` `execute_menu_item` `undo` |
| Performance, Build, Tests, Packages | `get_stats` `get_build_report` `get_test_results` `list_packages` | `execute_csharp` `build_player` `run_tests` `add_package` `remove_package` |

`set_properties` can be a step for objects in a scene. On an asset (a material, a prefab, a ScriptableObject) it writes a file at once, so it is refused inside a batch.

Your own tools can be steps when they are marked `ReadOnly` or `Undoable`: see [Extending](Extending.md#steps-of-a-batch).

A batch cannot contain another batch.

## Checked before anything runs

The whole list is checked first. If one step is wrong, nothing is done and the message names it:

- a step that is not `{"tool": ..., "args": {...}}`, or has another field;
- an unknown tool, or `run_batch` itself;
- a write tool that cannot be undone;
- a tool the [access level](Security.md#access-levels) does not allow;
- a missing or misspelled argument.

```
Batch not started. Step 3 of 5: 'set_transform' has no argument called 'pos'. Nothing was done. It takes: target, position, rotation, scale, space.
```

Some mistakes only show while running, a target that does not exist for example. The batch then stops, everything it did is undone, and the reply says which step:

```
Step 4 of 5 (set_transform) failed, so the whole batch was undone: ...
```

## Limits

| Limit | Value |
| --- | --- |
| Steps in one batch | 100 |
| Time for the whole batch | 45 seconds, checked before each step |
| Request timeout | 60 seconds, as for any call |

A batch that runs out of time is undone, and the reply asks for smaller ones. A single step that takes very long is not interrupted.

## Permissions and review

- At **Read-only**, `run_batch` is refused, even when every step only reads. Make those calls one by one.
- Every step is checked against the access level, like a call made on its own.
- With [Review AI changes](Review.md) on, a batch works like the same calls made one by one: each change is listed and drawn, and **Accept** or **Reject** decides them all together.
- In the [audit log](Security.md), each step has its own line, noted `run_batch 2/5`, after which comes a line for the batch itself. When a batch is undone, the steps that had succeeded are noted `undone`.

## Batches and JSON-RPC arrays

The server also accepts a JSON-RPC array of requests. That only saves round trips: each call is its own undo step, and a failure does not undo the others. Use `run_batch` when the changes belong together.

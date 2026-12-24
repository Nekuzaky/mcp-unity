# Extending

Any static method in your project can become a tool. The package finds them when scripts compile; there is nothing to register.

```csharp
using RavenLink;
using UnityEditor;
using UnityEngine;

static class LevelTools
{
    [McpTool("count_enemies", "Count the objects with a tag in the open scenes.", ReadOnly = true)]
    [McpParam("tag", "string", "Tag to count. Default: Enemy.")]
    static object CountEnemies(ToolArgs args)
    {
        return GameObject.FindGameObjectsWithTag(args.Str("tag", "Enemy")).Length;
    }

    [McpTool("spawn_wave", "Instantiate a prefab several times in a row.", Undoable = true)]
    [McpParam("prefab", "string", "Prefab asset path.", true)]
    [McpParam("count", "integer", "How many (default 3).")]
    [McpParam("spacing", "number", "Distance between copies (default 2).")]
    static object SpawnWave(ToolArgs args)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(args.RequireStr("prefab"));
        if (prefab == null) throw new McpToolException("Prefab not found. Use find_assets with 't:Prefab'.");

        var count = args.Int("count", 3);
        var spacing = args.Float("spacing", 2f);
        for (var i = 0; i < count; i++)
        {
            var copy = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            Undo.RegisterCreatedObjectUndo(copy, "Spawn wave");
            copy.transform.position = new Vector3(i * spacing, 0, 0);
            McpReview.Created(copy);
        }
        return "Spawned " + count;
    }
}
```

## The method

The signature is fixed: `static object Name(ToolArgs args)`, any visibility, in any class. Put the script in an `Editor` folder (it uses `UnityEditor`, so it must stay out of player builds); if your Editor code lives in its own assembly definition, add `RavenLink.Editor` to its references. Tool names are lowercase with underscores and must be unique: a duplicate is ignored and reported in the Console.

Tools run on the Editor's main thread, one at a time, so Unity APIs are safe to call. Keep them short: a request times out after 60 seconds.

## Describing it

`[McpTool(name, description)]` gives the AI the name and what it is for. Write the description for the AI: when to use the tool and what it returns. Set:

- `ReadOnly = true` if it changes nothing. Read-only mode only allows these tools.
- `Destructive = true` if it can lose work, so clients can ask for confirmation.
- `Elevated = true` if it runs code, builds or changes the machine beyond the scene. Elevated tools are refused unless the Access level is *Full access*.
- `Undoable = true` if everything it changes is recorded with Unity's Undo. A failed call is then rolled back, the tool works in [review mode](Review.md) and it can be a [step of a batch](#steps-of-a-batch).

Add one `[McpParam(name, type, description, required)]` per argument. Types are JSON Schema types: `string`, `integer`, `number`, `boolean`, `array`, `object`.

## Reading arguments

| `ToolArgs` | Returns |
| --- | --- |
| `Has(key)` | Whether the argument was sent and is not null. |
| `Str(key, fallback)`, `RequireStr(key)` | A string. `RequireStr` throws a clear error when missing. |
| `Int(key, fallback)`, `Float(key, fallback)`, `Num(key, fallback)`, `Bool(key, fallback)` | Numbers and booleans, with the usual conversions. |
| `Vec3(key)`, `ColorValue(key)` | `Vector3?` from `[x, y, z]` or `{x, y, z}`, and `Color?` from `[r, g, b, a]` or `"#RRGGBB"`. |
| `List(key)`, `Raw(key)` | The parsed JSON array or the raw value. |
| `InBatch` | Whether the call is a step of a batch. |

Resolve objects with `Targets.Require("Path/To/Object")` (hierarchy path or id), components with `Targets.FindComponent(go, "Rigidbody", 0)`, and asset paths with `AssetPaths.Normalize(path)`. Use `PropertyIO` to read or write serialized properties.

## Returning

- A **string** is sent as text.
- A **dictionary, list or number** is sent as compact JSON.
- A **`ToolResult`** can mix text and images: `ToolResult.Text("...")`, `ToolResult.Image(png, "image/png")`.
- Throw **`McpToolException`** for a mistake the AI can correct. Say what was wrong and which tool gives the right value. Any other exception is reported as an error with its type and message.

## Never swallow an error

A `catch` block must do something. Throw `McpToolException` for what the AI can fix, and for anything you have to ignore call `McpLog.Expected(where, exception)` (normal noise) or `McpLog.Warn(where, exception)` (worth knowing). Both are counted and the last one shows in `get_editor_state`.

## Make changes undoable

Register creations with `Undo.RegisterCreatedObjectUndo`, edits with `Undo.RecordObject`, and call `Targets.MarkDirty(obj)` so the scene shows as modified. Every non-read-only call already starts its own Undo group, so one tool call is one `Ctrl+Z`.

## Reviewable tools

In [review mode](Review.md), a tool that writes is refused unless it is marked `Undoable = true`. Mark it only if the Undo system records all of its changes: a file written to disk is not recorded, and **Reject** could not take it back.

To show ghosts, tell the review what you touch: `McpReview.Created(go)` after creating an object, `McpReview.WillChange(go)` before changing one, `McpReview.WillDelete(go)` before destroying one. Outside review mode these calls do nothing. A reviewable tool that calls none of them is listed by its name.

## Steps of a batch

A tool marked `ReadOnly = true` or `Undoable = true` can be a step of [`run_batch`](Batches.md); the others are refused there. In a batch your handler runs inside the batch's Undo group, and an exception it throws undoes every step.

If one path of an undoable tool cannot be undone, writing a file for example, refuse it when `args.InBatch` is true, as `set_properties` does for assets:

```csharp
if (args.InBatch && AssetDatabase.Contains(target))
    throw new McpToolException("Assets are saved at once: call this on its own.");
```

Images returned by a step are added to the batch's reply.

## Testing

Build a `ToolRegistry`, add your `ToolDefinition`, wrap it in `new McpDispatcher(registry, new ImmediateMainThread())` and call `Handle` with a JSON-RPC string, as the package's own tests do.

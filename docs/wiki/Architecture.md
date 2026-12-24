# Architecture

For contributors. The package is in `Packages/com.ravenlink.core`; the rest of the repository is the development project around it.

## Layout

| Folder | Contents |
| --- | --- |
| `Editor/Core` | HTTP server, authentication, JSON, dispatcher, main thread queue, tool registry, settings, audit log, activity, review, batches, client configs. |
| `Editor/Tools` | The tools, one file per area. |
| `Editor/TestRunner` | `run_tests` and `get_test_results`, in their own assembly so the package works without the Test Framework. |
| `Editor/UI` | The window, the overlay and what is drawn in the Scene view. |
| `Bridge~` | The stdio bridge, ignored by Unity. |
| `Tests/Editor` | Edit Mode tests. |

The assemblies are Editor-only, so nothing ships in a player build.

## A call, from end to end

1. An accept thread takes the connection and hands it to the thread pool (`McpServer`).
2. The request is checked: origin, host and token (`McpAuth`), then the project.
3. `McpDispatcher` reads the JSON-RPC message, finds the tool, checks the access level and the arguments.
4. The work is queued for the main thread (`EditorMainThread`), which runs it on the next editor update.
5. There, a tool that writes gets its own Undo group. `AiActivity` records what it touched for the Scene view, `McpReview` for ghosts.
6. The result goes back as MCP content, and the call is written to the audit log and the activity list.

A failed call that can be undone is reverted. `run_batch` is a tool like the others: its handler runs the steps inside its own Undo group and collapses them into one.

## Design rules

- No third-party dependency in the Editor, and no Node or Python needed there.
- Nothing runs on a coroutine. The window and the overlay poll a few times a second and update only what changed.
- Only APIs that exist from Unity 2022.3 to the latest 6000.x; `#if` only for differences between versions.
- No comments in the C#, zero warnings, and the *Power of Ten* rules listed in [CONTRIBUTING](../../Packages/com.ravenlink.core/CONTRIBUTING.md).

## Checks

| Command | Checks |
| --- | --- |
| **Window → General → Test Runner → Edit Mode** | the test suite |
| `python docs/brand/check_rules.py` | the ten rules |
| `python docs/brand/gen_tool_reference.py` | regenerates the [tool reference](Tool-Reference.md) and checks the number of tools |
| `node --check Packages/com.ravenlink.core/Bridge~/ravenlink-bridge.mjs` | the bridge parses |

The release steps are in [CONTRIBUTING](../../Packages/com.ravenlink.core/CONTRIBUTING.md#release-process-maintainers).

<p align="center">
  <img src="Documentation~/images/logo.png" width="96" alt="RavenLink logo">
</p>

<h1 align="center">RavenLink</h1>

<p align="center">
  Let Claude Code, ChatGPT and any MCP client drive the Unity Editor.<br>
  Local MCP server in pure C# · 46 tools · batched calls · scenes, components, assets, scripts, Console, Play Mode, screenshots, C# execution, builds, tests, packages · accept or reject · undoable scene edits · access levels and audit log · token for tunnels
</p>

<p align="center">
  <a href="https://github.com/Nekuzaky/ravenlink/actions/workflows/tests.yml"><img src="https://github.com/Nekuzaky/ravenlink/actions/workflows/tests.yml/badge.svg" alt="Tests"></a>
  <img src="https://img.shields.io/badge/Unity-2022.3%2B-222?logo=unity" alt="Unity 2022.3+">
  <img src="https://img.shields.io/badge/MCP-2025--06--18-222" alt="MCP 2025-06-18">
  <img src="https://img.shields.io/badge/license-MIT-222" alt="MIT">
</p>

---

## Why RavenLink

| | |
| --- | --- |
| **Nothing else to install** | The server is C# inside the Editor and speaks MCP over local HTTP. No Node, Python or companion process for Claude Code, Cursor or VS Code. |
| **Understands your project** | Read and set any serialized field of any component, ScriptableObject or material by property path, so the AI configures your own scripts without a dedicated tool. |
| **Many changes, one call** | `run_batch` runs up to 100 calls at once: one `Ctrl+Z`, one line in the activity list, all or nothing. [Batches](../../docs/wiki/Batches.md). |
| **One button to connect** | Claude Code, Claude Desktop, ChatGPT desktop and Codex, Cursor and VS Code each get their config written from the Server window, and their card says when they are connected. |
| **Permissions you control** | Three access levels: Read-only, Standard and Full access. Code execution, builds, tests and package changes only exist at Full access. Every call, allowed or refused, goes to an audit log. Scene edits are undo steps. |
| **Accept or reject** | Turn on **Review AI changes**: the AI's scene changes show as ghosts and wait for your decision. [How it works](../../docs/wiki/Review.md). |
| **Sees what it did** | `screenshot` returns the Game or Scene view as an image, and `get_console_logs` returns the errors it just caused. |
| **Survives recompiles** | The server stops before a script reload and returns on the same port. Clients retry. |
| **See the AI work** | What the AI creates or changes lights up in the Scene view with the tool's name, an overlay shows what it is doing, and the Scene camera can follow it. Optional. |
| **Black and white** | The window follows the Editor theme, shows state by shape and updates only what changed. [Every tab](../../docs/wiki/Window.md). |
| **Graphics at a glance** | A Graphics tab and the `get_stats` tool: frame time, draw calls, triangles, GPU and API, pipeline, quality, memory. |
| **Yours to extend** | `[McpTool]` on a static method exposes it to the AI. |

## Installation

**Git URL**: **Package Manager** → `+` → *Add package from git URL…*

```
https://github.com/Nekuzaky/ravenlink.git?path=/Packages/com.ravenlink.core
```

Or add it to `Packages/manifest.json`:

```json
"com.ravenlink.core": "https://github.com/Nekuzaky/ravenlink.git?path=/Packages/com.ravenlink.core"
```

Requires Unity 2022.3 LTS or newer.

## Quick start

1. Open the project. The server starts on `http://127.0.0.1:8090/mcp`.
2. Open **Tools → RavenLink → Server** and press **Connect** on your client's card. For Claude Code, this does the same from a terminal:

```bash
claude mcp add --transport http unity http://127.0.0.1:8090/mcp
```

3. Ask: *"List the scene hierarchy and tell me what is missing for a playable character."*

## Tools

| Area | Tools |
| --- | --- |
| **Scene** | `get_hierarchy` `find_gameobjects` `create_gameobject` `delete_gameobject` `duplicate_gameobject` `update_gameobject` `set_transform` `set_parent` `list_scenes` `open_scene` `save_scene` `create_scene` |
| **Components** | `add_component` `remove_component` `list_components` `get_properties` `set_properties` |
| **Assets** | `find_assets` `read_text_asset` `write_text_asset` `create_folder` `move_asset` `delete_asset` `refresh_assets` `create_material` `instantiate_prefab` `create_prefab` |
| **Editor** | `run_batch` `get_editor_state` `play_mode` `get_console_logs` `clear_console` `execute_menu_item` `get_selection` `set_selection` `undo` `screenshot` |
| **Performance** | `get_stats` |
| **Full access** | `execute_csharp` `build_player` `get_build_report` `run_tests` `get_test_results` `list_packages` `add_package` `remove_package` |

Objects are addressed by hierarchy path (`Enemies/Goblin`) or by the `id` the tools return, assets by project path (`Assets/Prefabs/Goblin.prefab`). Each tool, its arguments and its safety flags are in the [tool reference](../../docs/wiki/Tool-Reference.md).

## Add your own tool

```csharp
using RavenLink;
using UnityEngine;

static class MyTools
{
    [McpTool("count_enemies", "Count the Enemy objects in the open scenes.", ReadOnly = true)]
    [McpParam("tag", "string", "Tag to count. Default: Enemy.")]
    static object CountEnemies(ToolArgs args)
    {
        return GameObject.FindGameObjectsWithTag(args.Str("tag", "Enemy")).Length;
    }
}
```

The method must be `static object Name(ToolArgs args)`. Return a string, a dictionary or list (sent as JSON), or a `ToolResult` for images. Throw `McpToolException` for an error the AI should read.

## Security

The server binds to `127.0.0.1` and `::1`, refuses requests carrying a browser `Origin`, and answers a request that looks forwarded (a tunnel) only with the token. The **access level** (Read-only, Standard, Full access) decides what the AI may call: the tools that run code, build or change packages are refused below Full access, and a call that was refused is still written to the audit log. Anything that writes a `.cs` file recompiles your project, so treat Standard like a colleague with commit access and Full access like handing over your keyboard. The [security model](../../docs/wiki/Security.md) lists exactly what is and is not protected.

## Documentation

[Getting started](../../docs/wiki/Getting-Started.md) · [Clients](../../docs/wiki/Clients.md) · [The window](../../docs/wiki/Window.md) · [Watching the AI](../../docs/wiki/Watching-the-AI.md) · [Reviewing changes](../../docs/wiki/Review.md) · [Batches](../../docs/wiki/Batches.md) · [Security](../../docs/wiki/Security.md)

[Tool reference](../../docs/wiki/Tool-Reference.md) · [Protocol](../../docs/wiki/Protocol.md) · [Settings and files](../../docs/wiki/Settings-and-Files.md) · [Troubleshooting](../../docs/wiki/Troubleshooting.md) · [FAQ](../../docs/wiki/FAQ.md) · [Extending](../../docs/wiki/Extending.md) · [Architecture](../../docs/wiki/Architecture.md) · [Changelog](CHANGELOG.md) · [Contributing](CONTRIBUTING.md)

## License

MIT, see [LICENSE.md](LICENSE.md).

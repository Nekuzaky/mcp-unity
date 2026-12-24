<p align="center">
  <img src="docs/images/banner.png" alt="RavenLink, let Claude Code, ChatGPT and any MCP client drive the Unity Editor" width="100%">
</p>

<p align="center">
  <a href="https://github.com/Nekuzaky/ravenlink/actions/workflows/tests.yml"><img src="https://github.com/Nekuzaky/ravenlink/actions/workflows/tests.yml/badge.svg" alt="Tests"></a>
  <img src="https://img.shields.io/badge/Unity-2022.3%2B-222?logo=unity" alt="Unity 2022.3+">
  <img src="https://img.shields.io/badge/MCP-2025--06--18-222" alt="MCP 2025-06-18">
  <img src="https://img.shields.io/badge/server-pure%20C%23-222" alt="Pure C#">
  <img src="https://img.shields.io/badge/license-MIT-222" alt="MIT">
</p>

<p align="center">
  <a href="https://github.com/sponsors/nekuzaky"><img src="https://img.shields.io/badge/Sponsor-GitHub-ea4aaa?logo=githubsponsors&logoColor=white" alt="Sponsor on GitHub"></a>
  <a href="https://buymeacoffee.com/nekuzaky"><img src="https://img.shields.io/badge/Buy%20me%20a%20coffee-nekuzaky-ffdd00?logo=buymeacoffee&logoColor=black" alt="Buy me a coffee"></a>
</p>

```bash
claude mcp add --transport http unity http://127.0.0.1:8090/mcp
```

```text
> Add a red cube called Player at (0, 1, 0) with a Rigidbody, then show me the scene.
  create_gameobject  ✓
  set_properties     ✓
  screenshot         ✓
```

<p align="center">
  <img src="docs/images/server-window.png" width="420" alt="The RavenLink window: one Connect button per client, the last calls of the AI, Scene view switches and access level">
</p>

**RavenLink runs a [Model Context Protocol](https://modelcontextprotocol.io) server inside the Unity Editor.** Claude Code, Claude Desktop, ChatGPT, Cursor, VS Code or any other MCP client can then read and edit your scenes, GameObjects, components, assets and scripts, read the Console, enter Play Mode and look at the result through screenshots. It is a normal Unity package: add it, press nothing, connect.

- **No Node, no Python, no bridge process.** The server is C# in the Editor and speaks MCP over local HTTP. Claude Code connects to it directly.
- **46 tools** for scenes, GameObjects, components and serialized properties, assets, scripts, prefabs, materials, the Console, Play Mode, undo, screenshots and performance stats, plus C# execution, builds, tests and packages at Full access. [Full reference](docs/wiki/Tool-Reference.md).
- **Batches.** `run_batch` runs up to 100 calls in one request: one round trip, one `Ctrl+Z`, one line in the activity list, and nothing is left half done. Fifty platforms take one call instead of fifty. [How it works](docs/wiki/Batches.md).
- **One button to connect.** Claude Code, Claude Desktop, ChatGPT desktop and Codex, Cursor and VS Code each get their config written for you, and their card says when they are connected.
- **Accept or reject.** Turn on **Review AI changes** and what the AI does to a scene waits for you: ghosts show what is new, what moved and what was deleted, and one click keeps it or puts the scene back. [How it works](docs/wiki/Review.md).
- **Scene edits are undo steps.** A tool call that edits a scene is one `Ctrl+Z`, a call that fails halfway leaves nothing behind, and nothing is saved until you or the AI ask for it. No file is replaced without `overwrite: true`.
- **See the AI work.** Whatever the AI touches lights up in the Scene view, white with a black rim and a mark for what happened, with a trail, a scan and a live banner of its calls; a small overlay shows the server, the access level and what the AI is doing, a click on a call selects the object it touched, and an option makes the Scene camera follow it. Handy to watch level design happen. All of it is optional.
- **Black and white, and light on the Editor.** The window follows the light or dark theme, tells state by shape, and updates only what changed. [Every tab](docs/wiki/Window.md).
- **Graphics and performance at a glance.** A Graphics tab shows frame time, draw calls, triangles, GPU and API, render pipeline, quality, memory and system, and `get_stats` gives the same to the AI so it can judge what a level costs.
- **Permissions you control.** Three access levels, *Read-only*, *Standard* and *Full access*: the tools that run code, build, run tests or change packages only work at Full access, behind a confirmation. Every call, allowed or refused, is written to an audit log. It listens on `127.0.0.1` only, refuses requests from web pages, and requires a token for anything that does not come from your machine. See [Security](docs/wiki/Security.md).
- **Survives recompiles.** The server stops before a script reload and comes back on the same port.
- **Extensible in ten lines.** Add `[McpTool]` to a static method in your own project and your AI can call it. See [Extending](docs/wiki/Extending.md).
- **Several projects at once.** A second Unity project takes the next free port by itself, and each config names its project, so an Editor with another one open refuses the call.
- **Tested in the Editor.** 240 Edit Mode tests cover the protocol, the HTTP server, the auth rules, the tools, batches and review mode. They pass on Unity 6000.0 and 6000.7; 2022.3, the declared minimum, has not been run yet.

<p align="center">
  <img src="docs/images/scene-at-work.png" alt="The Scene view while the AI builds: a box and a label on each object it touched and a banner with its last calls" width="100%">
</p>

## Install

Package Manager → `+` → *Add package from git URL…*

```
https://github.com/Nekuzaky/ravenlink.git?path=/Packages/com.ravenlink.core
```

Or add it to `Packages/manifest.json`:

```json
"com.ravenlink.core": "https://github.com/Nekuzaky/ravenlink.git?path=/Packages/com.ravenlink.core"
```

Coming from MCP Unity 0.2.0? It cannot be updated in place: [replace the package](docs/wiki/Getting-Started.md#coming-from-mcp-unity).

Requires Unity 2022.3 LTS or newer. The server starts with the Editor. Open **Tools → RavenLink → Server** to see its state, connect a client and change the port.

## Connect a client

In **Tools → RavenLink → Server**, press **Connect** on your client's card. [What each button writes, and the manual way](docs/wiki/Clients.md).

| Client | What Connect does |
| --- | --- |
| **Claude Code** | Writes a `.mcp.json` the whole team can share. By hand: `claude mcp add --transport http unity http://127.0.0.1:8090/mcp` |
| **Claude Desktop** | Builds an extension with the bridge inside and opens it. Needs Node 18 or newer. |
| **ChatGPT desktop / Codex** | Adds the server to your `config.toml`, after asking and keeping a copy. |
| **Cursor / VS Code** | Writes `.cursor/mcp.json` or `.vscode/mcp.json`. |
| **ChatGPT in the browser** | No button: it needs a public HTTPS address, through a tunnel and the token. [Step by step](docs/wiki/Clients.md#chatgpt-in-the-browser). |

Then ask for something: *"List the scene hierarchy"*, *"Make the enemy prefab slower and put three of them in a row"*, *"Why is the Console red?"*.

## What it can do

| Area | Tools |
| --- | --- |
| **Scene** | `get_hierarchy` `find_gameobjects` `create_gameobject` `delete_gameobject` `duplicate_gameobject` `update_gameobject` `set_transform` `set_parent` `list_scenes` `open_scene` `save_scene` `create_scene` |
| **Components** | `add_component` `remove_component` `list_components` `get_properties` `set_properties` |
| **Assets** | `find_assets` `read_text_asset` `write_text_asset` `create_folder` `move_asset` `delete_asset` `refresh_assets` `create_material` `instantiate_prefab` `create_prefab` |
| **Editor** | `run_batch` `get_editor_state` `play_mode` `get_console_logs` `clear_console` `execute_menu_item` `get_selection` `set_selection` `undo` `screenshot` |
| **Performance** | `get_stats` |
| **Full access** | `execute_csharp` `build_player` `get_build_report` `run_tests` `get_test_results` `list_packages` `add_package` `remove_package` |

`get_properties` and `set_properties` work on any serialized field of any component, ScriptableObject or material, so the AI can configure scripts you wrote yesterday without a dedicated tool.

## Documentation

**[`docs/wiki`](docs/wiki/Home.md)**

| | |
| --- | --- |
| **Using it** | [Getting started](docs/wiki/Getting-Started.md) · [Clients](docs/wiki/Clients.md) · [The window](docs/wiki/Window.md) · [Watching the AI](docs/wiki/Watching-the-AI.md) · [Reviewing changes](docs/wiki/Review.md) · [Batches](docs/wiki/Batches.md) · [Security](docs/wiki/Security.md) |
| **Reference** | [Tool reference](docs/wiki/Tool-Reference.md) · [Protocol](docs/wiki/Protocol.md) · [Settings and files](docs/wiki/Settings-and-Files.md) |
| **Help and development** | [Troubleshooting](docs/wiki/Troubleshooting.md) · [FAQ](docs/wiki/FAQ.md) · [Extending](docs/wiki/Extending.md) · [Architecture](docs/wiki/Architecture.md) |

The [package README](Packages/com.ravenlink.core/README.md) is a one-page tour.

[Changelog](Packages/com.ravenlink.core/CHANGELOG.md) · [Contributing](Packages/com.ravenlink.core/CONTRIBUTING.md) · [Security policy](SECURITY.md) · MIT license

## Support

RavenLink is free and MIT licensed. If it saves you time, you can support its development through [GitHub Sponsors](https://github.com/sponsors/nekuzaky) or [Buy Me a Coffee](https://buymeacoffee.com/nekuzaky).

---

This repository is the development project. The package itself is in [`Packages/com.ravenlink.core`](Packages/com.ravenlink.core).

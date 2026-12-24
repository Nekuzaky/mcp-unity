# Changelog

All notable changes to this package are documented here.
The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and the project adheres to [Semantic Versioning](https://semver.org/).

## [Unreleased]

## [0.3.0] - 2026-12-24

### Added
- **Batches.** `run_batch` runs up to 100 tool calls in one request: one round trip, one undo step, one line in the activity list. If a step fails, the earlier ones are undone. Only read-only and reviewable tools can be steps, and the audit log keeps a line for each.
- **One button to connect a client.** Claude Code, Cursor and VS Code get their config file in the project, ChatGPT desktop and Codex an entry in `config.toml` (asked first, previous file kept), Claude Desktop an extension with the bridge inside. Other servers in an existing file are kept.
- Each client has a card that shows when it is connected or last seen.
- **Project check.** The written address carries the project's id, and an Editor that has another project open refuses the call (HTTP 409) instead of letting the AI edit the wrong one.
- A click on a call in the activity list selects the object it touched and frames it in the Scene view.
- **Review AI changes** (overlay and Dashboard, off by default): the AI's scene changes wait for you. Ghosts in the Scene view show what is new, what moved and what was deleted; **Accept** keeps them, **Reject** puts the scene back with Undo, and the list follows Ctrl+Z and Ctrl+Y. While reviewing, tools that cannot be undone are refused. `get_editor_state` reports what is pending and the last decision.
- `Undoable = true` on `[McpTool]`, and `McpReview.Created`, `WillChange` and `WillDelete`, so your own tools can be reviewed.
- `overwrite` argument on `write_text_asset`, `create_material`, `create_prefab` and `create_scene`.
- `get_editor_state` reports `script_compilation_failed`, and `/health` the project name and id.
- Documentation pages for the window, batches, the protocol, settings and files, troubleshooting and the architecture, with new screenshots.

### Changed
- **Black and white.** The window, the overlay, the Scene view effects and the review panel use no colour, and the window follows the Editor's light or dark theme. Shape now says what colour did: filled or hollow, solid or dashed, inverted for errors and destructive actions. The logo is black and white too.
- The Server window and the Scene view overlay are rebuilt with UI Toolkit and redraw only when something changes.
- The bridge forwards the client's name and session, so Claude Desktop is recognised.
- **MCP Unity is now RavenLink.** The package id is `com.ravenlink.core`, the namespace `RavenLink`, the bridge `ravenlink-bridge.mjs` and its variables `RAVENLINK_*`. Classes and attributes keep their `Mcp` prefix.
- To upgrade from 0.2.0: remove `com.mcpunity.core`, then add `https://github.com/Nekuzaky/ravenlink.git?path=/Packages/com.ravenlink.core`. Do not keep both, they share their asset ids. Port, access level, token and the other settings go back to their defaults once, and Claude Desktop needs **Connect** again, or the new bridge snippet.
- Your own tools: `using McpUnity;` becomes `using RavenLink;`, and an assembly reference to `McpUnity.Editor` becomes `RavenLink.Editor`.
- An existing file is no longer replaced unless the call passes `overwrite: true`.
- An argument a tool does not have is refused instead of ignored.
- A name that matches several objects is refused, with their paths and ids, instead of picking the first one.
- A scene tool that fails halfway is rolled back.

### Fixed
- The message shown when the port is busy ended in a run of blank characters on Windows.
- Object ids in a scene that was never saved were all zeros.
- In Play Mode, creating, moving or deleting an object answered with an error although it was done.
- Script compile errors did not reach `get_console_logs`.
- `set_properties` on a prefab asset did not save the file.
- A tag that does not exist, a refused deletion, reparenting or component removal, and nonsense booleans, enums or references could pass as a success.
- A sprite field could not be set from the path of a texture.
- `execute_csharp` could lose its Console output, or fail to compile on the name `Object`.
- With the server stopped, the stdio bridge now says what to do, and every error carries the request id.
- A call that timed out now says whether anything may have changed.
- `get_hierarchy` could fail on scenes with more objects than `max_nodes` (300 by default).

## [0.2.0] - 2026-12-22

### Added
- Cinematic view of the AI at work in the Scene view: one colour per kind of action, a scan on each new mark, a trail and a cursor following the work, a ghost box where an object was deleted, and a banner with the running tool and the last calls. **Cinematic effects** turns the extras off.

### Changed
- **Tools → RavenLink** shows the server state: while it runs, **Start Server** is checked and greyed out; while it is stopped, **Stop Server** is greyed out.

### Fixed
- The three switches of the Scene view overlay are aligned.

### Security
- In 0.1.0, a web page served by another program on your computer (any `localhost` port) could run tools without a token. A `POST` must now be sent with `Content-Type: application/json`, otherwise it is refused with 415. Update if you use 0.1.0. The bridge and the documented `curl` command already send this header.

## [0.1.0] - 2026-12-21

First release.

### Added
- A Model Context Protocol server inside the Unity Editor: Streamable HTTP on `http://127.0.0.1:8090/mcp`, protocol versions 2025-06-18, 2025-03-26 and 2024-11-05, JSON-RPC batches, keep-alive connections and a `/health` endpoint. Written in C# on plain sockets: no Node, Python or native plugin.
- 45 tools: scene and GameObject editing (`get_hierarchy`, `find_gameobjects`, `create_gameobject`, `delete_gameobject`, `duplicate_gameobject`, `update_gameobject`, `set_transform`, `set_parent`, `list_scenes`, `open_scene`, `save_scene`, `create_scene`), components and serialized properties (`add_component`, `remove_component`, `list_components`, `get_properties`, `set_properties`), assets and scripts (`find_assets`, `read_text_asset`, `write_text_asset`, `create_folder`, `move_asset`, `delete_asset`, `refresh_assets`, `create_material`, `instantiate_prefab`, `create_prefab`) the Editor (`get_editor_state`, `play_mode`, `get_console_logs`, `clear_console`, `execute_menu_item`, `get_selection`, `set_selection`, `undo`, `screenshot`) and, at Full access, code execution (`execute_csharp`), builds (`build_player`, `get_build_report`), tests (`run_tests`, `get_test_results`), packages (`list_packages`, `add_package`, `remove_package`) and performance (`get_stats`).
- Access levels, stored per project: **Read-only**, **Standard** (default) and **Full access**. The tools that run code, build, run tests or change packages are marked `Elevated` and are refused below Full access. Switching to Full access asks for a confirmation. Your own tools can be marked `Elevated = true`.
- `execute_csharp` compiles the snippet with the Roslyn compiler that ships with Unity, runs it on the main thread and returns the value (Unity types as data), the Console output of the run, and compile errors with line numbers relative to your code.
- Audit log: every call, allowed or refused, is appended to `Library/RavenLink/audit.jsonl` with its time, tool, access level, arguments, result and duration (rotates at 5 MB).
- Every tool that changes the project is its own Undo step.
- Extension point: `[McpTool]` and `[McpParam]` on a static `object Name(ToolArgs)` method.
- Security: loopback binding, browser origins refused, token required for forwarded or non-local requests (Bearer header or `?token=`), access levels, asset writes limited to `Assets` and embedded or local packages, path traversal refused.
- **Tools → RavenLink → Server** window with four tabs, drawn in the Nekuzaky look with Bootstrap Icons: a Dashboard (status, start and stop, live activity graph, access level selector, audit log shortcut, auto-start and port, Editor state), a Connect tab with a card per client (Claude Code, Claude Desktop, Cursor, VS Code and a four-step ChatGPT tunnel with the token and a ready connector URL), a searchable Tools browser grouped by area with each argument, and an Activity log with a calls-per-5-seconds graph and an errors filter.
- Bootstrap Icons glyphs for the window, under the MIT license (see `Third Party Notices.md`).
- `Bridge~/ravenlink-bridge.mjs`: a zero-dependency stdio-to-HTTP bridge for clients that only speak stdio, such as Claude Desktop.
- **Watch the AI work.** Objects the AI creates or changes are framed in the Scene view with the tool's name, for a few seconds. A Scene view overlay shows the server state and port, the access level and what the AI is doing right now. Optionally the Scene camera follows each change. The client's name is shown when it connects. All optional, from the Dashboard or the overlay.
- **Graphics tab and `get_stats`**: editor frame time with a live graph, draw calls, set-pass calls, triangles, vertices, shadow casters, texture memory, GPU and graphics API, render pipeline, quality, shadows, color space, Unity and Mono memory, graphics driver memory and the system; `get_stats` returns the same as data, plus counts of what the open scenes contain.
- Automatic port: when a port is taken, for instance by another open Unity project, the server listens on the next free one and remembers it.
- A cube-with-a-port logo, in the window, the Scene overlay and the docs.
- Compiles without a single warning on Unity 6.7, including the new assembly-loading analyzer rules, with the previous code paths kept for older Unity versions.
- Written to Gerard Holzmann's *Power of Ten* rules and checked by `docs/brand/check_rules.py` in CI: no recursion (the JSON reader and writer, scene and hierarchy walks, property writes, result description and folder creation all use explicit stacks), every loop bounded, no function over 60 lines, at least two checks per function (average above two), and no swallowed error: failures that used to be ignored are counted and reported through `McpLog` and `get_editor_state`.
- The server starts again by itself after a script reload even when the Editor is idle: the start is queued on the next editor update with `NextUpdate.Run`, because Unity does not reliably run `EditorApplication.delayCall` then.
- 99 Edit Mode tests and a CI workflow for Unity 2022.3, 6000.0, 6000.3 and 6000.5.

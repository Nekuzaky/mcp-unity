# Changelog

All notable changes to this package are documented here.
The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and the project adheres to [Semantic Versioning](https://semver.org/).

## [Unreleased]

## [0.1.0] - 2026-12-21

First release.

### Added
- A Model Context Protocol server inside the Unity Editor: Streamable HTTP on `http://127.0.0.1:8090/mcp`, protocol versions 2025-06-18, 2025-03-26 and 2024-11-05, JSON-RPC batches, keep-alive connections and a `/health` endpoint. Written in C# on plain sockets: no Node, Python or native plugin.
- 44 tools: scene and GameObject editing (`get_hierarchy`, `find_gameobjects`, `create_gameobject`, `delete_gameobject`, `duplicate_gameobject`, `update_gameobject`, `set_transform`, `set_parent`, `list_scenes`, `open_scene`, `save_scene`, `create_scene`), components and serialized properties (`add_component`, `remove_component`, `list_components`, `get_properties`, `set_properties`), assets and scripts (`find_assets`, `read_text_asset`, `write_text_asset`, `create_folder`, `move_asset`, `delete_asset`, `refresh_assets`, `create_material`, `instantiate_prefab`, `create_prefab`) the Editor (`get_editor_state`, `play_mode`, `get_console_logs`, `clear_console`, `execute_menu_item`, `get_selection`, `set_selection`, `undo`, `screenshot`) and, at Full access, code execution (`execute_csharp`), builds (`build_player`, `get_build_report`), tests (`run_tests`, `get_test_results`) and packages (`list_packages`, `add_package`, `remove_package`).
- Access levels, stored per project: **Read-only**, **Standard** (default) and **Full access**. The tools that run code, build, run tests or change packages are marked `Elevated` and are refused below Full access. Switching to Full access asks for a confirmation. Your own tools can be marked `Elevated = true`.
- `execute_csharp` compiles the snippet with the Roslyn compiler that ships with Unity, runs it on the main thread and returns the value (Unity types as data), the Console output of the run, and compile errors with line numbers relative to your code.
- Audit log: every call, allowed or refused, is appended to `Library/McpUnity/audit.jsonl` with its time, tool, access level, arguments, result and duration (rotates at 5 MB).
- Every tool that changes the project is its own Undo step.
- Extension point: `[McpTool]` and `[McpParam]` on a static `object Name(ToolArgs)` method.
- Security: loopback binding, browser origins refused, token required for forwarded or non-local requests (Bearer header or `?token=`), access levels, asset writes limited to `Assets` and embedded or local packages, path traversal refused.
- **Tools → MCP Unity → Server** window with four tabs, drawn in the Nekuzaky look with Bootstrap Icons: a Dashboard (status, start and stop, live activity graph, access level selector, audit log shortcut, auto-start and port, Editor state), a Connect tab with a card per client (Claude Code, Claude Desktop, Cursor, VS Code and a four-step ChatGPT tunnel with the token and a ready connector URL), a searchable Tools browser grouped by area with each argument, and an Activity log with a calls-per-5-seconds graph and an errors filter.
- Bootstrap Icons glyphs for the window, under the MIT license (see `Third Party Notices.md`).
- `Bridge~/mcp-unity-bridge.mjs`: a zero-dependency stdio-to-HTTP bridge for clients that only speak stdio, such as Claude Desktop.
- 75 Edit Mode tests and a CI workflow for Unity 2022.3, 6000.0, 6000.3 and 6000.5.

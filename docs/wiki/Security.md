# Security

An MCP client connected to RavenLink can do what a person at your keyboard can do in the Editor. Read this page before you open a tunnel or hand the project to an AI you do not watch.

## What the server enforces

| Protection | How it works |
| --- | --- |
| **Loopback only** | The server listens on `127.0.0.1` and `::1`. Other machines on your network cannot connect. |
| **No browser access** | A request that carries an `Origin` header from anything but `localhost`, `127.0.0.1` or `[::1]` is refused with 403. DNS rebinding does not help: a rebound request carries the attacker's host name, which counts as remote and needs the token. |
| **JSON only** | A `POST` must be sent with `Content-Type: application/json`, or it is refused with 415. A web page can only send that to another origin after asking the server first, and the server never agrees. This keeps out pages served by other programs on your computer, which the `Origin` rule lets through. |
| **Token off the machine** | A request whose `Host` is not loopback, or that carries `X-Forwarded-For`, `X-Forwarded-Host` or `Forwarded` (what tunnels add), is answered only with the token, as `Authorization: Bearer TOKEN` or `?token=TOKEN`. The token is 24 random bytes, compared in constant time, stored in your user preferences (never in the project), and replaced with the circular arrow next to it in the Connect tab. |
| **Access levels** | Three levels, set in the Server window and stored per project: **Read-only**, **Standard** (default) and **Full access**. See below. |
| **Right project** | A URL carrying `?project=` is refused with 409 by an Editor that has another project open. It prevents mistakes, not attacks: the id is not a secret. |
| **Client configs** | The **Connect** buttons write only when you press them: project files, `Library/RavenLink/`, and for Codex and ChatGPT desktop your `config.toml`, after asking and keeping a copy. See [Clients](Clients.md). |
| **Audit log** | Every call is appended to `Library/RavenLink/audit.jsonl` (time, tool, access level, arguments, result, duration), including the calls that were refused. The file rotates at 5 MB and stays out of version control. |
| **Path rules** | Asset paths must start with `Assets/` or `Packages/`; `..`, `//` and invalid characters are refused; writes are limited to `Assets` and to embedded or local packages, never to the package cache; the resolved path must stay inside the project folder. |
| **Bounded input** | Request bodies over 8 MB, chunked bodies and oversized headers are refused. Text assets over 2 MB are not written. |
| **No hard deletes** | `delete_asset` moves to the trash. `delete_gameobject` is an Undo step. |
| **Nothing replaced by accident** | A scene, material, prefab or text file that exists is only replaced with `overwrite: true`. |
| **Review mode** | Optional. The AI's scene changes wait for **Accept** or **Reject** in the Editor, and tools that cannot be undone are refused. No tool can accept, reject or turn the mode off. See [Reviewing changes](Review.md). |
| **Batches** | `run_batch` checks every step against the access level before running any of them, takes only tools that read or can be undone, and writes each step to the audit log. See [Batches](Batches.md). |

## Access levels

| Level | The AI can | Tools refused |
| --- | --- | --- |
| **Read-only** | Read scenes, assets and the Console, search, take screenshots, read build and test reports, list packages. | Everything that can change the project. |
| **Standard** | Everything above, and edit scenes, objects, components and assets, including writing scripts. | The *Full access* tools. |
| **Full access** | Everything. | None. |

The **Full access** tools are the ones that run code or change the machine beyond the scene: `execute_csharp`, `build_player`, `run_tests`, `add_package` and `remove_package`. Switching to Full access asks for a confirmation in the Editor, and the Tools tab shows each tool with a lock when the current level refuses it.

A tool you add yourself is *Standard* unless it is marked `Elevated = true` (see [Extending](Extending.md)).

## What it does not protect against

- **Any process on your machine** can call the server without a token, like any localhost service. On a shared computer, use read-only mode or stop the server.
- **Standard access can still end up running code.** `write_text_asset` can write a `.cs` file that Unity compiles and runs inside the Editor with your privileges, and `execute_menu_item` can run any menu command. Review mode refuses both. Without it, only Read-only is a real boundary; Standard keeps the AI away from the obvious code-running tools, not from every way to reach them. Treat Standard like a colleague with commit access.
- **Full access is arbitrary code.** `execute_csharp` runs with your user rights, so it can read and delete files outside the project, start programs and use the network. Use it on a project that is committed, never behind a tunnel, and read the audit log afterwards.
- **A tunnel exposes your project** to whoever has the URL. The token is part of the URL, so the tunnel provider and the AI service can see it. Use Read-only when the AI only has to look, rotate the token afterwards and close the tunnel.
- **The AI can be wrong or be misled.** Text it reads in your project, in the Console or on a web page can try to steer it. Keep a version control commit before a long session and review the diff.

## Recommendations

1. Commit before you start. Everything the AI does is plain project change.
2. Leave the level on **Read-only** when you only want explanations, reviews or screenshots, and on **Standard** for everyday editing. Use **Full access** for a session you are watching, then go back.
3. Keep the default local setup. Open a tunnel only for the time you need it, and not at Full access.
4. Do not paste the token into chats, issues or screenshots. If you did, make a new one.

To report a vulnerability, see [SECURITY.md](../../SECURITY.md).

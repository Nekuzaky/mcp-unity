# Settings and files

## Settings

They are set in the [window](Window.md) or the Scene view overlay, stored per project in your user preferences (`EditorPrefs`), and never committed.

| Setting | Default |
| --- | --- |
| Port | 8090 |
| Start with the Editor | on |
| Access level | Standard |
| Token | 24 random bytes, made the first time |
| Review AI changes | off |
| Show the AI at work | on |
| Cinematic effects | on |
| Follow with the camera | off |

A project is recognised by the path of its `Assets` folder. Move or rename the folder and RavenLink starts again with the defaults and a new token.

The server does not start by itself in batch mode.

## Files

| File | Written | Contains |
| --- | --- | --- |
| `Library/RavenLink/audit.jsonl` | on every call | time, tool, result, duration, access level, arguments and note. At 5 MB it is renamed to `audit.jsonl.1`, replacing the previous one. |
| `.mcp.json` | **Connect**, Claude Code | the server address |
| `.cursor/mcp.json` | **Connect**, Cursor | the server address |
| `.vscode/mcp.json` | **Connect**, VS Code | the server address |
| `Library/RavenLink/ravenlink-unity.mcpb` | **Connect**, Claude Desktop | the extension with the bridge |
| `config.toml` in `~/.codex` or `$CODEX_HOME` | **Connect**, ChatGPT and Codex, after asking | the server address; the previous file is kept as `config.toml.ravenlink.bak` |

`Library/` is not committed. The three project files can be, so your team gets the same setup.

Arguments longer than 600 characters are cut in the audit log.

## Removing RavenLink

Remove the package in the Package Manager. Then delete the `unity` entry from the client files listed above, the extension in Claude Desktop, and `Library/RavenLink` if you do not want to keep the log.

# Getting started

## Install

Package Manager → `+` → *Add package from git URL…*

```
https://github.com/Nekuzaky/ravenlink.git?path=/Packages/com.ravenlink.core
```

The URL has no version tag, so it follows the `main` branch: Package Manager offers new commits through **Update**. To freeze a version, add `#` and a tag or a commit hash to the end of the URL. Releases up to `v0.2.0` were published as MCP Unity and do not contain this path. Unity 2022.3 LTS or newer.

## Coming from MCP Unity

RavenLink is the new name of MCP Unity. Package Manager cannot update one into the other, so replace it:

1. In `Packages/manifest.json`, replace the `com.mcpunity.core` entry with this one and save. Do not keep both: the two packages share their asset ids.

   ```json
   "com.ravenlink.core": "https://github.com/Nekuzaky/ravenlink.git?path=/Packages/com.ravenlink.core"
   ```

2. Open **Tools → RavenLink → Server**. The settings are back to their defaults: check the port and the access level, and copy the new token if you use a tunnel.
3. Claude Code, Cursor and VS Code keep working as long as the address is the same. For Claude Desktop, press **Connect**, or paste the new block from the **Connect** tab: the bridge file and its `RAVENLINK_*` variables changed.
4. If you wrote your own tools, `using McpUnity;` becomes `using RavenLink;`, and an assembly definition that references `McpUnity.Editor` must reference `RavenLink.Editor`.

## The server starts by itself

When the Editor loads the project, RavenLink starts listening on `http://127.0.0.1:8090/mcp`. Open **Tools → RavenLink → Server** ([every tab is described here](Window.md)):

- the pill at the top says *Running* and the port, with **Stop** next to it;
- each client has a card with a **Connect** button, and shows *Connected* once that client has made a request;
- **Activity** lists the last calls: click one to select the object it touched and frame it in the Scene view;
- **Access level**: *Read-only*, *Standard* or *Full access* (code execution, builds, tests, packages), and the **audit log** of every call;
- **Server**: the address, and **Port**, which changes the port for this project (stored per project, in your user preferences, not in the repository). Press **Apply** to use it: a running server restarts on the new port. **Start with the Editor** turns auto-start off;
- the **Connect** tab shows what each button writes and what to paste by hand;
- the **Activity** tab keeps the longer list, with timings, errors and a graph.

Two projects open at once are fine: the second one takes the next free port by itself and remembers it.

## Check it from a terminal

```bash
curl http://127.0.0.1:8090/health
```

```json
{"name":"ravenlink","version":"0.3.0","project":"MyGame","project_id":"1a2b3c4d","tools":46,"ignored_errors":0}
```

`project` tells you which Editor answered, which helps when several are open.

A full handshake, as any client would do it:

```bash
curl -s http://127.0.0.1:8090/mcp -H "Content-Type: application/json" -d '{"jsonrpc":"2.0","id":1,"method":"tools/call","params":{"name":"get_editor_state"}}'
```

## Connect your client

Press **Connect** on your client's card in the Server window, or follow [Clients](Clients.md). For Claude Code, this does it from a terminal:

```bash
claude mcp add --transport http unity http://127.0.0.1:8090/mcp
```

## First prompts

- *List the scene hierarchy.*
- *Add a directional light, a plane and a cube on top of it, then show me a screenshot.*
- *Find every object with a Rigidbody and set its mass to 2.*
- *The Console has errors: read them and fix the script.*
- *Make a Player prefab from the Player object and put it in Assets/Prefabs.*
- *Build a staircase of twenty platforms, in one batch.*

## When a call fails

The tool error says what was wrong and which tool gives the right value. If nothing answers at all, the Editor is probably recompiling or entering Play Mode: the server restarts and comes back on the same port. Ask the AI to call `get_editor_state` until `compiling` is false. See [Troubleshooting](Troubleshooting.md).

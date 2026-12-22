# Getting started

## Install

Package Manager → `+` → *Add package from git URL…*

```
https://github.com/Nekuzaky/ravenlink.git?path=/Packages/com.ravenlink.core
```

The URL has no version tag, so it follows the `main` branch: Package Manager offers new commits through **Update**. To freeze a release, add `#v0.2.0` (or any tag) to the end of the URL. Unity 2022.3 LTS or newer.

## The server starts by itself

When the Editor loads the project, RavenLink starts listening on `http://127.0.0.1:8090/mcp`. Open **Tools → RavenLink → Server**:

- the green dot and the port tell you it is running;
- **Port** changes the port for this project (stored per project, in your user preferences, not in the repository). Press Stop then Start to apply it;
- **Start with the Editor** turns auto-start off;
- **Access level**: *Read-only*, *Standard* or *Full access* (code execution, builds, tests, packages), and the **audit log** of every call;
- the **Connect a client** section has the commands to copy;
- **Recent calls** lists what your AI just did, with timings and errors.

Two projects open at once are fine: the second one takes the next free port by itself and remembers it.

## Check it from a terminal

```bash
curl http://127.0.0.1:8090/health
```

```json
{"name":"ravenlink","version":"0.2.0","tools":45}
```

A full handshake, as any client would do it:

```bash
curl -s http://127.0.0.1:8090/mcp -H "Content-Type: application/json" -d '{"jsonrpc":"2.0","id":1,"method":"tools/call","params":{"name":"get_editor_state"}}'
```

## Connect your client

Pick yours in [Clients](Clients.md). For Claude Code:

```bash
claude mcp add --transport http unity http://127.0.0.1:8090/mcp
```

## First prompts

- *List the scene hierarchy.*
- *Add a directional light, a plane and a cube on top of it, then show me a screenshot.*
- *Find every object with a Rigidbody and set its mass to 2.*
- *The Console has errors: read them and fix the script.*
- *Make a Player prefab from the Player object and put it in Assets/Prefabs.*

## When a call fails

The tool error says what was wrong and which tool gives the right value. If nothing answers at all, the Editor is probably recompiling or entering Play Mode: the server restarts and comes back on the same port. Ask the AI to call `get_editor_state` until `compiling` is false. See the [FAQ](FAQ.md).

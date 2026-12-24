# Clients

RavenLink speaks the Streamable HTTP transport of MCP on `POST /mcp`. Clients that only speak stdio use the bundled bridge.

**Tools → RavenLink → Server** has a card for each client. **Connect** writes that client's configuration for this project, and the **Connect** tab shows what to paste by hand instead.

| Client | What Connect does |
| --- | --- |
| Claude Code | Writes `.mcp.json` at the project root. |
| Claude Desktop | Builds a desktop extension with the bridge inside and opens it. |
| ChatGPT desktop and Codex | Adds the server to `config.toml` in your `.codex` folder, after asking. |
| Cursor | Writes `.cursor/mcp.json` in the project. |
| VS Code | Writes `.vscode/mcp.json` in the project. |

A JSON or TOML file that already exists keeps its other servers. If it has a `unity` server pointing somewhere else, the card says *Points to another address* and **Update** asks before changing it. A file RavenLink cannot edit safely, a JSON file with comments for example, is left alone and the snippet goes to your clipboard.

A card shows *Connected* when the client has made a request in the last ten minutes. That is the proof the link works.

The examples below use port 8090.

## One config per project

The address written for a client ends with `?project=` and a short id taken from the project. An Editor that has another project open refuses such a call and says which project it has, so the AI does not edit the wrong one. This happens when a second project takes a port, or when a config is copied from elsewhere. The id is part of the project settings, so a committed `.mcp.json` works for your teammates too. An address without `?project=` is not checked.

## Claude Code

Press **Connect**, start Claude Code in the project folder and approve the server when it asks. Commit the `.mcp.json` to share the setup with your team:

```json
{
  "mcpServers": {
    "unity": {
      "type": "http",
      "url": "http://127.0.0.1:8090/mcp?project=1a2b3c4d"
    }
  }
}
```

By hand instead, for yourself only:

```bash
claude mcp add --transport http unity http://127.0.0.1:8090/mcp
```

Run `/mcp` inside Claude Code to see the server and its tools.

## Claude Desktop

Claude Desktop starts MCP servers as local processes, so it goes through the stdio bridge in the package (`Bridge~/ravenlink-bridge.mjs`, Node 18 or newer, no dependencies).

Press **Connect**: RavenLink builds `Library/RavenLink/ravenlink-unity.mcpb`, an extension holding the bridge and this project's address, and opens it. Confirm the install in Claude Desktop. If nothing opens, double-click the file. Each project installs its own extension. Press **Connect** again after changing the port.

By hand instead, add this to `claude_desktop_config.json` with the real path from the **Connect** tab. That path changes when the package updates, which the extension avoids.

```json
{
  "mcpServers": {
    "unity": {
      "command": "node",
      "args": ["C:/Users/you/MyProject/Library/PackageCache/com.ravenlink.core@abc123/Bridge~/ravenlink-bridge.mjs"],
      "env": { "RAVENLINK_URL": "http://127.0.0.1:8090/mcp" }
    }
  }
}
```

The bridge waits and retries while Unity recompiles, and answers with a readable error if Unity is not running. `RAVENLINK_TOKEN`, `RAVENLINK_RETRIES` and `RAVENLINK_RETRY_DELAY_MS` are optional.

## ChatGPT desktop and Codex

Both read `config.toml` in `~/.codex` (or `$CODEX_HOME`), and it applies to every project. **Connect** asks first, adds the server and keeps the previous file as `config.toml.ravenlink.bak`. Restart the app afterwards.

```toml
[mcp_servers.unity]
url = "http://127.0.0.1:8090/mcp?project=1a2b3c4d"
```

There is one `unity` entry in that file, so connecting another Unity project replaces it, after asking. To keep several, add them by hand under other names.

## Cursor

**Connect** writes `.cursor/mcp.json`:

```json
{ "mcpServers": { "unity": { "url": "http://127.0.0.1:8090/mcp?project=1a2b3c4d" } } }
```

## VS Code

**Connect** writes `.vscode/mcp.json`:

```json
{ "servers": { "unity": { "type": "http", "url": "http://127.0.0.1:8090/mcp?project=1a2b3c4d" } } }
```

## ChatGPT in the browser

ChatGPT on the web runs in the cloud, so it cannot reach `127.0.0.1`. It needs a public HTTPS address that forwards to your Editor, and RavenLink refuses forwarded requests that do not carry the token.

1. Open a tunnel to the port. With Cloudflare's quick tunnels:

   ```bash
   cloudflared tunnel --url http://127.0.0.1:8090
   ```

   It prints an address like `https://example-words.trycloudflare.com`. Any tunnel that forwards HTTPS to a local port works (ngrok, Tailscale Funnel).

2. Copy the token from **Tools → RavenLink → Server → Connect** (the eye shows it, the button next to it copies it).

3. In ChatGPT, add a custom MCP connector (it lives behind Developer mode, and the menu names change between releases) with the URL

   ```
   https://example-words.trycloudflare.com/mcp?token=YOUR_TOKEN
   ```

   and no other authentication.

The token is in the URL, so the tunnel provider and ChatGPT can see it: treat the URL like a password, set the Access level to **Read-only** if the AI only needs to look (and never leave **Full access** on behind a tunnel), make a new token when you are done (the circular arrow next to it), and close the tunnel. While a tunnel is open, whoever has the URL can edit your project; see [Security](Security.md).

## Any other client

Point it at `http://127.0.0.1:8090/mcp` (Streamable HTTP), or run the bridge as a stdio command. Send `Authorization: Bearer TOKEN` or `?token=TOKEN` when the request does not come from `localhost`.

# Clients

MCP Unity speaks the Streamable HTTP transport of MCP on `POST /mcp`. Clients that only speak stdio use the bundled bridge.

The commands below use port 8090. **Tools → MCP Unity → Server** shows them with your port and the right path to the bridge.

## Claude Code

```bash
claude mcp add --transport http unity http://127.0.0.1:8090/mcp
```

To share the setup with your team, commit a `.mcp.json` at the project root (the window's **Write .mcp.json** button creates it):

```json
{
  "mcpServers": {
    "unity": {
      "type": "http",
      "url": "http://127.0.0.1:8090/mcp"
    }
  }
}
```

Run `/mcp` inside Claude Code to see the server and its tools.

## Claude Desktop

Claude Desktop starts MCP servers as local processes, so it uses the stdio bridge in the package (`Bridge~/mcp-unity-bridge.mjs`, Node 18 or newer, no dependencies). Add this to `claude_desktop_config.json` with the real path from the Server window:

```json
{
  "mcpServers": {
    "unity": {
      "command": "node",
      "args": ["C:/Users/you/MyProject/Library/PackageCache/com.mcpunity.core@abc123/Bridge~/mcp-unity-bridge.mjs"],
      "env": { "MCP_UNITY_URL": "http://127.0.0.1:8090/mcp" }
    }
  }
}
```

The bridge waits and retries while Unity recompiles, and answers with a readable error if Unity is not running. `MCP_UNITY_TOKEN`, `MCP_UNITY_RETRIES` and `MCP_UNITY_RETRY_DELAY_MS` are optional.

## Cursor

`.cursor/mcp.json`:

```json
{ "mcpServers": { "unity": { "url": "http://127.0.0.1:8090/mcp" } } }
```

## VS Code

`.vscode/mcp.json`:

```json
{ "servers": { "unity": { "type": "http", "url": "http://127.0.0.1:8090/mcp" } } }
```

## ChatGPT

ChatGPT runs in the cloud, so it cannot reach `127.0.0.1`. It needs a public HTTPS address that forwards to your Editor, and MCP Unity refuses forwarded requests that do not carry the token.

1. Open a tunnel to the port. With Cloudflare's quick tunnels:

   ```bash
   cloudflared tunnel --url http://127.0.0.1:8090
   ```

   It prints an address like `https://example-words.trycloudflare.com`. Any tunnel that forwards HTTPS to a local port works (ngrok, Tailscale Funnel).

2. Copy the token from **Tools → MCP Unity → Server** (Show, Copy).

3. In ChatGPT, add a custom MCP connector (it lives behind Developer mode, and the menu names change between releases) with the URL

   ```
   https://example-words.trycloudflare.com/mcp?token=YOUR_TOKEN
   ```

   and no other authentication.

The token is in the URL, so the tunnel provider and ChatGPT can see it: treat the URL like a password, set the Access level to **Read-only** if the AI only needs to look (and never leave **Full access** on behind a tunnel), press **New** next to the token when you are done, and close the tunnel. While a tunnel is open, whoever has the URL can edit your project; see [Security](Security.md).

## Any other client

Point it at `http://127.0.0.1:8090/mcp` (Streamable HTTP), or run the bridge as a stdio command. Send `Authorization: Bearer TOKEN` or `?token=TOKEN` when the request does not come from `localhost`.

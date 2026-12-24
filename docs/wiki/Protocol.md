# Protocol

What the server speaks, for anyone writing a client or looking into a connection problem. To set up a client, see [Clients](Clients.md).

## Address

```
http://127.0.0.1:8090/mcp
```

The server listens on `127.0.0.1` and `::1`. `/` answers like `/mcp`. The port is set per project; if it is taken, the next free one among twenty is used.

| Query | Effect |
| --- | --- |
| `?project=1a2b3c4d` | The Editor refuses the request with 409 if it has another project open. |
| `?token=TOKEN` | Needed for a request that does not come from this machine. `Authorization: Bearer TOKEN` works too. |

## HTTP

It is the Streamable HTTP transport of the [Model Context Protocol](https://modelcontextprotocol.io), answering with plain JSON: there is no event stream.

| Request | Answer |
| --- | --- |
| `POST /mcp` | A JSON-RPC reply, or 202 with no body for a notification. |
| `DELETE /mcp` | 200. |
| `GET /health` | Name, version, project, project id, number of tools and number of ignored errors. |

A `POST` needs `Content-Type: application/json` and a `Content-Length`. Connections are kept alive for up to 1000 requests and closed after 30 idle seconds.

| Status | When |
| --- | --- |
| 400 | The request line could not be read. |
| 401 | A forwarded or remote request without the right token. |
| 403 | An `Origin` header from a web page. |
| 404 | A path other than `/mcp`, `/` or `/health`. |
| 405 | Another method, `GET /mcp` included. |
| 409 | `?project=` names another project. |
| 411 | A chunked body. |
| 413 | A missing, invalid or larger than 8 MB `Content-Length`. |
| 415 | Another content type. |

The reply to `initialize` carries an `Mcp-Session-Id` header. It only tells the server which client is talking, so that its card can say *Connected*; a client that does not send it back still works.

## Methods

| Method | |
| --- | --- |
| `initialize` | Protocol versions `2025-06-18`, `2025-03-26` and `2024-11-05`. The reply includes instructions for the AI. |
| `ping` | |
| `tools/list` | Each tool with its JSON Schema and the hints `readOnlyHint`, `destructiveHint` and `openWorldHint`. |
| `tools/call` | |
| `resources/list`, `resources/templates/list`, `prompts/list` | Empty lists. |

A JSON-RPC array is accepted and answered with an array. To make changes that succeed or fail together, use [`run_batch`](Batches.md).

## Errors

A tool that fails is a normal result with `isError: true` and a sentence saying what was wrong, so the AI can read it and correct itself. JSON-RPC errors are only for the protocol:

| Code | When |
| --- | --- |
| -32700 | The body is not JSON. |
| -32600 | It is not a request object. |
| -32601 | Unknown method. |
| -32602 | Unknown tool. |
| -32603 | Internal error. |
| -32001 | Another project (with HTTP 409). |

```bash
curl -s http://127.0.0.1:8090/mcp -H "Content-Type: application/json" -d '{"jsonrpc":"2.0","id":1,"method":"tools/call","params":{"name":"get_editor_state"}}'
```

## Threads and time limits

Requests are read off the Editor's main thread. Tools run on it, one after the other. A call that has not started after 60 seconds is refused and nothing is changed; one still running after 60 seconds is reported as such, and may finish.

## The stdio bridge

For a client that only starts local processes, `Bridge~/ravenlink-bridge.mjs` in the package relays stdio to the server. It needs Node 18 or newer and nothing else.

| Variable | Default |
| --- | --- |
| `RAVENLINK_URL` | `http://127.0.0.1:8090/mcp` |
| `RAVENLINK_TOKEN` | none |
| `RAVENLINK_RETRIES` | 20 |
| `RAVENLINK_RETRY_DELAY_MS` | 1500 |

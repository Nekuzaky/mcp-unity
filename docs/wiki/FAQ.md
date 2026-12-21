# FAQ

## Do I need Node or Python?

No. The server is C# in the Editor. Only the optional stdio bridge for Claude Desktop needs Node 18 or newer.

## Why did my AI lose the connection?

The server stops before Unity reloads scripts and starts again afterwards on the same port. That happens when a script changes (including one the AI just wrote with `write_text_asset`), and when you enter Play Mode unless *Enter Play Mode Options* disables the domain reload. Clients retry on their own; the bridge waits up to 30 seconds. Ask the AI to call `get_editor_state` until `compiling` is false.

## Does it work in Play Mode?

Yes. Tools run on the main thread and edit the running scene. Those changes vanish when Play Mode ends, like any Play Mode edit. `play_mode` starts and stops it, and returns before Unity finishes the transition.

## Calls are slow when Unity is in the background

Unity throttles an Editor that does not have focus. Set **Edit → Preferences → General → Interaction Mode** to *No Throttling* if you work with the AI in another window.

## Two Unity projects are open at once

The second one finds port 8090 taken, listens on the next free port instead (8091, 8092…) and remembers it. A line in the Console says which, and **Connect** shows the matching URL. Each project then keeps its own port, so add one MCP server per project in your client, for example `unity-shooter` and `unity-menus`.

## "No free port" warning

Twenty ports in a row are in use. Pick another range in **Tools → MCP Unity → Server**, press Apply, then Start.

## Can two projects share a port?

No. Give each project its own port; it is stored per project.

## Does the AI see my console errors?

`get_console_logs` returns what the Console received since the last script reload, filtered by level or text. The buffer keeps the latest 500 messages and is emptied by `clear_console`.

## Can I stop the AI from running code?

Yes, that is the default. The **Standard** access level refuses `execute_csharp`, `build_player`, `run_tests` and package changes; only **Full access** allows them, after a confirmation. **Read-only** refuses every write. Everything the AI did, allowed or refused, is in the audit log.

## Does it ship in my game build?

No. The package is Editor-only: its assembly is excluded from every player build.

## Can it change a scene I did not open?

It works on the scenes that are open. `open_scene` refuses to replace a scene with unsaved changes unless you pass `discard_changes`. Saving is explicit through `save_scene`, so you decide what to keep.

## Which Unity versions?

2022.3 LTS and newer, including Unity 6. The test suite runs on every Editor the CI matrix lists; the maintainers develop on the latest 6000.x.

## An object has the same name as another one

Paths pick the first match. Every result includes an `id` (a Unity `GlobalObjectId`) that always points at the same object: pass it as `target` instead of the path.

## How do I see what the AI did?

**Tools → MCP Unity → Server → Recent calls** lists every call with its duration and error. Every change is also an Undo step (*Edit → Undo History*), and version control shows the rest.

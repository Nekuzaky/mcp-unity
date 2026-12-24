# FAQ

## I had MCP Unity installed

RavenLink is its new name, and it is installed as a new package: see [Coming from MCP Unity](Getting-Started.md#coming-from-mcp-unity).

## Do I need Node or Python?

No. The server is C# in the Editor. Only the optional stdio bridge for Claude Desktop needs Node 18 or newer.

## Why did my AI lose the connection?

The server stops before Unity reloads scripts and starts again afterwards on the same port. That happens when a script changes (including one the AI just wrote with `write_text_asset`), and when you enter Play Mode unless *Enter Play Mode Options* disables the domain reload. Clients retry on their own; the bridge waits up to 30 seconds. Ask the AI to call `get_editor_state` until `compiling` is false.

## Does it work in Play Mode?

Yes. Tools run on the main thread and edit the running scene. Those changes vanish when Play Mode ends, like any Play Mode edit. Each scene change made then comes back with a note that it will be lost, and in [review mode](Review.md) the write tools are refused until you stop. `play_mode` starts and stops it, and returns before Unity finishes the transition.

## Can the AI make many changes at once?

Yes, with [`run_batch`](Batches.md): up to 100 tool calls in one request, one `Ctrl+Z`, and everything is undone if one step fails. The server suggests it to the AI, and you can ask for it: *"do it in one batch"*.

## Is there a light theme?

The window and the overlay are black and white and follow the Editor theme, set in **Edit → Preferences → General → Editor Theme**. What is drawn in the Scene view is white with a black rim in both.

## Calls are slow when Unity is in the background

Unity throttles an Editor that does not have focus. Set **Edit → Preferences → General → Interaction Mode** to *No Throttling* if you work with the AI in another window.

## Two Unity projects are open at once

The second one finds port 8090 taken, listens on the next free port instead (8091, 8092…) and remembers it. A line in the Console says which. Press **Connect** in that project: Claude Code, Cursor, VS Code and Claude Desktop get a config of their own for it. In a config shared by every project, such as `config.toml`, add one server per project under different names, for example `unity-shooter` and `unity-menus`.

## "This config belongs to another Unity project"

The Editor answering on that port has another project open. Open the project the config was written for, or press **Connect** in the RavenLink window of this one.

## "No free port" warning

Twenty ports in a row are in use. Pick another range in **Tools → RavenLink → Server**, press Apply, then Start.

## Can two projects share a port?

No. Give each project its own port; it is stored per project.

## Does the AI see my console errors?

`get_console_logs` returns what the Console received since the last script reload, script compile errors included, filtered by level or text. The buffer keeps the latest 500 messages and is emptied by `clear_console`.

## Why was a call refused?

The message says why. The usual reasons:

- the access level does not allow the tool;
- [review mode](Review.md) is on and the tool cannot be undone;
- an argument is misspelled: an unknown argument is refused, not ignored;
- a file already exists and `overwrite: true` was not passed;
- a name matches several objects.

## Can I stop the AI from running code?

Yes, that is the default. The **Standard** access level refuses `execute_csharp`, `build_player`, `run_tests` and package changes; only **Full access** allows them, after a confirmation. **Read-only** refuses every write. Everything the AI did, allowed or refused, is in the audit log.

## Does it ship in my game build?

No. The package is Editor-only: its assembly is excluded from every player build.

## Can it change a scene I did not open?

It works on the scenes that are open. `open_scene` refuses to replace a scene with unsaved changes unless you pass `discard_changes`. Saving is explicit through `save_scene`, so you decide what to keep.

## Which Unity versions?

2022.3 LTS and newer, including Unity 6. The tests pass on Unity 6000.0 and 6000.7. 2022.3 is the declared minimum and has not been run yet.

## An object has the same name as another one

A name or path that matches several objects is refused, and the message lists each one with its indexed path (`Enemies/Goblin[1]`) and its `id`. Pass either as `target`. The `id` is a Unity `GlobalObjectId`; in a scene that was never saved it is temporary (`Session-…`) and lasts until scripts reload.

## How do I see what the AI did?

**Tools → RavenLink → Server → Activity** lists the latest calls with their duration and error, and the [audit log](Security.md) keeps them all. Scene edits are also Undo steps (*Edit → Undo History*), and version control shows the rest. To decide before keeping them, turn on [Review AI changes](Review.md).

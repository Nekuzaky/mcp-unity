# The window

**Tools → RavenLink → Server** opens the RavenLink window. It updates only what changed. The same menu starts and stops the server and opens this documentation.

The interface is black and white and follows the Editor's light or dark theme.

<p align="center">
  <img src="../images/window-tabs.png" alt="Three views of the window: the Tools tab, the Activity tab, and the Dashboard with the light theme" width="100%">
</p>

State is shown by shape, not by colour:

| You see | It means |
| --- | --- |
| Filled dot, solid line | the server is running |
| Hollow dot, dashed line | the server is stopped |
| White on black turned into black on white | something to look at: an error, a warning, the selected level |
| Hollow packet or bar | a call that failed |

## Header

The project and its Unity version, then the state of the server: *Running* with its port, *Compiling* or *Stopped*, and a button to stop or start it.

## Dashboard

<p align="center">
  <img src="../images/server-window.png" width="420" alt="The Dashboard: the link between the AI and Unity, review, client cards, last calls, Scene view switches and access level">
</p>

From top to bottom:

- **The link.** A line from your AI to Unity, named after the client that spoke last. A dot travels along it on each call. Under it: the running tool, or the last call.
- **Review AI changes.** The switch, and when changes wait, their list with **Accept** and **Reject**. See [Reviewing changes](Review.md).
- **Clients.** One card per client with **Connect**. A card says *Connected* when that client has made a request in the last ten minutes. See [Clients](Clients.md).
- **Activity.** The last five calls. A click on a line selects the object the call touched and frames it in the Scene view.
- **In the Scene view.** The three switches of [Watching the AI](Watching-the-AI.md).
- **Access level.** *Read-only*, *Standard* or *Full access*, and the audit log. Full access asks for a confirmation. See [Security](Security.md).
- **Server.** The address, the port (**Apply** restarts a running server on it) and **Start with the Editor**.

When the server cannot start, a card at the top says why.

## Connect

One card per client, with what **Connect** writes and what to paste by hand, then **ChatGPT in the browser**: the tunnel command, the field for the address it prints, the token (show, copy, renew) and the URL to add in ChatGPT.

## Tools

Every tool, grouped by area, with its description and arguments on click. Search by name or description, or filter: *Read*, *Write*, *Destructive*, *Full*. A lock marks the tools the current access level refuses. Tools of your own appear under *Project*.

## Graphics

| Card | What it tells you |
| --- | --- |
| **Frame** | Editor frame time, FPS, allocated memory and a live graph with 60 and 30 FPS guides. |
| **Render stats** | Draw calls, set-pass calls, shadow casters, triangles, vertices, texture memory. Counted by Unity for the last frame the Game view drew, so keep the Game view open or enter Play Mode. |
| **GPU and graphics API** | GPU, video memory, API and version, shader level, maximum texture size, compute shaders, ray tracing. |
| **Pipeline and quality** | Render pipeline, quality level, color space, anti-aliasing, shadows, VSync, Game view size. |
| **Memory** | Unity allocated, Mono heap and graphics driver memory as bars. |
| **System** | CPU, cores, RAM, operating system. |

The AI can read the same data with `get_stats`, and add `include_scene: true` to count renderers, lights by type, colliders, rigidbodies, particle systems, canvases and mesh triangles in the open scenes. That is the quickest way for it to judge what a level costs.

## Activity

Requests, tool calls, errors and average time, a graph of calls per five seconds, and the last 60 calls with their time and error message. **Errors only** filters the list, **Audit log** shows the file, **Clear** empties the list but not the file.

## Scene view overlay

The Scene view has a **RavenLink** overlay (open the overlay menu in the Scene view if it is hidden). It shows the server and its port, the access level, what the AI is doing or when its last call was, and how many changes wait for review, with the same switches as the Dashboard. It is the only feedback you need with the window closed.

When a client connects, the Console also logs its name once.

# Watching the AI

Optional views show what the AI is doing in your project. They work with every client. The Server window and the overlay redraw only when something changes.

## In the Scene view

Whatever the AI touches lights up for a few seconds. The colour says what happened:

| Colour | Action |
| --- | --- |
| Green | a new object or component |
| Blue | moved, renamed or reparented |
| Gold | properties changed |
| Red | deleted: a ghost box shrinks where the object was |

Each mark is a glowing box with corner brackets and a label such as `~ set_transform  Core`. Only the five most recent marks keep their label.

**Cinematic effects** (on by default) add a scan sweeping each new mark, a trail linking the objects in the order the AI worked on them, a cursor that glides to the latest one, and a banner at the top of the view with the running tool and the last calls.

**Show the AI at work** switches everything off. **Follow with the camera** makes the Scene view frame each object the AI changes; it is off by default. All three are in the overlay and on the Dashboard.

## The Server window

At the top of the Dashboard, a line links your AI to Unity: it names the client that spoke last, and a dot travels along it on each call, in the colour of the action. Below, the **Activity** card lists the last calls. A click on a line selects the object the call touched and frames it in the Scene view.

The **Activity** tab adds the totals, a graph of calls per five seconds, the errors with their message, an errors-only filter and the audit log.

## The status overlay

The Scene view has a **RavenLink** overlay (open the overlay menu in the Scene view if it is hidden). It shows:

- the logo, whether the server is running and its port;
- the access level: Read-only, Standard or Full access;
- what the AI is doing now (`AI working: create_gameobject`), or when its last call was;
- switches for **Show the AI at work**, **Cinematic effects** and **Follow with the camera**;
- the **Review AI changes** switch, and how many changes are waiting.

It is the only feedback you need with the Server window closed. When a client connects, the Console also logs its name once.

## The Graphics tab

**Tools → RavenLink → Server → Graphics** shows:

| Card | What it tells you |
| --- | --- |
| **Frame** | Editor frame time, FPS, allocated memory and a live graph with 60 and 30 FPS guides. |
| **Render stats** | Draw calls, set-pass calls, shadow casters, triangles, vertices, texture memory. Counted by Unity for the last frame the Game view drew, so keep the Game view open or enter Play Mode. |
| **GPU and graphics API** | GPU, video memory, API and version, shader level, maximum texture size, compute shaders, ray tracing. |
| **Pipeline and quality** | Render pipeline, quality level, color space, anti-aliasing, shadows, VSync, Game view size. |
| **Memory** | Unity allocated, Mono heap and graphics driver memory as bars. |
| **System** | CPU, cores, RAM, operating system. |

The AI can read the same data with `get_stats`, and add `include_scene: true` to count renderers, lights by type, colliders, rigidbodies, particle systems, canvases and mesh triangles in the open scenes. That is the quickest way for it to judge what a level costs.

## What it does not show

It only shows what happened. To decide before keeping a change, turn on [Review AI changes](Review.md).

The Scene highlight only covers objects the tools change through the normal paths. Code run with `execute_csharp` can change anything and is shown only as `AI working: execute_csharp`. Every call is in the [audit log](Security.md) either way.

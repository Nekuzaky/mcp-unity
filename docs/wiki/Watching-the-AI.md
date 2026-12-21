# Watching the AI

Three optional views show what the AI is doing in your project. They work with every client, and they cost nothing while nothing happens.

## In the Scene view

Whatever the AI creates or changes is framed for a few seconds: a blue wire box with corner brackets and a label such as `AI  set_transform`. Fresh changes pulse once, then fade. It helps a lot when the AI builds or rearranges a level: you see where it works, without reading the tool calls.

Switch it on or off with **Show the AI at work** in the Dashboard or in the overlay. **Follow with the camera** makes the Scene view frame each object the AI changes, so you can sit back and watch. It is off by default.

## The status overlay

The Scene view has an **MCP Unity** overlay (open the overlay menu in the Scene view if it is hidden). It shows:

- the logo, whether the server is running and its port;
- the access level: Read-only, Standard or Full access;
- what the AI is doing now (`AI working: create_gameobject`), or when its last call was;
- the two toggles above.

It is the only feedback you need with the Server window closed. When a client connects, the Console also logs its name once.

## The Graphics tab

**Tools → MCP Unity → Server → Graphics** shows:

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

The Scene highlight only covers objects the tools change through the normal paths. Code run with `execute_csharp` can change anything and is shown only as `AI working: execute_csharp`. Every call is in the [audit log](Security.md) either way.

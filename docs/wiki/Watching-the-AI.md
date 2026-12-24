# Watching the AI

The Scene view can show what the AI is doing in your project. It works with every client.

<p align="center">
  <img src="../images/scene-at-work.png" alt="The Scene view while the AI builds: a box and a label on each object it touched, a line joining them in order and a banner with its last calls" width="100%">
</p>

## What lights up

Whatever the AI touches gets a box for a few seconds, drawn in white with a black rim so it reads on any scene. The label says what happened and which tool did it:

| Mark | What happened |
| --- | --- |
| `+` | a new object or component |
| `~` | moved, renamed or reparented |
| `=` | properties changed |
| `x`, black on white, dashed box | deleted: the box shrinks where the object was |
| `#` | a [batch](Batches.md), in the banner |
| `·` | anything else, in the banner |

Only the five most recent marks keep their label. The steps of a batch light up one by one, like separate calls.

**Cinematic effects** (on by default) add a scan sweeping each new mark, a trail linking the objects in the order the AI worked on them, a cursor that glides to the latest one, and a banner at the top of the view with the running tool and the last calls.

## The switches

| Switch | Effect |
| --- | --- |
| **Show the AI at work** | All of the above. On by default. |
| **Cinematic effects** | Scan, trail, cursor and banner. On by default. |
| **Follow with the camera** | The Scene view frames each object the AI changes. Off by default. |

All three are in the Scene view overlay and on the [Dashboard](Window.md#dashboard).

## What it does not show

It only shows what happened. To decide before keeping a change, turn on [Review AI changes](Review.md).

The highlight only covers objects the tools change through the normal paths. Code run with `execute_csharp` can change anything and is shown only as `AI working: execute_csharp`. Every call is in the [audit log](Security.md) either way.

The [window](Window.md) lists the same calls with their duration and error.

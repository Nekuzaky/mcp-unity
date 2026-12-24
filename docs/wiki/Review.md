# Reviewing the AI's changes

Turn on **Review AI changes**, in the Scene view overlay or on the Dashboard. From then on, what the AI does to your scenes waits for you to accept or reject it. It is off by default.

## What you see

<p align="center">
  <img src="../images/scene-review.png" alt="Three changes waiting: a moved platform with a dashed outline where it was, a deleted one as a dark ghost, a new object, and the panel with Reject and Accept" width="100%">
</p>

| In the Scene view | Meaning |
| --- | --- |
| `+ new`: box and white ghost | a new object |
| `~ moved`: dashed box where it was, dashed line to the box where it is now | moved |
| `= changed`: box | changed: properties, components, name or parent |
| `x deleted`, black on white: dark ghost and dashed box | deleted |

A panel at the bottom of the view counts the changes and holds the two buttons. The Dashboard lists them too.

## Accept and Reject

- **Accept** keeps everything. Save as usual.
- **Reject** puts the scene back with Unity's Undo. It undoes **everything done in the Editor since the AI's first pending change, including your own edits**, and it cannot be redone. Unity asks you to confirm.

The changes are really in the scene while they wait, so you can press **Play** and try them first. Stop Play Mode to decide.

A [batch](Batches.md) is listed change by change, like the same calls made one by one.

The list follows the scene: **Ctrl+Z** takes a change off it and **Ctrl+Y** puts it back. An object that is exactly as it was before the AI touched it is not listed. If a group made by the AI is deleted with something of yours inside, your object is listed as deleted.

The AI cannot accept or reject. `get_editor_state` tells it how many changes are waiting and what you decided last.

## What is refused while reviewing

Only changes that Unity can undo can be reviewed. The tools marked *reviewable* in the [tool reference](Tool-Reference.md) work as usual. The others that write are refused, with a message that says why:

- writing, moving or deleting files and assets, and editing materials, prefabs or ScriptableObjects;
- saving, opening or creating scenes;
- `play_mode`, `undo` and `execute_menu_item`;
- C# execution, builds, tests and package changes.

The AI's write tools are also refused during Play Mode, since those changes would be discarded anyway.

## Limits

- If you save the scene while changes are waiting, they are written to the file. After a **Reject**, save again.
- Closing the scene that holds the changes, or replacing it with **New Scene** or **Open Scene**, ends the review: they can no longer be rejected. Closing another open scene does not.
- Quitting the Editor forgets the list. The changes stay in the scene as unsaved changes.
- The list and the ghosts survive script reloads and Play Mode.

## Your own tools

A tool of yours works in review mode if it is marked `Undoable = true` and really records its changes with Unity's Undo. See [Extending](Extending.md#reviewable-tools).

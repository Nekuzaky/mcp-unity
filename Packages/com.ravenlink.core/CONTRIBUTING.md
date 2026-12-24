# Contributing

Thanks for taking the time to improve RavenLink. The bar for this package is "a tool you would let loose on a studio project": a tool must do what its description says, say clearly when it cannot, and never lose work.

## Ground rules

- **Pick the right access level.** A tool that only reads is `ReadOnly = true`. A tool that runs code, builds, or changes the machine beyond the scene is `Elevated = true`, so it needs Full access. Everything else is Standard.
- **Writes are undoable.** A tool that changes the project is not marked `ReadOnly`, registers its change with `Undo`, and marks the scene dirty instead of saving it. Deleting an asset goes to the trash, never to a hard delete.
- **Errors are for the AI to read.** Throw `McpToolException` with a message that says what was wrong and which tool gives the right value (for example "Use get_hierarchy to get a valid path"). Do not let a raw exception reach the client.
- **Defer with `NextUpdate.Run`, not `EditorApplication.delayCall`.** `delayCall` is not run reliably when the Editor is idle or in the background; `NextUpdate.Run` queues the action on the next editor update and records any error.
- **Nothing blocks the Editor.** Tool bodies run on the main thread: keep them short, never wait on I/O or on the network, and cap the size of what you return.
- **Version-stable APIs only.** The package supports Unity 2022.3 to the latest 6000.x. Avoid `InstanceID`, which is being replaced by `EntityId`: address objects by hierarchy path or `GlobalObjectId`.
- **Warning-free.** The package must compile clean on every supported Unity, with no `CS` and no analyzer (`UAC`, `UAL`...) warning.
- **No comments.** The C# carries no comments (`//`, `///` or `/* */`), in the package and its tests. Document behavior in `docs/wiki`, and regenerate [Tool Reference](../../docs/wiki/Tool-Reference.md) with `python docs/brand/gen_tool_reference.py` after changing a tool (update the expected number of tools there when you add one).
- **Tests first.** Every bug fix lands with a test that fails before the fix.

## The ten rules

The package follows Gerard Holzmann's *Power of Ten* rules for safety-critical code, adapted to an Editor tool in C#. `python docs/brand/check_rules.py` measures them and runs in CI; a pull request that breaks one fails.

| # | Rule | In this package |
| --- | --- | --- |
| 1 | No recursion | Tree and document walks use an explicit stack: the JSON reader and writer, scene and hierarchy walks, property writes, result description, folder creation. The checker finds direct and mutual recursion. |
| 2 | Every loop has a fixed upper bound | Depth, item, step, byte and object limits are named constants. Loops that read input stop on a limit or a timeout, never on `while (true)`. The accept loop runs while the server runs. |
| 3 | No dynamic allocation after startup | Not applicable to an Editor tool in C#. Hot paths still avoid needless garbage. |
| 4 | Functions of at most 60 lines | Checked. Split a long `Draw...` or `Build...` method into cards or builders. |
| 5 | At least two checks per function | Every function over 12 lines in `Core`, `Tools` and `TestRunner` carries at least two of: `Debug.Assert` on an argument or an invariant, a validation, a `throw`. The average is above two. |
| 6 | Smallest possible scope | Locals over fields, `private` over `public`, `const` over `static`. |
| 7 | Check every result, never swallow an error | No empty `catch`. An error is handled, thrown, or recorded with `McpLog.Expected` (normal noise such as a closed socket) or `McpLog.Warn` (something to know about). The count and the last issue show in `get_editor_state`. |
| 8 | Limited preprocessor | `#if` only for differences between Unity versions. |
| 9 | Restricted pointer use | Not applicable. |
| 10 | All warnings on, static analysis clean | Zero compiler and Unity analyzer warnings, of any code, on every supported Unity. Check the Console and the Editor log for `warning` lines that name the package, not only `CS`. |

## Workflow

1. Fork and branch from `main` (`feature/<topic>` or `fix/<topic>`).
2. Make your change inside `Packages/com.ravenlink.core`.
3. Run the full suite (Window → General → Test Runner → Edit Mode).
4. Update `CHANGELOG.md` under `Unreleased`.
5. Open a pull request with a short description of the behavior change and the tests covering it.

## Continuous integration

`.github/workflows/tests.yml` checks that every package file has a `.meta` (git installs are read-only, so Unity ignores a file without one), that no file is a Git LFS pointer, that the Node bridge parses, and runs the Edit Mode suite in package mode on Unity 2022.3, 6000.0, 6000.3 and 6000.5 using GameCI. The Unity job needs three repository secrets (**Settings → Secrets and variables → Actions**):

| Secret | Value |
| --- | --- |
| `UNITY_LICENSE` | Contents of your `Unity_lic.ulf` file (Personal licenses work) |
| `UNITY_EMAIL` | Your Unity account email |
| `UNITY_PASSWORD` | Your Unity account password |

See [GameCI activation](https://game.ci/docs/github/activation). Without these secrets the workflow skips the Unity steps and reports a notice instead of failing.

## Reporting bugs

Open an issue with: Unity version, package version, the client you use, what you asked and the tool call that went wrong (the **Activity** tab of **Tools → RavenLink → Server** shows it). A way around the token or read-only checks is a security issue: report it privately, see [SECURITY.md](../../SECURITY.md).

## Release process (maintainers)

1. Move `Unreleased` in `CHANGELOG.md` under the new version and date.
2. Set `version` in `package.json` and `McpInfo.Version` to the same number (a test checks they match).
3. Tag `vX.Y.Z` on `main` and push the tag (the install URLs carry no tag, so they follow `main`; the tag is for people who pin).

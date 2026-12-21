# Contributing

Thanks for taking the time to improve MCP Unity. The bar for this package is "a tool you would let loose on a studio project": a tool must do what its description says, say clearly when it cannot, and never lose work.

## Ground rules

- **Pick the right access level.** A tool that only reads is `ReadOnly = true`. A tool that runs code, builds, or changes the machine beyond the scene is `Elevated = true`, so it needs Full access. Everything else is Standard.
- **Writes are undoable.** A tool that changes the project is not marked `ReadOnly`, registers its change with `Undo`, and marks the scene dirty instead of saving it. Deleting an asset goes to the trash, never to a hard delete.
- **Errors are for the AI to read.** Throw `McpToolException` with a message that says what was wrong and which tool gives the right value (for example "Use get_hierarchy to get a valid path"). Do not let a raw exception reach the client.
- **Nothing blocks the Editor.** Tool bodies run on the main thread: keep them short, never wait on I/O or on the network, and cap the size of what you return.
- **Version-stable APIs only.** The package supports Unity 2022.3 to the latest 6000.x. Avoid `InstanceID`, which is being replaced by `EntityId`: address objects by hierarchy path or `GlobalObjectId`.
- **Warning-free.** The package must compile clean on every supported Unity.
- **No comments.** The C# carries no comments (`//`, `///` or `/* */`), in the package and its tests. Document behavior in `docs/wiki`, and regenerate [Tool Reference](../../docs/wiki/Tool-Reference.md) with `python docs/brand/gen_tool_reference.py` after changing a tool.
- **Tests first.** Every bug fix lands with a test that fails before the fix.

## Workflow

1. Fork and branch from `main` (`feature/<topic>` or `fix/<topic>`).
2. Make your change inside `Packages/com.mcpunity.core`.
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

Open an issue with: Unity version, package version, the client you use, what you asked and the tool call that went wrong (the **Recent calls** list in **Tools → MCP Unity → Server** shows it). A way around the token or read-only checks is a security issue: report it privately, see [SECURITY.md](../../SECURITY.md).

## Release process (maintainers)

1. Move `Unreleased` in `CHANGELOG.md` under the new version and date.
2. Set `version` in `package.json` and `McpInfo.Version` to the same number (a test checks they match).
3. Tag `vX.Y.Z` on `main` and push the tag (the install URLs carry no tag, so they follow `main`; the tag is for people who pin).

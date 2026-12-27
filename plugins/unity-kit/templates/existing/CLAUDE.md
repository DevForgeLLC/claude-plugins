# __REPO_NAME__

<!-- unity-kit -->
## How we build (unity-kit, existing project)
This project keeps its own conventions. They're documented in `docs/wiki/system/conventions.md` and `CODING_STANDARDS.md` (written by `/unity-kit:evaluate`).

### Commands
- `unity-kit compile`: compiles the project and prints errors, in batchmode or, if the editor is open, in the open editor. In Play Mode it can't check; ask the user to stop playing.
- Unity MCP (`unity-editor-mcp`), if connected: use it to work in the open Editor (Console, scenes, prefabs, Play Mode, screenshots). `unity command` does the same from the shell. Set up or repair it with `/unity-kit:start`.
- `unity-kit test`: runs EditMode/PlayMode tests, if the project has test assemblies.
- When you finish, a gate compiles and runs every test, so don't run the full suite yourself. Fix what it reports.

### Rules
- Follow the existing patterns of the code around you. Simplest change that fully solves the task; no new managers, assemblies, or abstractions without asking.
- Never use `?.`, `??`, or `is null` on Unity objects; compare with `== null`.
- Renaming a serialized field loses its saved values: add `[FormerlySerializedAs("oldName")]`.
- Every asset has a `.meta` file with its GUID. Never delete a `.meta` for a file that stays; move or rename it together with its asset (`git mv` both). Don't write `.meta` files; Unity creates them.
- Don't hand-edit scenes, prefabs, or `.asset` files unless asked. When a change needs editor wiring, do it with the Unity MCP if connected; otherwise list the exact steps for the user.
- Never edit `Library/`, `Temp/`, or the generated `.csproj`/`.sln` files. Never add, remove, or upgrade a package (`Packages/manifest.json`) or change `ProjectSettings/` without asking.
- Read only what you need: Grep or the LSP tool first, then Read with offset/limit.
- Don't assume. When the goal, scope, or a convention is unclear, ask.

### Pointers
- Project wiki (architecture, conventions, decisions): `docs/wiki/index.md`
- `/unity-kit:start` menu · `/unity-kit:review` review a change

### Compact instructions
Keep the current goal, decisions made, files changed, and open errors. Drop file contents and logs.

# __REPO_NAME__

<!-- unity-kit -->
## How we build (unity-kit, existing project)
This project keeps its own conventions. They're documented in `docs/wiki/system/conventions.md` and `CODING_STANDARDS.md` (written by `/unity-kit:evaluate`).

### Commands
- `unity-kit compile`: compiles the project in batchmode and prints errors. It can't run while the editor has the project open; then check the editor's Console.
- `unity-kit test`: runs EditMode/PlayMode tests, if the project has test assemblies.
- Before you finish, a gate compiles (and tests). Fix what it reports.

### Rules
- Follow the existing patterns of the code around you. Simplest change that fully solves the task; no new managers, assemblies, or abstractions without asking.
- Never use `?.`, `??`, or `is null` on Unity objects; compare with `== null`.
- Renaming a serialized field loses its saved values: add `[FormerlySerializedAs("oldName")]`.
- Every asset has a `.meta` file with its GUID. Never delete a `.meta` for a file that stays; move or rename it together with its asset (`git mv` both). Don't write `.meta` files; Unity creates them.
- Don't hand-edit scenes, prefabs, or `.asset` files unless asked. When a change needs editor wiring, list the exact steps for the user.
- Never edit `Library/`, `Temp/`, or the generated `.csproj`/`.sln` files. Never add, remove, or upgrade a package (`Packages/manifest.json`) or change `ProjectSettings/` without asking.
- Read only what you need: Grep or the LSP tool first, then Read with offset/limit.
- Don't assume. When the goal, scope, or a convention is unclear, ask.

### Pointers
- Project wiki (architecture, conventions, decisions): `docs/wiki/index.md`
- `/unity-kit:start` menu · `/unity-kit:review` review a change

### Compact instructions
Keep the current goal, decisions made, files changed, and open errors. Drop file contents and logs.

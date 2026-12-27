# __REPO_NAME__

<!-- dotnet-kit -->
## How we build (dotnet-kit, existing app)
This app keeps its own conventions. They're documented in `docs/wiki/system/conventions.md` and `CODING_STANDARDS.md` (written by `/dotnet-kit:evaluate`). Where they differ from the kit's defaults, the latest evaluation in `docs/wiki/findings/` lists the deviations; don't change them unless asked.

### Commands
- `dotnet build`, `dotnet test --filter ...` for the tests your change touches, `dotnet format`. Run them plain (no pipes) and the output is condensed; full log in `.claude/.state/last-dotnet.log` (grep it).
- When you finish, a gate builds and runs every test, so don't run the full suite yourself. Fix what it reports.

### Rules
- Follow the existing patterns of the code around you. Simplest change that fully solves the task; no new abstractions, layers, or projects without asking (new projects and references prompt for approval).
- Never add, remove, or upgrade a NuGet package without asking.
- Don't suppress analyzer warnings without asking.
- Read only what you need: Grep or the LSP tool first, then Read with offset/limit. Whole reads of very large files are blocked.
- Don't assume. When the goal, scope, or a convention is unclear, ask.

### Pointers
- Project wiki (architecture, conventions, decisions): `docs/wiki/index.md`
- `/dotnet-kit:start` menu · `/dotnet-kit:review` review a change · `/dotnet-kit:upgrade` newer .NET

### Compact instructions
Keep the current goal, decisions made, files changed, and open errors. Drop file contents and build output.

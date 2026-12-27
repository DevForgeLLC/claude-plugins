# __REPO_NAME__

<!-- dotnet-kit -->
## How we build (dotnet-kit, new-app defaults)
Modern .NET. Target framework and shared build settings live in `Directory.Build.props`; package versions in `Directory.Packages.props`.

### Commands
- `dotnet build`, `dotnet test --filter ...` for the tests your change touches, `dotnet format`. Run them plain (no pipes) and the output is condensed; full log in `.claude/.state/last-dotnet.log` (grep it).
- When you finish, a gate formats, builds, and runs every test, so don't run the full suite yourself. Fix what it reports.
- After `dotnet new` adds a project: `dotnet-kit centralize <path/to/Project.csproj>`.

### Architecture defaults (ask before going beyond these)
- One app project plus one test project. New projects, solution changes, and project references need approval; you'll be asked.
- Organize by feature folders, not layers. No Clean Architecture or onion layering.
- Minimal APIs, never controllers. SQL through Dapper with parameters; NoSQL through the database's own SDK. No EF Core or other ORM, no repository layer, no MediatR, no AutoMapper. The build rejects these packages and controller APIs.
- No interface with only one implementation, unless it's an external boundary a test must fake. A generic `Result<T>` is fine for expected failures.

### Rules
- Simplest code that fully solves the task. No options, extension points, or abstractions for needs that don't exist yet.
- Warnings are errors. Fix the cause; don't suppress analyzers without asking.
- Never add, remove, or upgrade a NuGet package without asking.
- Read only what you need: Grep or the LSP tool first, then Read with offset/limit. Whole reads of very large files are blocked.
- Don't assume. When the goal, scope, or a convention is unclear, ask.

### Pointers
- Coding standards (reviewers enforce them): `CODING_STANDARDS.md`
- Project wiki (decisions, history): `docs/wiki/index.md`
- `/dotnet-kit:start` menu · `/dotnet-kit:review` review a change · `/dotnet-kit:upgrade` newer .NET

### Compact instructions
Keep the current goal, decisions made, files changed, and open errors. Drop file contents and build output.

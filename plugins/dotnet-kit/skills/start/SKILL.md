---
name: start
description: Start menu for .NET work - sets the repo up, picks the workflow (new app, evaluate this app, chief of staff, targeted task), and chooses which plugins and MCP servers are on for this repo.
disable-model-invocation: true
---

Get the user from "I opened the repo" to the right workflow with as few questions as possible. Never assume: when the state doesn't settle a choice, ask. Use the AskUserQuestion tool for every question, recommended option first.

## 1. Read the state
Run `dotnet-kit status`. Note: `isUnity`, `initialized`, `mode`, `lastChoices`, `hasDotnetCode`, `hasWiki`, `projects`, `latestSdk`.

If `isUnity` is true, stop: tell the user dotnet-kit doesn't support Unity projects (Unity regenerates its .csproj files and builds through the editor), and don't run init or change anything. Point them to the `unity-kit` plugin (`claude plugin install unity-kit@devforge`).

## 2. Ask what we're doing
If the user typed text after the command, or pointed to a file (such as `@spec.md`), that's their opening brief. Read it. When it plainly says which workflow (for example, specs for a new app), take that workflow without asking and carry the brief into it. Otherwise ask as below.

One question. Mark the recommended option from the state:
- **Build a new app**: recommended when there's no .NET code.
- **Evaluate this app**: full review, wiki, recommendations. Recommended when there's code but no wiki.
- **Hands-off work (chief of staff)**: you give direction, it delegates and reviews. Recommended when a wiki exists.
- **Targeted task**: you drive small, focused changes.

If `lastChoices` exists, add "Same as last time (<workflow>, same plugins)" as the first option. If chosen, skip step 4.

If the repo has .NET code and the user picks "Build a new app", ask whether this is a new app inside this repo or the wrong folder before going on.

## 3. Set the repo up (first time only)
If `initialized` is false, run `dotnet-kit init --mode new` (no .NET code yet) or `dotnet-kit init --mode existing` (code exists; its conventions are kept and no build files are changed). Tell the user in one line what it wrote. Never overwrite their files; init doesn't.

## 4. Plugins and MCP servers for this repo
Everything enabled loads into every session, so keep only what this work needs.

1. Run `dotnet-kit plugins`. It prints installed plugins, which .NET skill plugins are on offer, and MCP servers, compactly. Never run `claude plugin list --available` yourself: it lists thousands of plugins.
2. If the `dotnet-agent-skills` marketplace is missing, the recommendation includes adding it: `claude plugin marketplace add dotnet/skills --json`.
3. Build the recommendation. The always-on cost of each plugin is added to every session in this repo:
   - **On:** `dotnet-kit`; `dotnet@dotnet-agent-skills` (about 1.1k tokens), which includes Microsoft's official Roslyn C# language server and downloads it automatically; `dotnet11@dotnet-agent-skills` (about 0.4k) when the repo targets or will target .NET 11 or later.
   - **Off:** `csharp-lsp` or any other C# language server plugin when `dotnet` is on (two language servers duplicate work).
   - **On only while the work needs them:** `dotnet-msbuild` (about 3.5k; build failures and build performance), `dotnet-test` (about 4.4k; test-heavy work), `dotnet-diag` (performance or debugging), `dotnet-aspnetcore` (web APIs), `dotnet-blazor`, `dotnet-maui`, `dotnet-winforms` (when the app uses them), `dotnet-upgrade` (old target frameworks), `dotnet-data` (only for an existing app that already uses EF Core).
   - **Off:** plugins unrelated to this repo's work (marketing, design, other languages).
   - **MCP servers:** keep only those the work needs (for example Playwright for UI testing).
4. Ask one multi-select question with at most 4 grouped options, for example "Turn on .NET skills: dotnet, dotnet11", "Also turn on dotnet-test for this test-heavy work", or "Turn off for this repo: marketing-skills, impeccable". The user can type changes.
5. Apply at **local** scope so other repos are unaffected:
   - Not installed: `claude plugin install <name>@dotnet-agent-skills --scope local --json`
   - Installed: `claude plugin enable <id> --scope local --json` or `claude plugin disable <id> --scope local --json`
   - A server from this repo's `.mcp.json`: add its name to `disabledMcpjsonServers` in `.claude/settings.local.json`.
   - A user-level or plugin MCP server can only be turned off per project in `/mcp`. Name the ones to turn off.
6. If anything changed, tell the user in one line: run `/reload-plugins` (and switch off the named servers in `/mcp`), then say "go".

## 5. Model and effort
Don't ask; give one line only if the session differs from the recommendation. Evaluation, new app, or chief: Opus at medium effort. Targeted: Sonnet is enough for most tasks. Set them with `/model` and `/effort` before starting; changing them later throws away the prompt cache.

## 6. Remember the choices
Run `dotnet-kit init --mode <mode> --choices '<json>'` with `{"workflow": "new-app|evaluate|chief|targeted", "pluginsOn": [...], "pluginsOff": [...]}`. Re-running init only merges.

## 7. Route
- **Build a new app** → read `${CLAUDE_PLUGIN_ROOT}/skills/chief-of-staff/SKILL.md` and start at "Understand first" for a new app.
- **Evaluate this app** → read `${CLAUDE_PLUGIN_ROOT}/skills/evaluate/SKILL.md` and follow it.
- **Hands-off work** → read `${CLAUDE_PLUGIN_ROOT}/skills/chief-of-staff/SKILL.md` and follow it.
- **Targeted task** → say "Directed mode: what's the task?" Then work directly in this session, one focused task at a time. The repo's CLAUDE.md rules apply, and the gate builds and tests before you hand back. Ask when anything is unclear. When a task adds or changes behavior, end with the taste and design decisions the user's request didn't settle, the ones they're most likely to disagree with first, each with the main alternative and what switching would take. Before that, reread the diff and try odd inputs. Offer `/dotnet-kit:review` after a meaningful change. If a decision worth keeping comes up and a wiki exists, add one dated line to the right page.

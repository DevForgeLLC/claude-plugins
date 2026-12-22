---
name: start
description: Start menu for Unity work - sets the repo up, picks the workflow (new game, evaluate this project, chief of staff, targeted task), and chooses which plugins are on for this repo.
disable-model-invocation: true
---

Get the user from "I opened the repo" to the right workflow with as few questions as possible. Never assume: when the state doesn't settle a choice, ask. Use the AskUserQuestion tool for every question, recommended option first.

## 1. Read the state
Run `unity-kit status`. Note: `isUnity`, `projectVersion`, `editorFound`, `latestInstalled`, `initialized`, `mode`, `lastChoices`, `hasWiki`, `hasTests`, `unityCli`, `hasPipeline`, `mcpRegistered`.

- If `installedVersions` is empty, stop: Unity Hub has no editors installed (or they're in a non-standard place). Tell the user to install the latest stable editor through Unity Hub, or set `UNITY_EDITOR` to the editor's path.
- If `isUnity` is true and `editorFound` is false, tell the user the project's editor (`projectVersion`) isn't installed and ask: install it through Unity Hub (recommended), or open the project once with `latestInstalled` (this upgrades it).
- If `projectVersion` is older than `latestInstalled`, mention it in one line. Never upgrade a project without the user asking; opening it with a newer editor rewrites its files.

## 2. Ask what we're doing
If the user typed text after the command, or pointed to a file (such as `@spec.md`), that's their opening brief. Read it. When it plainly says which workflow (for example, specs for a new game), take that workflow without asking and carry the brief into it. Otherwise ask as below.

One question. Mark the recommended option from the state:
- **Build a new game**: recommended when `isUnity` is false.
- **Evaluate this project**: full review, wiki, recommendations. Recommended when it's a Unity project with no wiki.
- **Hands-off work (chief of staff)**: you give direction, it delegates and reviews. Recommended when a wiki exists.
- **Targeted task**: you drive small, focused changes.

If `lastChoices` exists, add "Same as last time (<workflow>, same plugins)" as the first option. If chosen, skip step 5.

If `isUnity` is true and the user picks "Build a new game", ask whether this is a new project inside this repo or the wrong folder before going on.

## 3. Set the repo up (first time only)
If `initialized` is false, run `unity-kit init --mode new` (no Unity project yet) or `unity-kit init --mode existing`. It writes `.claude/unity-kit.json`, `.claude/settings.json`, `CLAUDE.md`, and Unity lines in `.gitignore`, and never overwrites existing files. Tell the user in one line what it wrote.

For a new game, the project itself is created later, by the chief of staff after the interview, with `unity-kit new`.

## 4. Unity CLI and Unity MCP
The MCP server lets Claude see and change the open Editor; the Unity CLI provides it. Do this before any real work, every time `/unity-kit:start` finds it missing.

- Done when `unityCli` has a version, and `hasPipeline` and `mcpRegistered` are true. Then go on without comment.
- Otherwise read `${CLAUDE_PLUGIN_ROOT}/skills/start/unity-mcp.md` and walk the user through what's missing. For a new game, do only its step 1 now; the chief of staff does the rest once the project exists.
- If the user declines, go on without it, and save `"unityMcp": "declined"` with the choices in step 7. Don't ask again when `lastChoices` has it, unless the user brings it up.

## 5. Plugins for this repo
Everything enabled loads into every session, so keep only what this work needs.

1. Run `claude plugin list --json` (installed plugins only). Never run `claude plugin list --available`: it lists thousands of plugins.
2. Build the recommendation:
   - **On:** `unity-kit`. A C# language server (`csharp-lsp`, or `dotnet@dotnet-agent-skills` if installed) when the project has generated `.csproj` files; it gives agents go-to-definition and find-references. Only one language server.
   - **Off:** `dotnet-kit` (it doesn't support Unity projects), and plugins unrelated to this work (marketing, web design, other languages).
3. Ask one multi-select question with at most 4 grouped options. The user can type changes.
4. Apply at **local** scope so other repos are unaffected: `claude plugin enable <id> --scope local --json` or `claude plugin disable <id> --scope local --json`.
5. If anything changed, tell the user in one line: run `/reload-plugins`, then say "go".

## 6. Model and effort
Don't ask; give one line only if the session differs from the recommendation. Evaluation, new game, or chief: Opus at medium effort. Targeted: Sonnet is enough for most tasks. Set them with `/model` and `/effort` before starting.

## 7. Remember the choices
Run `unity-kit init --mode <mode> --choices '<json>'` with `{"workflow": "new-game|evaluate|chief|targeted", "pluginsOn": [...], "pluginsOff": [...]}`, plus `"unityMcp": "declined"` if they declined step 4. Re-running init only updates the choices.

## 8. Route
- **Build a new game** → read `${CLAUDE_PLUGIN_ROOT}/skills/chief-of-staff/SKILL.md` and start at "Understand first" for a new game.
- **Evaluate this project** → read `${CLAUDE_PLUGIN_ROOT}/skills/evaluate/SKILL.md` and follow it.
- **Hands-off work** → read `${CLAUDE_PLUGIN_ROOT}/skills/chief-of-staff/SKILL.md` and follow it.
- **Targeted task** → say "Directed mode: what's the task?" Then work directly in this session, one focused task at a time. The repo's CLAUDE.md rules apply, and the gate compiles before you hand back. Ask when anything is unclear. Offer `/unity-kit:review` after a meaningful change. If a decision worth keeping comes up and a wiki exists, add one dated line to the right page.

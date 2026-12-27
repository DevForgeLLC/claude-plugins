# unity-kit

Part of the [DevForge plugin catalog](../../README.md). A Claude Code plugin for building Unity games: one command to set up, one command to start.

## Setup (once per machine)

Requires Unity Hub with at least one editor installed (the newest stable is recommended), git, and Claude Code. On Windows, Claude Code's Git Bash runs the kit's helper.

```powershell
claude plugin install unity-kit --marketplace DevForgeLLC/claude-plugins
```

If you already added the DevForge catalog, `claude plugin install unity-kit@devforge` is enough.

## Use (every time)

Open Claude Code in a repo and run:

```
/unity-kit:start
```

Have specs or a goal already? Add them after the command, or point to a file: `/unity-kit:start @docs/spec.md`. The kit saves them and asks only about what they leave open.

| Choice | What happens |
| --- | --- |
| Build a new game | The chief of staff interviews you (game, players, platforms, scope, online, performance), writes a brief for your yes, creates the project with the newest stable editor, then delegates one ticket at a time. |
| Evaluate this project | Facts by script (version, packages, assemblies, compile and test results, `.meta` problems), area analysts in parallel, a wiki in `docs/wiki/`, coding standards drawn from the project's own conventions, and ranked recommendations as tickets. |
| Hands-off work | The chief of staff reads the wiki (or runs the evaluation first), confirms its understanding with you, then delegates, reviews, and records. |
| Targeted task | You drive small, focused changes in the session; the same rules and compile gate apply. |

Long sessions: at half the auto-compact window, Claude updates the wiki, saves its place to `docs/wiki/handoff.md` and asks you to run `/unity-continue`. You can run it at any break: Claude brings the wiki and handoff up to date, and only if that was saved does it clear and continue. If Claude's last turn already wrote the handoff, it clears right away. (`/clear`, then "continue", also works, but saves nothing first.) The kit restores the workflow you were in.

Other commands: `/unity-kit:evaluate [quick|standard|deep]`, `/unity-kit:review [base] [--full]`, `/unity-kit:chief-of-staff`.

## Unity CLI and Unity MCP

`/unity-kit:start` checks for these early and walks you through what's missing (Unity 6 or later):

- **Unity CLI** (`unity`): Unity's free command-line tool. It provides the MCP server, so it's required.
- **Pipeline package** (`com.unity.pipeline`): added to your project, with your OK, so the open Editor accepts commands.
- **Unity MCP** (`unity mcp`): lets Claude read the Console, wire scenes and prefabs, run Play Mode, and take screenshots in the open Editor. Registered for this repo only.

In a repo set up with an older kit, Claude offers the update when a session starts, until it's done or you decline. Update the plugin first: `claude plugin update unity-kit@devforge`.

It replaces the older MCP server in the AI Assistant package, which Unity has [deprecated](https://docs.unity.com/en-us/unity-cli/replace-mcp-server-unity-cli). To set it up by hand or fix it, see [unity-mcp.md](skills/start/unity-mcp.md).

## How it compiles and tests

The kit runs the project's own editor version (found through Unity Hub, or `UNITY_EDITOR`) in batchmode while the editor is closed:

- `unity-kit compile` opens the project, compiles, and prints `error CS...` lines. Expect about 10-20 seconds on a small project; the first run on a fresh clone imports every asset and can take much longer.
- `unity-kit test` runs EditMode and PlayMode tests when the project has test assemblies. Without them it does nothing.
- **While the editor is open**, both use it through the Unity CLI and Pipeline package instead. The kit never interrupts you: in Play Mode it doesn't compile, with unsaved scenes it doesn't run tests, and PlayMode tests need the editor closed. The gate then says what it couldn't check and lets the work through.

## What it enforces

| | |
| --- | --- |
| Compile (and tests, if any) before Claude hands back, when scripts changed | Stop and implementer hooks |
| No edits to `Library/`, generated `.csproj`/`.sln`; no reads of `Library/`, `Temp/`, `Logs/` | Permission rules in `.claude/settings.json` |
| Ask before changing `Packages/manifest.json` or `ProjectSettings/` | Permission rules |
| `.meta` problems, new packages and assemblies, singletons, scene and prefab changes | Listed for reviewers by `review-bundle` |
| Unity conventions (serialized fields, `== null` on Unity objects, no per-frame allocations) | CLAUDE.md and reviewers |

Hooks are inactive in any repo until `/unity-kit:start` sets it up (`.claude/unity-kit.json`).

## Layout

```
.claude-plugin/plugin.json
skills/      start, evaluate, chief-of-staff, review
agents/      explorer (Haiku), implementer, analyst, standards/performance/spec reviewers,
             finding-verifier (Sonnet), security-reviewer (Opus)
hooks/       hooks.json (runs bin/unity-kit)
bin/         unity-kit (bash helper on Claude's PATH), unity-kit.cmd (for PowerShell)
templates/   files `init` writes into a repo
```

## Tuning

Per repo, in `.claude/settings.local.json` under `"env"`: `CLAUDE_GATE=0` (gate off), `CLAUDE_GATE_TESTS=0` (skip tests in the gate), `CLAUDE_GATE_MAX_BLOCKS` (default 3), `UNITY_EDITOR` (editor executable to use), `UNITY_KIT_MAX_ERRORS` (default 20), `UNITY_KIT_EDITOR_TIMEOUT` (seconds to wait for a compile in the open editor, default 240).

## Credits

`chief-of-staff` is adapted from Matt Pocock's skill in [mattpocock/skills](https://github.com/mattpocock/skills) (MIT). See [NOTICE](NOTICE).

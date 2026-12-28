# dotnet-kit

Part of the [DevForge plugin catalog](../../README.md). A Claude Code plugin for building simple, modern .NET with fewer tokens. One command to set up, one command to start.

## Setup (once per machine)

Requires the .NET SDK (10 or later), git, and Claude Code. Unity projects are not supported; use [unity-kit](../unity-kit/README.md).

```powershell
claude plugin install dotnet-kit --marketplace DevForgeLLC/claude-plugins
```

If you already added the DevForge catalog, `claude plugin install dotnet-kit@devforge` is enough. Updates arrive through the catalog.

## Use (every time)

Open Claude Code in a repo and run:

```
/dotnet-kit:start
```

Have specs or a goal already? Add them after the command, or point to a file: `/dotnet-kit:start @docs/spec.md`. The kit saves them and asks only about what they leave open.

It asks what you're doing, sets the repo up the first time, lets you choose which plugins and MCP servers are on for this repo, and routes you:

| Choice | What happens |
| --- | --- |
| Build a new app | The chief of staff interviews you (purpose, users, data, auth, hosting, scope), writes a brief for your yes, agrees the shape, then delegates one ticket at a time. |
| Evaluate this app | Facts by script, area analysts in parallel, a wiki in `docs/wiki/`, coding standards drawn from the app's own conventions, deviations from the kit's defaults, ranked recommendations as tickets, then an interview on open questions. You pick quick, standard, or deep. |
| Hands-off work | The chief of staff reads the wiki (or runs the evaluation first), confirms its understanding with you, then delegates, reviews, and records. |
| Targeted task | You drive small, focused changes in the session; the same rules and build-and-test gate apply. |

In a .NET repo that isn't set up, or has no wiki, a new session suggests `/dotnet-kit:start`.

Three skills start themselves when you describe the problem, or by name:

| Say something like | What runs |
| --- | --- |
| "The reports page is slow" | `/dotnet-kit:speedup`: measures, fixes structural causes, proves the output is unchanged |
| "This screen is cluttered" | `/dotnet-kit:ui-cleanup`: removes clutter; keeps features and text about money, legal duties and data loss |
| "Agents keep missing the same rule", "CI is slow", "our tests are full of junk" | `/dotnet-kit:tune-up [docs\|ci\|tests]`: points agents at the right rules, finds CI runs and tests that can go |

A new session also suggests a tune-up, at most once a week, when one is due: 10 new entries in `docs/wiki/operations/lessons.md`, more than a quarter of recent pushes changing only docs while CI ran for them, or a test suite 50% slower than at the last tune-up. `dotnet-kit tune-up` shows the numbers.

Whoever writes the code, Claude ends feature work with the design decisions you didn't specify, so you can overrule them.

Other commands: `/dotnet-kit:evaluate [quick|standard|deep]`, `/dotnet-kit:review [base] [--full]`, `/dotnet-kit:upgrade`, `/dotnet-kit:chief-of-staff`.

Where your tokens go: `dotnet-kit usage [--days N | --all] [--session <id>]` reads this repo's Claude Code session logs (local only) and reports cost at API prices by model, main session vs subagents, agent type, workflow, and tool, plus how many tokens each tool's output kept in context, cache rebuilds, and the most expensive sessions. Full report: `.claude/.state/usage.md`.

## The project wiki

Long sessions: at half the auto-compact window, Claude updates the wiki, saves its place to `docs/wiki/handoff.md` and asks you to run `/dotnet-continue`. You can run it at any break: Claude brings the wiki and handoff up to date, and only if that was saved does it clear and continue. If Claude's last turn already wrote the handoff, it clears right away. (`/clear`, then "continue", also works, but saves nothing first.) The kit restores the workflow you were in.

Every workflow keeps the project's memory in `docs/wiki/` (or an existing wiki, following its conventions): `system/`, `decisions/`, `specs/`, `environment/`, `findings/`, `operations/`, `preferences/`, and `sources/` (your own instructions, verbatim). Every claim is dated and code claims cite a commit; history is superseded, never rewritten. The full standard is in [skills/chief-of-staff/WIKI.md](skills/chief-of-staff/WIKI.md).

## What it enforces

| | New apps | Existing apps |
| --- | --- | --- |
| Build settings (nullable, warnings as errors, security analyzers, NuGet audit) | Written to the repo | Left as they are; differences listed as deviations |
| Banned packages (EF Core and other ORMs, MediatR, AutoMapper, Mapster, NHibernate) and controllers | Build errors | Listed as deviations |
| Ask before new projects, solution changes, project references, package changes | Yes | Yes |
| Build and test before Claude hands back | Yes | Yes |
| Condensed `dotnet` output, large-file read guard | Yes | Yes |

Hooks are inactive in any repo until `/dotnet-kit:start` sets it up (`.claude/dotnet-kit.json`).

## Layout

```
.claude-plugin/plugin.json
skills/      start, evaluate, chief-of-staff, review, upgrade, speedup, ui-cleanup, tune-up
evals/       checks that the right skill starts for a request (claude plugin eval)
agents/      explorer (Haiku), implementer, analyst, standards/performance/spec reviewers,
             finding-verifier (Sonnet), security-reviewer (Opus)
hooks/       hooks.json (runs kit/kit.cs)
bin/         dotnet-kit (helper command on Claude's PATH)
kit/         kit.cs: hooks and helpers as a C# file-based app
templates/   files `init` writes into a repo (new / existing)
```

## Tuning

Per repo, in `.claude/settings.local.json` under `"env"`: `CLAUDE_GATE=0` (gate off), `CLAUDE_GATE_TESTS=0` (skip tests in the gate), `CLAUDE_GATE_MAX_BLOCKS` (default 3), `CLAUDE_DOTNET_MAX_LINES` (default 40), `KIT_MAX_FULL_READ_LINES` (default 1000; 0 = off), `CLAUDE_CODE_AUTO_COMPACT_WINDOW` (kit default 300000), `CLAUDE_TUNE_UP=0` (no tune-up reminder).

## Checking the triggers

After changing a skill's description, run this from `plugins/dotnet-kit`. It starts a real Claude session for each of ten short requests, on your own account:

```powershell
claude plugin eval . --ablation none --runs 1
```

## Credits

`chief-of-staff` is adapted from Matt Pocock's skill in [mattpocock/skills](https://github.com/mattpocock/skills) (MIT). See [NOTICE](NOTICE).

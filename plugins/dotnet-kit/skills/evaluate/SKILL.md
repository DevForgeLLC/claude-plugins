---
name: evaluate
description: Full review of an existing .NET codebase - facts, parallel area analysis, a project wiki, coding standards drawn from the code's own conventions, deviations from kit defaults, and ranked recommendations.
argument-hint: "[quick|standard|deep]"
disable-model-invocation: true
---

Understand an existing app completely before anyone changes it, and leave that understanding in a wiki. The app's own conventions win; differences from the kit's defaults are named, never "fixed" without the user's decision. Don't assume: anything the code can't tell you becomes a question.

## 0. The wiki
Read `${CLAUDE_PLUGIN_ROOT}/skills/chief-of-staff/WIKI.md`. If the repo already has a wiki, everything below goes into it, following its conventions: add and update pages, never replace `index.md` or existing pages. Paths below are relative to the wiki folder.

## 1. Facts first (cheap, deterministic)
If the repo isn't set up (`.claude/dotnet-kit.json` missing), run `dotnet-kit init --mode existing`.
Run `dotnet-kit facts`. It builds, runs tests, checks vulnerable packages, measures structure, lists deviations, and saves everything to `.claude/.state/facts.md`. Don't read source files yourself in this session.

## 2. Ask the depth (unless given as an argument)
Use AskUserQuestion. State the size from the facts (C# files and lines):
- **Quick**: one analyst covers architecture and conventions. Wiki skeleton, top recommendations. Lowest cost.
- **Standard (recommended)**: five analysts in parallel, one per area.
- **Deep**: standard, plus a page per major subsystem and verified security and performance findings. Highest cost; on a large codebase it can use a noticeable share of your usage limits.

## 3. Analyze in parallel
Start `dotnet-kit:analyst` subagents in the background, one per area. Brief each with: the area, the questions below, the page to write (its full path inside the wiki folder), the depth, and "facts are in `.claude/.state/facts.md`".

| Area | Questions | Page |
| --- | --- | --- |
| Architecture | Projects and their dependencies, entry points, hosting, DI composition, layering, major subsystems | `system/architecture.md` |
| Conventions | Naming, folder layout, error handling, logging, async, configuration, validation, testing style | `system/conventions.md` |
| Data | Stores, access technology, queries, transactions, migrations, caching | `system/data.md` |
| API and UI surface | Endpoints or pages, auth, validation, contracts, versioning | `system/api.md` |
| Quality | Tests and what they cover, security risks, performance risks, build health, dependencies | `system/quality.md` |

- **Quick**: one analyst, Architecture + Conventions, writing both pages.
- **Deep**: after Architecture returns, one analyst per major subsystem (`system/<subsystem>.md`). For every Critical or High finding, run one `dotnet-kit:finding-verifier`; drop refuted ones.

Relay progress in one line as analysts finish. Don't open their pages unless a decision needs one detail.

## 4. Assemble the wiki
Each page dated with the commit. If a page already exists, add to it; don't overwrite it.
- `index.md`: the rules header from WIKI.md (new wikis only) and every page with a one-line summary, grouped by category.
- `overview.md`: what the app is and does, from the code and README. Mark purpose and audience "(inferred)" until the user confirms.
- `decisions/<area>.md`: decisions the code implies (for example `decisions/data-access.md`: "uses EF Core with SQL Server"), each marked "(inferred - confirm)".
- `environment/build-and-run.md`: how to build, test, and run it, from the facts and the analysts.
- `open-questions.md`: all analysts' questions, merged and ranked.
- `CODING_STANDARDS.md` at the repo root, only if none exists: the app's actual conventions written as rules, from `system/conventions.md`. If one exists, propose changes instead.

## 5. Recommendations
Write `findings/<yyyy-mm-dd>-evaluation.md`, ranked within each group by impact over effort, and link it from `index.md` as the latest evaluation:
1. **Fix now**: bugs, security issues, failing builds or tests.
2. **Improve**: maintainability, tests, performance, upgrades.
3. **Deviations from the kit's defaults**: copy each from `facts.md`. For each one, write what the app does, what the default is, and the cost and benefit of moving. These are options for a deliberate rewrite, never "must fix".

Write every item as a ticket someone can pick up: goal, scope, pointers (`path:line`, wiki pages), done-when, rough size (S/M/L).

## 6. Interview
Ask the open questions in batches of up to 4 with AskUserQuestion, most important first. Save the questions and the user's answers verbatim in `sources/<yyyy-mm-dd>-evaluation-interview.md`. Then update the right pages, dated, changing "(inferred)" to confirmed or corrected.

## 7. Hand off
Reply in at most 10 lines: overall health, the top 3-5 recommendations, and where the wiki is. Then ask what next:
- Start on recommendations in targeted mode.
- Hand them to the chief of staff (`${CLAUDE_PLUGIN_ROOT}/skills/chief-of-staff/SKILL.md`).
- Stop here.

Record the answer so it survives `/clear`: set `choices.workflow` in `.claude/dotnet-kit.json` to `chief` if they chose the chief of staff, otherwise `targeted` (create `choices` if missing). Write the chosen next step to `docs/wiki/handoff.md`, then suggest `/dotnet-continue` (right after this save it clears and continues at once; later it updates the wiki first).

---
name: evaluate
description: Full review of an existing Unity project - facts, parallel area analysis, a project wiki, coding standards drawn from the project's own conventions, and ranked recommendations.
argument-hint: "[quick|standard|deep]"
disable-model-invocation: true
---

Understand an existing Unity project completely before anyone changes it, and leave that understanding in a wiki. The project's own conventions win. Don't assume: anything the project can't tell you becomes a question.

## 0. The wiki
Read `${CLAUDE_PLUGIN_ROOT}/skills/chief-of-staff/WIKI.md`. If the repo already has a wiki, everything below goes into it, following its conventions: add and update pages, never replace `index.md` or existing pages. Paths below are relative to the wiki folder.

## 1. Facts first (cheap, deterministic)
If the repo isn't set up (`.claude/unity-kit.json` missing), run `unity-kit init --mode existing`.
If the Unity MCP isn't set up and the user hasn't declined it (`lastChoices` in `unity-kit status`), offer it: `${CLAUDE_PLUGIN_ROOT}/skills/start/unity-mcp.md`. The evaluation works without it.
Run `unity-kit facts`. It records the Unity version, packages, assemblies, script and scene counts, editor settings, `.meta` problems, and compile and test results in `.claude/.state/facts.md`. Compiling opens the project in batchmode, or uses the open editor: the first time can take several minutes. If facts says it couldn't check through the open editor, ask the user to clear the reason it gives and rerun, or go on without compile results. Don't read source files yourself in this session.

## 2. Ask the depth (unless given as an argument)
Use AskUserQuestion. State the size from the facts (C# files and lines):
- **Quick**: one analyst covers architecture and conventions. Wiki skeleton, top recommendations. Lowest cost.
- **Standard (recommended)**: five analysts in parallel, one per area.
- **Deep**: standard, plus a page per major gameplay system and verified findings. Highest cost; on a large project it can use a noticeable share of your usage limits.

## 3. Analyze in parallel
Start `unity-kit:analyst` subagents in the background, one per area. Brief each with: the area, the questions below, the page to write (its full path inside the wiki folder), the depth, and "facts are in `.claude/.state/facts.md`".

| Area | Questions | Page |
| --- | --- | --- |
| Architecture | Assemblies and their references, scenes and how they load, bootstrapping, how systems find each other (singletons, events, ScriptableObjects, DI), major gameplay systems | `system/architecture.md` |
| Conventions | Folder layout, naming, MonoBehaviour patterns, serialization style, async (coroutines, Awaitable, tasks), error handling, logging | `system/conventions.md` |
| Content and data | ScriptableObjects, prefabs and variants, Addressables or Resources, save data, localization | `system/content.md` |
| Player-facing surface | Input (Input System or legacy), UI (UI Toolkit or uGUI), audio, rendering pipeline, target platforms and build settings | `system/surface.md` |
| Quality | Tests (if any) and what they cover, per-frame performance risks, security risks (saves, networking, secrets), compile health, packages | `system/quality.md` |

- **Quick**: one analyst, Architecture + Conventions, writing both pages.
- **Deep**: after Architecture returns, one analyst per major gameplay system (`system/<system>.md`). For every Critical or High finding, run one `unity-kit:finding-verifier`; drop refuted ones.

Relay progress in one line as analysts finish. Don't open their pages unless a decision needs one detail.

## 4. Assemble the wiki
Each page dated with the commit. If a page already exists, add to it; don't overwrite it.
- `index.md`: the rules header from WIKI.md (new wikis only) and every page with a one-line summary, grouped by category.
- `overview.md`: what the game is, from the project and README. Mark genre, audience, and platforms "(inferred)" until the user confirms.
- `decisions/<area>.md`: decisions the project implies (for example `decisions/rendering.md`: "uses URP"), each marked "(inferred - confirm)".
- `environment/build-and-run.md`: Unity version, how to open, compile, test, and build it, from the facts and the analysts.
- `open-questions.md`: all analysts' questions, merged and ranked.
- `CODING_STANDARDS.md` at the repo root, only if none exists: the project's actual conventions written as rules, from `system/conventions.md`. If one exists, propose changes instead.

## 5. Recommendations
Write `findings/<yyyy-mm-dd>-evaluation.md`, ranked within each group by impact over effort, and link it from `index.md` as the latest evaluation:
1. **Fix now**: compile errors, crashes, broken references (`.meta` problems), security issues.
2. **Improve**: maintainability, per-frame performance, loading, Unity version and package upgrades.
3. **Tests (optional)**: if the project has none, name the 2-3 pure-logic areas where EditMode tests would pay off most. An option, never "must fix".

Write every item as a ticket someone can pick up: goal, scope, pointers (`path:line`, wiki pages), done-when, rough size (S/M/L).

## 6. Interview
Ask the open questions in batches of up to 4 with AskUserQuestion, most important first. Save the questions and the user's answers verbatim in `sources/<yyyy-mm-dd>-evaluation-interview.md`. Then update the right pages, dated, changing "(inferred)" to confirmed or corrected.

## 7. Hand off
Reply in at most 10 lines: overall health, the top 3-5 recommendations, and where the wiki is. Then ask what next:
- Start on recommendations in targeted mode.
- Hand them to the chief of staff (`${CLAUDE_PLUGIN_ROOT}/skills/chief-of-staff/SKILL.md`).
- Stop here.

Record the answer so it survives `/clear`: set `choices.workflow` in `.claude/unity-kit.json` to `chief` if they chose the chief of staff, otherwise `targeted` (create `choices` if missing). Write the chosen next step to `docs/wiki/handoff.md`, then suggest `/unity-continue` (right after this save it clears and continues at once; later it updates the wiki first).

---
name: tune-up
description: Periodic maintenance for a repo that agents work in - points agents at the rules they keep missing, trims wasted CI runs, and finds tests not worth keeping. Use when the user asks for a tune-up, says agents keep repeating a mistake or missing a rule, says CLAUDE.md or the docs are stale or bloated, or says CI or the test suite is slow, wasteful, flaky or full of junk. Not for one failing build or test.
argument-hint: "[docs|ci|tests]"
---

Tune up how agents and CI work in this repo. Parts asked for: $ARGUMENTS

## 1. Pick the parts
- **docs**: agents keep missing rules or searching for the same facts.
- **ci**: runs that didn't need to happen, or work done twice.
- **tests**: tests not worth keeping, and where the suite's time goes.

If the user named a part or described its problem, do only that one. Otherwise run `dotnet-kit tune-up`, which prints what is due and why, and ask which parts to run (AskUserQuestion, multi-select, the due ones first). Say that each part is a large job: roughly 100,000-500,000 tokens on a big repo.

## 2. Run them
Give each part its own fresh `general-purpose` subagent on Opus, in the background. Brief it with the repo root and "read this file and follow it":
- docs: `${CLAUDE_PLUGIN_ROOT}/skills/tune-up/docs.md`
- ci: `${CLAUDE_PLUGIN_ROOT}/skills/tune-up/ci.md`
- tests: `${CLAUDE_PLUGIN_ROOT}/skills/tune-up/tests.md`

Only docs changes files, and only documentation. The ci and tests parts report.

## 3. Hand back
Check the claims that matter most against the code yourself, above all anything that says a test or a CI step can go. Then tell the user what changed, the findings worth acting on, and what each would stop catching. Ask before applying any CI or test change.

Save the ci and tests reports in the wiki's `findings/`, if there is a wiki. Then run `dotnet-kit tune-up --done <parts>` (for example `--done docs,ci`), so the reminder starts counting again. Do that even when nothing needed changing.

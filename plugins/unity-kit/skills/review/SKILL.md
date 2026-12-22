---
name: review
description: Multi-axis review of a Unity change - compile gate, then standards, performance, security, and spec reviewers in fresh contexts, with Critical/High findings verified before reporting.
argument-hint: "[base ref, e.g. main or HEAD~3] [--full]"
disable-model-invocation: true
---

Review the change between a base ref and the working tree. Each reviewer runs in a fresh, read-only subagent so the review isn't biased by the session that wrote the code.

## 1. Pin the change and write the review bundle

Run `unity-kit review-bundle [base]` from the repo root. With no base it uses the merge-base with `main`/`master`, or `HEAD` (uncommitted work) when you're on main. It writes `diff.patch` (C#, asmdef, and package changes; scene and prefab YAML is listed, not diffed), `files.txt`, `commits.txt`, and `structure.txt` to `.claude/.state/review/`, including untracked files. If it reports no changes, stop.

Reviewers read these files. Don't paste the diff into briefs, and don't read the diff yourself.

## 2. Gate first

Run `echo '{}' | unity-kit gate`. It returns at once when the gate already passed since the last script change (usually it did, when the implementer finished); otherwise it compiles, and tests if the project has test assemblies. No output means it passed. If the gate is turned off (`CLAUDE_GATE=0`), run `unity-kit compile` (and `unity-kit test` if there are test assemblies) instead. If it reports errors, stop and send them to a `unity-kit:implementer`. Don't spend reviewer tokens on code that doesn't compile. If it says it couldn't check through the open editor, tell the user the reason it gives (Play Mode, unsaved scenes, PlayMode tests) and ask them to clear it or close the editor.

## 3. Choose and run reviewers (in parallel, in the background)

- `unity-kit:standards-reviewer`: always. It checks structure first, from `structure.txt`.
- `unity-kit:performance-reviewer`: when the diff touches `Update`/`FixedUpdate`/`LateUpdate`, coroutines, physics, spawning, UI, or loading - or when `--full` is passed. Otherwise skip it and say so in the report.
- `unity-kit:security-reviewer`: when the diff touches save/load, networking or multiplayer, web requests, purchases, secrets, or loading external content - or when `--full` is passed. Otherwise skip it and say so.
- `unity-kit:spec-reviewer`: when a spec exists (a path the user gave, an issue referenced in commits, or a matching file in the wiki's `specs/` folder). Pass the spec path.

Brief each with just: "Review the change in `.claude/.state/review/`." plus the spec path for `spec-reviewer`. Their own instructions cover the rest.

## 4. Verify serious findings

For every Critical or High finding, run one `unity-kit:finding-verifier` (in parallel) with the finding text. Drop REFUTED findings (list them as "dismissed after verification" in one line each). Keep UNSURE findings, marked as such. Adjust severity if the verifier says so.

## 5. Report

Write the full report to `.claude/.state/review/report.md`. Keep each axis separate - don't merge or rerank across axes.

```
## Standards / ## Performance / ## Security / ## Spec
[severity] path:line - title (verified | unsure)
```

Reply to the user with: findings count per axis, every Critical/High in one line each, and a proposed fix list (Critical and High by default, Medium for the user to choose). Ask before fixing.

## Severity guide (shared by all reviewers)
- **Critical**: crash, save-data loss or corruption, broken builds, or an exploitable hole in normal play.
- **High**: likely bug under realistic play, broken scene/prefab references, or a frame-time problem at expected object counts.
- **Medium**: maintainability or performance problem that will cost real time later.
- **Low**: minor improvement; never blocks.

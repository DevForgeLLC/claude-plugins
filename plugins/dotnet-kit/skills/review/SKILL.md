---
name: dotnet-review
description: Multi-axis review of a .NET change - build gate, then security, standards, performance, and spec reviewers in fresh contexts, with Critical/High findings verified before reporting.
argument-hint: "[base ref, e.g. main or HEAD~3] [--full]"
disable-model-invocation: true
---

Review the change between a base ref and the working tree. Each reviewer runs in a fresh, read-only subagent so the review isn't biased by the session that wrote the code.

## 1. Gate first

Run `echo '{}' | dotnet-kit gate`. It returns at once when the quality gate already passed for these exact changes (usually it did, when the implementer finished); otherwise it formats, builds, and tests. No output means it passed. "Not checked" means locked files or a package advisory got in the way: tell the user what it names, and don't treat the change as passed. If the gate is turned off (`CLAUDE_GATE=0`), run `dotnet build` and `dotnet test` instead. If it reports a failure, stop and send it to a `dotnet-kit:implementer`. Don't spend reviewer tokens on code that doesn't build.

## 2. Pin the change and write the review bundle

Run `dotnet-kit review-bundle [base]` from the repo root. With no base it uses the merge-base with `main`/`master`, or `HEAD` (uncommitted work) when you're on main. It writes `diff.patch`, `files.txt`, `commits.txt`, and `structure.txt` (new projects and interfaces, single-implementation interfaces, layer/pattern hits) to `.claude/.state/review/`, including untracked files. If it reports no changes, stop.

Reviewers read these files. Don't paste the diff into briefs, and don't read the diff yourself.

## 3. Choose and run reviewers (in parallel, in the background)

- `dotnet-kit:standards-reviewer`: always. It checks structure first, from `structure.txt`.
- `dotnet-kit:security-reviewer`: when the diff touches endpoints or request handling, authentication or authorization, data access (SQL, NoSQL, queries), input validation or binding, file or path handling, outbound HTTP, serialization, secrets or configuration, logging, or packages - or when `--full` is passed. Otherwise skip it and say so in the report.
- `dotnet-kit:performance-reviewer`: when the diff touches data access (SQL, NoSQL, HTTP calls), loops over collections, async flows, caching, serialization, or request handling - or when `--full` is passed. Otherwise skip it and say so in the report.
- `dotnet-kit:spec-reviewer`: when a spec exists (a path the user gave, an issue referenced in commits, or a matching file in the wiki's `specs/` folder). Pass the spec path.

Brief each with just: "Review the change in `.claude/.state/review/`." plus the spec path for `spec-reviewer`. Their own instructions cover the rest.

## 4. Verify serious findings

For every Critical or High finding, run one `dotnet-kit:finding-verifier` (in parallel) with the finding text. Drop REFUTED findings (list them as "dismissed after verification" in one line each). Keep UNSURE findings, marked as such. Adjust severity if the verifier says so.

## 5. Report

Write the full report to `.claude/.state/review/report.md`. Keep each axis separate - don't merge or rerank across axes; a change can pass one and fail another.

```
## Security / ## Standards / ## Performance / ## Spec
[severity] path:line - title (verified | unsure)
```

Reply to the user with: findings count per axis, every Critical/High in one line each, and a proposed fix list (Critical and High by default, Medium for the user to choose). Ask before fixing.

## Severity guide (shared by all reviewers)
- **Critical**: exploitable security hole, data loss/corruption, or outage in normal use.
- **High**: likely bug or vulnerability under realistic conditions; serious performance problem at expected scale.
- **Medium**: maintainability or performance problem that will cost real time later.
- **Low**: minor improvement; never blocks.

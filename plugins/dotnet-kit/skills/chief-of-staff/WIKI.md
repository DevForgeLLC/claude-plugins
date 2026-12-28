# Project wiki standard

The wiki is the project's memory: a folder of interlinked markdown pages that outlives any session. Knowledge that lives only in a context window is lost at compaction or `/clear`; the wiki is how it reaches the next session. Read by the chief of staff, `/dotnet-kit:evaluate`, and directed mode when a decision is worth keeping.

## Where it lives
Use an existing wiki first: look in `docs/wiki/`, `wiki/`, or wherever CLAUDE.md points, and follow its conventions where they differ from this page. Only if there is none, create `docs/wiki/`.

## Layout
Create a category folder only when its first page is needed. Spec and source file names start with the date.

```
docs/wiki/
  index.md            rules header + every page with a one-line summary, grouped by category
  overview.md         what the project is: purpose, users, scope, out of scope, constraints
  handoff.md          where the last session stopped and its next step; overwritten each time, the one page without history
  open-questions.md   questions only the user can answer, most important first
  system/             how the code is built today: architecture, conventions, data, api, quality
  decisions/          one page per decision area (data-access.md, hosting.md), each claim dated
  specs/              yyyy-mm-dd-<name>.md: agreed specs for large work
  environment/        build/run/tool recipes and machine quirks that agents keep needing
  findings/           investigations, reviews, evaluations (yyyy-mm-dd-evaluation.md)
  operations/         how agents should work here: model-tiers.md, lessons.md (agent misses and retro findings, one dated entry each)
  preferences/        the owner's stated preferences for this project
  sources/            yyyy-mm-dd-<what>.md: the user's own instructions and answers, verbatim
```

## Rules for every page
- **Write history, not the present.** Date every claim ("On 2026-12-03, Tim decided..."). Claims about code cite the commit they were true at ("As of `abc1234`, ..."). Never write "currently" or "now" without a date or commit.
- **Supersede, don't rewrite.** When something changes, add a new dated claim and mark the old one superseded. When a page gets long, move superseded claims into a `## History` section at the bottom, unchanged.
- **One topic per page.** Link related pages to each other.
- **Cite sources; don't copy them.** Issues, PRs, transcripts, and subagent reports are linked, not pasted. The one exception is `sources/`: the user's own words, kept verbatim and never edited, so later agents can check what was actually said instead of guessing.
- **Never store secrets.** Replace credentials, keys, tokens, and connection strings with `<redacted>`, in `sources/` too.

## Operations
- **Ingest.** When you learn something durable (a decision, a user correction, a subagent finding), update every page it touches and `index.md`, not only a new page. Record the user's instructions and interview answers in `sources/`.
- **Query.** Before a decision or a brief, read `index.md` and the pages it points to. Brief subagents with page paths. If an answer you built is worth keeping, file it as a page.
- **Lint.** Every so often (suggest it after about ten tasks), have a subagent look for contradictions, orphan pages, missing links, long pages, and claims newer commits have overtaken. Fix what it finds.

## The index header
Start `index.md` with these rules so every agent sees them:

```
# Wiki
Decisions and findings a future agent would otherwise re-derive. Standard: dotnet-kit WIKI.md.
- Every claim is dated; claims about code cite the commit they were true at.
- Never write "currently" or "now" without a date or commit.
- History is appended and superseded, never rewritten. No secrets.
```

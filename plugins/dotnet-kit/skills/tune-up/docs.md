Make this repo cheaper and safer for an agent to work in, using what past sessions got wrong or had to search for.

Start with any lessons, retro or review notes in the repo, such as `docs/wiki/operations/`. Then read the last 10 session logs, usually JSONL files for this project under `~/.claude/projects`. They are large, so write a short script that prints only the user's requests and the tool calls, and read that output. If you can't reach the logs, say so and use the notes.

1. List the rules agents broke more than once and the facts that took many lookups to find.
2. For each, check whether CLAUDE.md leads an agent to it before the mistake. A rule that is written down but never pointed to is the most common gap.
3. Check every doc line you rely on against the code. Correct or delete what is wrong. In the project wiki, follow its own rules: supersede old claims with dated ones instead of deleting them.
4. Put facts that have no home in one existing doc, with file paths, in under 60 lines. Leave out anything one search would find.
5. In CLAUDE.md, replace general "read these docs" advice with at most five lines that start from the task: "Changing X or Y: read Z". Say which docs to read in full and which to search by heading. Don't copy the rules there, because CLAUDE.md loads into every session.

Don't change code or CI. If nothing was repeated, say so and change nothing.

Finish with what you changed, in under 150 words.

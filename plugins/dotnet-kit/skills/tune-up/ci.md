Make this repo's CI faster and cheaper.

Look in this order: runs that didn't need to happen (use the push history), work done more than once per run, then the slowest job. Suggest paid runners only for what's left. Check the project's decisions first, and don't propose what the owner already ruled out.

For each change, say what CI would stop catching. Check whether anything reads the files you'd skip, such as tests, seed data or deploys, and keep a path that still catches it.

Use measured numbers. Where you don't have one, say so instead of estimating.

Rank the changes by time saved against risk, with the exact workflow diff for each. Don't change anything yet.

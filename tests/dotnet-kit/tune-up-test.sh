#!/usr/bin/env bash
# The tune-up reminder must stay silent until something is due, speak once a week, and start counting again after --done.
# Run from anywhere: bash tests/dotnet-kit/tune-up-test.sh
set -u
KIT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../../plugins/dotnet-kit/kit" && pwd)/kit.cs"
WORK="$(mktemp -d)"; trap 'rm -rf "$WORK"' EXIT
git init -q --bare "$WORK/origin.git"; mkdir "$WORK/app" && cd "$WORK/app" || exit 1
git init -q -b main && git config user.email t@t && git config user.name t && git config core.autocrlf false && git remote add origin "$WORK/origin.git"
mkdir -p .claude docs/wiki/operations .github/workflows && touch docs/wiki/index.md && printf '.claude/.state/\n' > .gitignore
echo '{"mode":"existing"}' > .claude/dotnet-kit.json
STATE=.claude/.state/tune-up.json; LESSONS=docs/wiki/operations/lessons.md; CI=.github/workflows/ci.yml
kit() { dotnet run --file "$KIT" -- "$@" 2>/dev/null; }
start() { echo '{"source":"startup"}' | kit session-start; }
due() { kit tune-up | grep -q "^$1 *due"; }
lessons() { for i in $(seq "$1"); do echo "- 2026-12-01: lesson $i"; done > $LESSONS; }
push() { git add -A && git commit -qm "$1" && git push -q origin main 2>/dev/null; }
fails=0
check() { if eval "$2"; then echo "ok   $1"; else echo "FAIL $1"; fails=$((fails+1)); fi; }

lessons 9
check "9 lessons: silent" '! start | grep -q tune-up'
rm $STATE; lessons 8; printf '\n## 2026-12-02: a retro\ntext\n- **2026-12-03**: bold\n- no date\n' >> $LESSONS
check "10 lessons: reminds, headings count" 'start | grep -q "due: 10 lessons.*/dotnet-kit:tune-up docs\."'
check "not again the same day" '! start | grep -q tune-up'
sed -i 's/"checked":"[^"]*"/"checked":"2026-01-01"/' $STATE
check "not again the same week" '! start | grep -q tune-up'
sed -i 's/"reminded":"[^"]*"/"reminded":"2026-01-01"/' $STATE
check "off switch" '! CLAUDE_TUNE_UP=0 start | grep -q tune-up'
check "again after a week" 'start | grep -q tune-up'
kit tune-up --done docs >/dev/null
check "--done docs starts again" '! due docs'
check "--done refuses unknown parts" '! kit tune-up --done everything'
echo '{bad' > $STATE
check "a broken state file doesn't break the hook" 'start >/dev/null'

rm -f $STATE; printf 'on:\n  pull_request:\n  push:\n    branches: [main]\n' > $CI
push first; for i in $(seq 14); do echo $i > code.cs; push c$i; done; for i in $(seq 6); do echo $i >> docs/a.md; push d$i; done
check "6 of 20 pushes are docs only" 'due ci && kit tune-up | grep -q "6 of the last 20 pushes"'
echo "    paths-ignore: ['docs/**']" >> $CI
check "a path filter settles it" '! due ci'
echo 'on: [push]' > $CI
check "short push syntax" 'due ci'
echo 'on: { workflow_dispatch: }' > $CI
check "no push trigger" '! due ci'
echo 'on: push' > $CI; sleep 1; kit tune-up --done ci >/dev/null
check "--done ci counts new pushes only" '! due ci'

times() { echo "{\"testSeconds\":[$1],\"normalTestSeconds\":$2}" > $STATE; }
times 60,61,62,60,90 40; check "tests 50% slower" 'due tests'
times 50,51,52,50,90 40; check "one slow run isn't a trend" '! due tests'
times 9,9,9,9,9 3;       check "a fast suite is left alone" '! due tests'
git worktree add -q .claude/worktrees/w -b w 2>/dev/null
check "a worktree shares the record" '(cd .claude/worktrees/w && kit tune-up --done docs >/dev/null) && grep -q "\"lessons\"" $STATE && [ ! -f .claude/worktrees/w/$STATE ]'

echo; [ $fails = 0 ] && echo "all passed" || echo "$fails failed"
exit $fails

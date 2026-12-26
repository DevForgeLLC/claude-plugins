#!/usr/bin/env bash
# SessionStart must bring the chief-of-staff role back (after /clear or compaction) only for the chief workflows.
# Run from anywhere: bash tests/dotnet-kit/session-start-test.sh
set -u
KIT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../../plugins/dotnet-kit/kit" && pwd)/kit.cs"
WORK="$(mktemp -d)"; trap 'rm -rf "$WORK"' EXIT
cd "$WORK" && git init -q && mkdir -p .claude docs/wiki && touch docs/wiki/index.md || exit 1
start() { echo "{\"source\":\"$1\"}" | dotnet run --file "$KIT" -- session-start 2>/dev/null; }
fails=0
check() { if eval "$2"; then echo "ok   $1"; else echo "FAIL $1"; fails=$((fails+1)); fi; }

for w in new-app chief; do
  echo "{\"mode\":\"new\",\"choices\":{\"workflow\":\"$w\"}}" > .claude/dotnet-kit.json
  check "$w restores the chief" 'start clear | grep -q "chief-of-staff/SKILL.md"'
done
echo '{"mode":"existing","choices":{"workflow":"targeted"}}' > .claude/dotnet-kit.json
check "targeted doesn't" '! start clear | grep -q "chief-of-staff"'
check "targeted is named" 'start clear | grep -q "targeted mode"'
echo next > docs/wiki/handoff.md
check "handoff is pointed to" 'start clear | grep -q "docs/wiki/handoff.md"'
echo '{"mode":"existing"}' > .claude/dotnet-kit.json
check "no choices doesn't" '! start startup | grep -q "chief-of-staff"'
rm .claude/dotnet-kit.json
check "handoff is pointed to without setup" 'start clear | grep -q "docs/wiki/handoff.md"'

echo; [ $fails = 0 ] && echo "all passed" || echo "$fails failed"
exit $fails

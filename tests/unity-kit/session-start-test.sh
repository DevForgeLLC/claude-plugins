#!/usr/bin/env bash
# SessionStart must bring the recorded workflow back after /clear or compaction, also before the Unity project exists.
# Run from anywhere: bash tests/unity-kit/session-start-test.sh
set -u
KIT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../../plugins/unity-kit/bin" && pwd)/unity-kit"
WORK="$(mktemp -d)"; trap 'rm -rf "$WORK"' EXIT
cd "$WORK" && git init -q && mkdir -p .claude docs/wiki && touch docs/wiki/index.md || exit 1
start() { echo '{"source":"clear"}' | bash "$KIT" session-start 2>/dev/null; }
fails=0
check() { if eval "$2"; then echo "ok   $1"; else echo "FAIL $1"; fails=$((fails+1)); fi; }

for w in new-game chief chief-of-staff "chief-of-staff (new game concept)"; do
  bash "$KIT" init --mode new --choices "{\"workflow\":\"$w\",\"pluginsOn\":[\"unity-kit\"]}" > /dev/null
  out="$(start)"; skill="$(sed -n 's/.*read \(.*SKILL\.md\) and act.*/\1/p' <<< "$out")"
  check "$w restores the chief" '[ -f "$skill" ]'
done
bash "$KIT" init --mode new --choices '{"workflow":"targeted"}' > /dev/null
check "targeted is named" 'start | grep -q "targeted mode"'
check "targeted isn't chief" '! start | grep -q "chief-of-staff"'
echo next > docs/wiki/handoff.md
check "handoff is pointed to" 'start | grep -q "docs/wiki/handoff.md"'
printf '{\n  "mode": "new"\n}\n' > .claude/unity-kit.json
check "no choices names no workflow" '! start | grep -q "workflow"'
rm .claude/unity-kit.json
check "handoff is pointed to without setup" 'start | grep -q "docs/wiki/handoff.md"'

echo; [ $fails = 0 ] && echo "all passed" || echo "$fails failed"
exit $fails

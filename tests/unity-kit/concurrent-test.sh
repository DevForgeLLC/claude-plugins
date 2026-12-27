#!/usr/bin/env bash
# Two checks at once must take turns: Unity refuses a second instance, which used to make both report "not checked".
# Fakes Unity. Run from anywhere: bash tests/unity-kit/concurrent-test.sh
set -u
KIT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../../plugins/unity-kit/bin" && pwd)/unity-kit"
WORK="$(mktemp -d)"; trap 'rm -rf "$WORK"' EXIT
mkdir -p "$WORK/bin" "$WORK/app" && cd "$WORK/app" && git init -q || exit 1
mkdir -p .claude/.state Assets Packages ProjectSettings
echo 'm_EditorVersion: 6000.0.1f1' > ProjectSettings/ProjectVersion.txt
printf '{\n  "mode": "existing"\n}\n' > .claude/unity-kit.json
cat > "$WORK/bin/Unity" <<'F'
#!/usr/bin/env bash
echo run >> "$RUNS"
mkdir "$HELD" 2>/dev/null || { echo "another Unity instance is running with this project open"; exit 1; }
sleep 3; rmdir "$HELD"
F
printf '#!/usr/bin/env bash\nexit 1\n' > "$WORK/bin/unity-cli"
mkdir "$WORK/cli"; mv "$WORK/bin/unity-cli" "$WORK/cli/unity"; chmod +x "$WORK/bin/Unity" "$WORK/cli/unity"
export UNITY_EDITOR="$WORK/bin/Unity" HELD="$WORK/held" RUNS="$WORK/runs" PATH="$WORK/cli:$PATH"
LOCK=.claude/.state/unity.lock
fails=0
check() { if eval "$2"; then echo "ok   $1"; else echo "FAIL $1"; fails=$((fails+1)); fi; }

bash "$KIT" compile > "$WORK/a" 2>&1 & sleep 1
echo '{}' | bash "$KIT" gate > "$WORK/b" 2>&1; wait
check "compile passes while the gate waits" 'grep -q "compile: ok" "$WORK/a"'
check "gate passes after the compile" '[ ! -s "$WORK/b" ] && [ -f .claude/.state/gate-pass ]'
check "the lock is released" '[ ! -e $LOCK ]'

rm -f .claude/.state/gate-pass "$RUNS"
echo '{}' | bash "$KIT" gate > "$WORK/a" 2>&1 & sleep 1
echo '{}' | bash "$KIT" gate > "$WORK/b" 2>&1; wait
check "a second gate reuses the first one's pass" '[ ! -s "$WORK/a" ] && [ ! -s "$WORK/b" ] && [ "$(wc -l < "$RUNS")" -eq 1 ]'

rm -f .claude/.state/gate-pass "$RUNS"
echo '{"hook_event_name":"Stop","background_tasks":[{"id":"a1","type":"subagent"}]}' | bash "$KIT" gate > "$WORK/a" 2>&1
check "the main gate leaves a running implementer's code alone" '[ ! -s "$WORK/a" ] && [ ! -e "$RUNS" ]'
echo '{"hook_event_name":"SubagentStop","background_tasks":[{"id":"a1","type":"subagent"}]}' | bash "$KIT" gate > "$WORK/a" 2>&1
check "a finished implementer is still checked" '[ "$(wc -l < "$RUNS")" -eq 1 ]'

rm -f .claude/.state/gate-pass "$RUNS"
echo '{"hook_event_name":"Stop","background_tasks":[{"id":"s1","type":"shell"}]}' | bash "$KIT" gate > "$WORK/a" 2>&1
check "a background shell doesn't turn the gate off" '[ "$(wc -l < "$RUNS")" -eq 1 ]'

bash -c 'exit 0' & dead=$!; wait $dead; echo $dead > $LOCK
check "a dead process's lock is taken over" 'bash "$KIT" compile | grep -q "compile: ok"'
echo $$ > $LOCK
out="$(UNITY_KIT_LOCK_TIMEOUT=1 bash "$KIT" compile 2>&1)"; code=$?
check "a long wait ends in not checked" '[ $code = 3 ] && grep -q "Not checked" <<< "$out" && [ "$(cat $LOCK)" = $$ ]'

echo; [ $fails = 0 ] && echo "all passed" || echo "$fails failed"
exit $fails

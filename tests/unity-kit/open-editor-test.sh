#!/usr/bin/env bash
# With the editor open, the gate must check through Unity's CLI, and session-start must offer missing MCP setup.
# Fakes both Unity and its CLI. Run from anywhere: bash tests/unity-kit/open-editor-test.sh
set -u
KIT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../../plugins/unity-kit/bin" && pwd)/unity-kit"
WORK="$(mktemp -d)"; trap 'rm -rf "$WORK"' EXIT
mkdir -p "$WORK/bin" "$WORK/cfg" "$WORK/app" && cd "$WORK/app" && git init -q || exit 1
mkdir -p .claude docs/wiki Assets Packages ProjectSettings; touch docs/wiki/index.md
echo 'm_EditorVersion: 6000.0.1f1' > ProjectSettings/ProjectVersion.txt
echo '{"dependencies":{}}' > Packages/manifest.json
printf '{\n  "mode": "existing"\n}\n' > .claude/unity-kit.json
printf '#!/usr/bin/env bash\necho "another Unity instance is running with this project open"; exit 1\n' > "$WORK/bin/Unity"
cat > "$WORK/bin/unity-cli" <<'F'
#!/usr/bin/env bash
case "$*" in
  *"script eval"*) echo "${PLAY:-false}" ;;
  *recompile_status*) if [ "${BAD:-0}" = 1 ]
    then printf '{\n  "status": "completed",\n  "id": "a1",\n  "errors": [\n    "Assets\\\\Bad.cs(1,28): error CS0029: bad \\"x\\""\n  ],\n  "compilationFailed": true,\n  "generation": 2\n}\n'
    else printf '{\n  "status": "completed",\n  "id": "a1",\n  "errors": [],\n  "compilationFailed": false,\n  "generation": 1\n}\n'; fi ;;
  *recompile*) echo recompile >> "$CALLS"; [ "${REFUSE:-0}" = 0 ] || { echo '{ "success": false }'; exit 6; }; printf '{\n  "status": "compiling",\n  "operation": {\n    "id": "a1"\n  }\n}\n' ;;
  *"test run"*) case "${TESTS:-pass}" in
    fail) printf '{\n      "message": "error: Tests Failed: 1 of 2 tests failed: T.Broken\\n  Expected: 1"\n}\n'; exit 6 ;;
    unsaved) printf '{\n      "message": "Cannot run tests: there are unsaved changes"\n}\n'; exit 2 ;; esac ;;
esac
F
mkdir "$WORK/cli"; mv "$WORK/bin/unity-cli" "$WORK/cli/unity"; chmod +x "$WORK/bin/Unity" "$WORK/cli/unity"
export UNITY_EDITOR="$WORK/bin/Unity" CLAUDE_CONFIG_DIR="$WORK/cfg" CALLS="$WORK/calls" PATH="$WORK/cli:$PATH"
gate() { rm -f .claude/.state/gate-pass .claude/.state/gate-blocks "$CALLS"; echo '{}' | bash "$KIT" gate; }
start() { bash "$KIT" session-start; }
fails=0
check() { if eval "$2"; then echo "ok   $1"; else echo "FAIL $1"; fails=$((fails+1)); fi; }

check "clean compile passes silently" '[ -z "$(gate)" ] && [ -f .claude/.state/gate-pass ]'
check "compile error blocks with the error" 'BAD=1 gate | grep -F "\"decision\": \"block\"" | grep -qF "Bad.cs(1,28): error CS0029: bad \\\"x\\\""'
check "refused recompile still blocks on errors" 'REFUSE=1 BAD=1 gate | grep "\"decision\": \"block\"" | grep -q CS0029'
check "refused recompile never counts as a pass" 'REFUSE=1 gate | grep -q "systemMessage.*recompile command failed" && [ ! -f .claude/.state/gate-pass ]'
check "Play Mode is never recompiled" 'PLAY=true gate | grep -q "systemMessage.*Play Mode" && [ ! -f "$CALLS" ] && [ ! -f .claude/.state/gate-pass ]'

mkdir -p Assets/Tests; echo '{"references":["UnityEngine.TestRunner"],"includePlatforms":["Editor"]}' > Assets/Tests/T.asmdef
check "EditMode tests pass" '[ -z "$(gate)" ] && [ -f .claude/.state/gate-pass ]'
check "failed test blocks" 'TESTS=fail gate | grep "\"decision\": \"block\"" | grep -q T.Broken'
check "unsaved scenes are reported, not passed" 'TESTS=unsaved gate | grep -q "systemMessage.*unsaved" && [ ! -f .claude/.state/gate-pass ]'
echo '{"references":["UnityEngine.TestRunner"]}' > Assets/Tests/T.asmdef
check "PlayMode tests are reported as not run" 'gate | grep -q "systemMessage.*PlayMode tests"'

check "session-start offers the setup" 'start | grep -q "Pipeline package.*registered.*CLAUDE.md"'
echo '{"dependencies":{"com.unity.pipeline":"1.2.0"}}' > Packages/manifest.json
echo 'unity-editor-mcp' > CLAUDE.md
P="$(cygpath -m "$PWD" 2>/dev/null || pwd)"
printf '{\n  "projects": {\n    "%s": {\n    }\n  }\n}\n' "$P" > "$CLAUDE_CONFIG_DIR/.claude.json"
check "a project key isn't a registration" 'start | grep -q "registered for this project"'
printf '{\n  "args": [\n    "--project-path",\n    "%s"\n  ]\n}\n' "$P" > "$CLAUDE_CONFIG_DIR/.claude.json"
check "complete setup is quiet" '! start | grep -q "Unity MCP"'
rm CLAUDE.md
check "old CLAUDE.md is mentioned" 'start | grep -q "CLAUDE.md has no"'
printf '{\n  "mode": "existing",\n  "choices": {"unityMcp": "declined"}\n}\n' > .claude/unity-kit.json
check "declining is remembered" '! start | grep -q "Unity MCP"'

echo; [ $fails = 0 ] && echo "all passed" || echo "$fails failed"
exit $fails

#!/usr/bin/env bash
# The Stop hook must ask for /clear at half the auto-compact window, repeat every further tenth, and reset once cleared.
# Run from anywhere: bash tests/dotnet-kit/context-test.sh
set -u
KIT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../../plugins/dotnet-kit/kit" && pwd)/kit.cs"
WORK="$(mktemp -d)"; trap 'rm -rf "$WORK"' EXIT
cd "$WORK" && git init -q && mkdir -p .claude || exit 1
echo '{"mode":"existing"}' > .claude/dotnet-kit.json
export CLAUDE_CODE_AUTO_COMPACT_WINDOW=300000
native() { if command -v cygpath >/dev/null 2>&1; then cygpath -w "$1" | sed 's/\\/\\\\/g'; else printf '%s' "$1"; fi; }
stop() { # context tokens -> hook output
  printf '{"type":"assistant","isSidechain":false,"message":{"model":"m","content":[{"type":"text","text":"\\"input_tokens\\":999999"}],"usage":{"input_tokens":2,"cache_creation_input_tokens":998,"cache_read_input_tokens":%s}}}\n{"type":"user"}\n' $(($1 - 1000)) >> t.jsonl
  printf '{"session_id":"s1","transcript_path":"%s","cwd":"%s"}' "$(native "$WORK/t.jsonl")" "$(native "$WORK")" | dotnet run --file "$KIT" -- context
}
fails=0
expect() { # label tokens nudge|quiet
  local out got=quiet; out="$(stop "$2" 2>&1)"; grep -q '"decision": *"block".*/clear' <<< "$out" && got=nudge; [ -n "$out" ] && [ $got = quiet ] && got="unexpected: $out"
  if [ "$got" = "$3" ]; then echo "ok   $1"; else echo "FAIL $1: $got"; fails=$((fails+1)); fi
}
expect "below half"            149000 quiet
expect "at half"               150000 nudge
expect "not again right away"  160000 quiet
expect "again a tenth later"   180000 nudge
expect "reset after compaction" 40000 quiet
expect "asks again"            155000 nudge
rm .claude/dotnet-kit.json
expect "inactive without setup" 250000 quiet

echo; [ $fails = 0 ] && echo "all passed" || echo "$fails failed"
exit $fails

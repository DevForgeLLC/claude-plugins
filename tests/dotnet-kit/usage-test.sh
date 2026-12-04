#!/usr/bin/env bash
# Tests `dotnet-kit usage` against hand-built session logs with hand-computed expected values.
# Run from anywhere: bash tests/dotnet-kit/usage-test.sh
set -u
KIT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../../plugins/dotnet-kit/kit" && pwd)/kit.cs"
WORK="$(mktemp -d)"
trap 'rm -rf "$WORK"' EXIT
REPO="$WORK/repo"; mkdir -p "$REPO" && git -C "$REPO" init -q
winpath() { if command -v cygpath >/dev/null 2>&1; then cygpath -w "$1"; else printf '%s' "$1"; fi; }
REPO_NATIVE="$(winpath "$REPO")"
ENC="$(printf '%s' "$REPO_NATIVE" | sed 's/[^A-Za-z0-9]/-/g')"
CWD_JSON="$(printf '%s' "$REPO_NATIVE" | sed 's/\\/\\\\/g')"
SEP="$( [ "$REPO_NATIVE" != "$REPO" ] && printf '\\\\' || printf '/')"
export CLAUDE_CONFIG_DIR="$WORK/config"
P="$CLAUDE_CONFIG_DIR/projects"
ts() { date -u -d "$1" +%Y-%m-%dT%H:%M:%S.000Z; }
T0="$(date -u -d '1 day ago' +%Y-%m-%dT%H:00:00Z)"
t() { ts "$T0 + $1"; }

asst() { # id model usage-json content-json time [cwd]
  printf '{"type":"assistant","cwd":"%s","timestamp":"%s","message":{"id":"%s","model":"%s","usage":%s,"content":%s}}\n' "${6:-$CWD_JSON}" "$5" "$1" "$2" "$3" "$4"
}
usage() { # in w5m w1h read out [speed]
  printf '{"input_tokens":%s,"cache_creation_input_tokens":%s,"cache_read_input_tokens":%s,"output_tokens":%s,"cache_creation":{"ephemeral_5m_input_tokens":%s,"ephemeral_1h_input_tokens":%s},"speed":"%s"}' "$1" $(($2+$3)) "$4" "$5" "$2" "$3" "${6:-standard}"
}
result() { # tool_use_id content-json time
  printf '{"type":"user","timestamp":"%s","message":{"role":"user","content":[{"type":"tool_result","tool_use_id":"%s","content":%s}]}}\n' "$3" "$1" "$2"
}
chars() { head -c "$1" /dev/zero | tr '\0' 'x'; }

S1=aaaaaaaa-1111-1111-1111-111111111111; S3=cccccccc-3333; S4=dddddddd-4444; S5=eeeeeeee-5555
mkdir -p "$P/$ENC/$S1/subagents"
{
  # m1 is logged as two lines (thinking, then a Read tool_use) repeating the same usage: counted once.
  asst m1 claude-opus-5-5 "$(usage 10 0 20000 0 100)" '[{"type":"thinking","thinking":""}]' "$(t '0 min')"
  asst m1 claude-opus-5-5 "$(usage 10 0 20000 0 100)" '[{"type":"tool_use","id":"tu1","name":"Read","input":{"file_path":"src/Orders/Order.cs"}}]' "$(t '0 min')"
  result tu1 "\"$(chars 4000)\"" "$(t '0 min')"
  # m2: an older log shape with no cache_creation breakdown: all writes count as 5-minute writes.
  printf '{"type":"assistant","timestamp":"%s","message":{"id":"m2","model":"claude-opus-5-5","usage":{"input_tokens":5,"cache_creation_input_tokens":1000,"cache_read_input_tokens":20000,"output_tokens":50},"content":[{"type":"tool_use","id":"tu2","name":"Bash","input":{"command":"cd /x && dotnet build -c Release"}}]}}\n' "$(t '1 min')"
  result tu2 "[{\"type\":\"text\",\"text\":\"$(chars 800)\"}]" "$(t '1 min')"
  printf '{"type":"user","timestamp":"%s","message":{"role":"user","content":"<command-name>/dotnet-kit:start</command-name>"}}\n' "$(t '1 min')"
  echo '{not json'
  asst m3 claude-opus-5-5 "$(usage 1 0 0 21000 10)" '[]' "$(t '2 min')"
  printf '{"type":"system","subtype":"compact_boundary","timestamp":"%s"}\n' "$(t '2 min')"
  # m4: first request after the compaction rewrites the cache; that's not a rebuild.
  asst m4 claude-opus-5-5 "$(usage 2 0 30000 0 20)" '[]' "$(t '3 min')"
  # m5: nearly three hours idle, then the cache is rewritten: a rebuild after an idle gap.
  asst m5 claude-opus-5-5 "$(usage 2 0 25000 5000 20)" '[]' "$(t '180 min')"
  asst m6 claude-opus-5-5 "$(usage 1000 0 0 0 1000 fast)" '[]' "$(t '181 min')"
  asst m7 claude-future-9 "$(usage 100 0 0 0 100)" '[]' "$(t '182 min')"
  printf '{"type":"ai-title","aiTitle":"Orders feature","sessionId":"%s"}\n' "$S1"
} > "$P/$ENC/$S1.jsonl"
{
  asst s1 claude-sonnet-5-5 "$(usage 3 0 10000 0 500)" '[]' "$(t '1 min')"
  # s2 reuses s1's cached prefix and caches 12k of new content: growth, not a rebuild.
  asst s2 claude-sonnet-5-5 "$(usage 3 0 12000 10000 100)" '[]' "$(t '2 min')"
} > "$P/$ENC/$S1/subagents/agent-1.jsonl"
echo '{"agentType":"dotnet-kit:implementer"}' > "$P/$ENC/$S1/subagents/agent-1.meta.json"
# No meta file: reported as "subagent". Haiku 5.5 over 100K prompt tokens is priced 5x.
asst h1 claude-haiku-5-5 "$(usage 0 0 0 150000 1000)" '[]' "$(t '1 min')" > "$P/$ENC/$S1/subagents/agent-2.jsonl"
# An old session: only in --all.
asst o1 claude-opus-5-5 "$(usage 0 0 0 0 500000)" '[]' "$(ts '2020-01-01 10:00')" > "$P/$ENC/$S5.jsonl"
touch -d '2020-01-01' "$P/$ENC/$S5.jsonl"
# A worktree of this repo: included.
mkdir -p "$P/$ENC--claude-worktrees-wt1"
asst w1 claude-opus-5-5 "$(usage 0 0 0 0 1000)" '[{"type":"tool_use","id":"tu9","name":"Skill","input":{"skill":"dotnet-kit:review"}}]' "$(t '5 min')" "${CWD_JSON}${SEP}.claude${SEP}worktrees${SEP}wt1" > "$P/$ENC--claude-worktrees-wt1/$S3.jsonl"
# A sibling repo whose name starts the same: excluded.
mkdir -p "$P/$ENC-website"
asst x1 claude-opus-5-5 "$(usage 0 0 0 0 1000000)" '[]' "$(t '5 min')" "${CWD_JSON}-website" > "$P/$ENC-website/$S4.jsonl"

fails=0
run() { (cd "$REPO" && dotnet run --file "$KIT" -- usage "$@" >/dev/null 2>"$WORK/err"; echo $? > "$WORK/code"); cat "$REPO/.claude/.state/usage.md" 2>/dev/null; }
expect() { # label report fragment
  if grep -qF -- "$3" <<< "$2"; then echo "ok   $1"; else echo "FAIL $1: missing: $3"; fails=$((fails+1)); fi
}
absent() {
  if grep -qF -- "$3" <<< "$2"; then echo "FAIL $1: unexpected: $3"; fails=$((fails+1)); else echo "ok   $1"; fi
}

# Hand-computed (opus-5-5: $4 in, $20 out, $0.20 read, 1h write $8, 5m write $5; sonnet-5-5: $2/$10/$0.10, 1h write $4):
#   m1 0.16204, m2 0.01002, m3 0.004404, m4 0.240408, m5 0.201408, m6 0.048 (fast 2x), m7 0 (unpriced)
#   s1 0.045006, s2 0.050006 (implementer 0.095012); h1 (1500+500)/1e6*5 = 0.01; w1 0.02; o1 10.00
R="$(run)"
expect "header (30 days)"     "$R" "2 sessions, 2 subagent runs, 11 model requests, \$0.79 at API prices."
expect "main cost"            "$R" "- Main sessions: \$0.69 (87%)"
expect "subagent cost"        "$R" "- Subagents: \$0.11 (13%)"
expect "opus requests"        "$R" "- claude-opus-5-5: \$0.69 (87%), 7 requests"
expect "sonnet"               "$R" "- claude-sonnet-5-5: \$0.10 (12%), 2 requests"
expect "haiku long prompt 5x" "$R" "- claude-haiku-5-5: \$0.01 (1%), 1 requests"
expect "unpriced listed"      "$R" "Unpriced (counted as \$0): claude-future-9."
expect "cache reads"          "$R" "- Cache reads: 206k"
expect "cache writes"         "$R" "- Cache writes: 98k"
expect "output"               "$R" "- Output (includes thinking): 4k"
expect "agent type from meta" "$R" "- dotnet-kit:implementer: 1 runs, \$0.10"
expect "agent without meta"   "$R" "- subagent: 1 runs, \$0.01"
expect "slash workflow"       "$R" "- start: 1 sessions, \$0.77"
expect "skill workflow"       "$R" "- review: 1 sessions, \$0.02"
expect "read carried"         "$R" "- Read *.cs: 1 calls, returned 1k (1k avg), carried 2k"
expect "bash after cd"        "$R" "- Bash dotnet build: 1 calls, returned 200 (200 avg), carried 200"
expect "rebuilds"             "$R" "- Cache rebuilds: 1 (\$0.20 in cache writes). After an idle gap longer than the cache lifetime: 1; other causes (model or effort change, edited history): 0."
expect "compactions"          "$R" "- Compactions: 1."
expect "title"                "$R" "\"Orders feature\": \$0.77, 7 requests, 2 subagents"
absent "sibling excluded"     "$R" "dddddddd"
absent "old excluded"         "$R" "eeeeeeee"

R="$(run --all)"
expect "all time"             "$R" "3 sessions, 2 subagent runs, 12 model requests, \$10.79 at API prices."
R="$(run --session cccc)"
expect "session filter"       "$R" "1 sessions, 0 subagent runs, 1 model requests, \$0.02 at API prices."
R="$(run --days 1000000)"
expect "huge --days"          "$R" "3 sessions, 2 subagent runs, 12 model requests"
(cd "$REPO" && dotnet run --file "$KIT" -- usage --days x >/dev/null 2>&1); code=$?
[ $code = 2 ] && echo "ok   bad args exit 2" || { echo "FAIL bad args: exit $code"; fails=$((fails+1)); }
out="$(cd "$REPO" && CLAUDE_CONFIG_DIR="$WORK/empty" dotnet run --file "$KIT" -- usage)"
expect "no logs"              "$out" "No Claude Code session logs found"

echo; [ $fails = 0 ] && echo "all passed" || echo "$fails failed"
exit $fails

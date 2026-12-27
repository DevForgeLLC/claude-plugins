#!/usr/bin/env bash
# The gate must run again when code changed (also in new, untracked files), not when it was only staged or committed,
# and must not blame the code for locked files or package advisories.
# Run from anywhere: bash tests/dotnet-kit/gate-rerun-test.sh
set -u
KIT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../../plugins/dotnet-kit/kit" && pwd)/kit.cs"
WORK="$(mktemp -d)"; trap 'rm -rf "$WORK"' EXIT
R="$WORK/app"; mkdir -p "$R/.claude" "$WORK/bin" && cd "$R" || exit 1
git init -q && git config user.email t@t && git config user.name t && git config core.autocrlf false
echo '{}' > .claude/dotnet-kit.json; printf 'bin/\nobj/\n.claude/.state/\n' > .gitignore
echo '<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup></Project>' > App.csproj
echo 'class A;' > A.cs; echo 'class B;' > B.cs
git add -A && git commit -qm init

# A fake `dotnet` for the gate's own calls: logs each build and replies with $WORK/reply (exit 1) when that exists.
REAL="$(command -v dotnet)"; dotnet build "$KIT" -v q >/dev/null 2>&1 &
mkdir "$WORK/fake" && cd "$WORK/fake" && cat > fake.cs <<'CS'
var work = Environment.GetEnvironmentVariable("FAKE_WORK")!;
if (args[0] != "build") return 0;
File.AppendAllText(Path.Combine(work, "builds"), "x");
var reply = Path.Combine(work, "reply");
if (!File.Exists(reply)) return 0;
Console.WriteLine(File.ReadAllText(reply));
if (File.Exists(Path.Combine(work, "once"))) File.Delete(reply);
return 1;
CS
echo '<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><AssemblyName>dotnet</AssemblyName><ImplicitUsings>enable</ImplicitUsings><RollForward>Major</RollForward></PropertyGroup></Project>' > fake.csproj
"$REAL" build -v q -o "$WORK/bin" >/dev/null 2>&1 || { echo "FAIL fake dotnet"; exit 1; }
wait
# The app's own exe, not `dotnet app.dll`: Windows looks for `dotnet` next to the running exe before PATH.
DLL="$(dotnet build "$KIT" -getProperty:TargetPath 2>/dev/null | tr -d '\r')"; APP="${DLL%.dll}"; [ -f "$APP" ] || APP="$APP.exe"
cd "$R" || exit 1
export FAKE_WORK="$(cygpath -m "$WORK" 2>/dev/null || echo "$WORK")" DOTNET_ROOT="$(dirname "$REAL")" CLAUDE_GATE_RETRY_SECONDS=0
gate() { rm -f "$WORK/builds"; OUT="$(echo '{"hook_event_name":"Stop"}' | PATH="$WORK/bin:$PATH" "$APP" gate)"; BUILDS=$(cat "$WORK/builds" 2>/dev/null | wc -c); }
fails=0
check() { if eval "$2"; then echo "ok   $1"; else echo "FAIL $1 (builds=$BUILDS out=$OUT)"; fails=$((fails+1)); fi; }

echo 'class A2;' > A.cs; echo 'class N;' > New.cs
gate; check "a change is checked" '[ $BUILDS = 1 ] && [ -z "$OUT" ]'
gate; check "the same code isn't checked twice" '[ $BUILDS = 0 ]'
echo 'class N2;' > New.cs
gate; check "an edit in an untracked file is checked" '[ $BUILDS = 1 ]'
git add -A; gate; check "staging doesn't check again" '[ $BUILDS = 0 ]'
git reset -q
git add A.cs && git commit -qm part; gate; check "committing part of it doesn't check again" '[ $BUILDS = 0 ]'
git rm -q --cached B.cs; rm B.cs; gate; check "a deletion is checked" '[ $BUILDS = 1 ]'

LOCK="CSC : error CS2012: Cannot open 'obj/App.dll' for writing -- The process cannot access the file because it is being used by another process."
echo 'class A3;' > A.cs; echo "$LOCK" > "$WORK/reply"; touch "$WORK/once"
gate; check "a short lock is retried" '[ $BUILDS = 2 ] && [ -z "$OUT" ]'
rm "$WORK/once"; echo 'class A4;' > A.cs; echo "$LOCK" > "$WORK/reply"
gate; check "a lasting lock is reported, not blamed on the code" '[[ "$OUT" == *"Not checked"* && "$OUT" != *decision* ]]'
gate; check "a lock never counts as a pass" '[ $BUILDS = 2 ]'
echo "App.csproj : error NU1903: Warning As Error: Package 'X' 1.0.0 has a known high severity vulnerability" > "$WORK/reply"
gate; check "a package advisory goes to the user" '[[ "$OUT" == *"Not checked"* && "$OUT" != *decision* ]]'
printf '%s\nA.cs(1,1): error CS1002: ; expected\n' "$LOCK" > "$WORK/reply"
gate; check "a code error still blocks" '[[ "$OUT" == *decision*CS1002* ]]'

# A subagent whose folder is the main checkout but whose work is in a worktree.
rm -f "$WORK/reply"; git add -A; git commit -qm rest; git branch -M main; git worktree add -q -b card .claude/worktrees/S1
sub() { rm -f "$WORK/builds"; OUT="$(echo "{\"hook_event_name\":\"SubagentStop\",\"agent_transcript_path\":\"$FAKE_WORK/agent.jsonl\"}" | PATH="$WORK/bin:$PATH" "$APP" gate)"; BUILDS=$(cat "$WORK/builds" 2>/dev/null | wc -c); }
said() { echo "{\"type\":\"assistant\",\"message\":{\"content\":[{\"type\":\"tool_use\",\"name\":\"$1\",\"input\":{\"$2\":\"$3\"}}]}}" > "$WORK/agent.jsonl"; }
W=.claude/worktrees/S1; echo 'class W;' > $W/W.cs
said Read file_path 'C:\\app\\.claude\\worktrees\\S1\\W.cs'; sub; check "reading a worktree doesn't check it" '[ $BUILDS = 0 ]'
said Bash command "cd /c/app/.claude/worktrees/S10 && ls"; sub; check "a similar worktree name doesn't match" '[ $BUILDS = 0 ]'
said Edit file_path 'C:\\app\\.claude\\worktrees\\S1\\W.cs'; sub; check "an edited worktree is checked" '[ $BUILDS = 1 ] && [ -f $W/.claude/.state/gate-pass ]'
(cd $W && git add -A && git commit -qm w); sub; check "committing checked work doesn't check again" '[ $BUILDS = 0 ]'
(cd $W && echo 'class W2;' > W.cs && git commit -qam w2); said Bash command "cd /c/app/$W && git commit -m w2"
echo 'W.cs(1,1): error CS1002: ; expected' > "$WORK/reply"; sub; check "unchecked commits in a worktree are checked" '[[ "$OUT" == *decision*CS1002* ]]'

pre() { echo "{\"tool_name\":\"Read\",\"cwd\":\"$(pwd -W 2>/dev/null || pwd)\",\"tool_input\":{\"file_path\":\"$(pwd -W 2>/dev/null || pwd)/$1\"}}" | "$APP" pre-tool; }
mkdir -p .claude/.state/review; yes 'a line that is long enough to count' | head -1500 | tee big.txt > .claude/.state/review/diff.patch
check "a big file read is refused" '[[ "$(pre big.txt)" == *deny* ]]'
check "reviewers may read the review bundle" '[ -z "$(pre .claude/.state/review/diff.patch)" ]'

echo; [ $fails = 0 ] && echo "all passed" || echo "$fails failed"
exit $fails

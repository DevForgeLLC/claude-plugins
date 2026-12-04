#!/usr/bin/env bash
# review-bundle must handle untracked files (no '\r' left in git paths on Windows), and the gate must run
# `dotnet test` on each test project in the solution, not on the solution (multi-head Uno/MAUI apps break that).
# Run from anywhere: bash tests/dotnet-kit/solution-test.sh
set -u
KIT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../../plugins/dotnet-kit/kit" && pwd)/kit.cs"
WORK="${KEEP:-$(mktemp -d)}"; [ -n "${KEEP:-}" ] || trap 'rm -rf "$WORK"' EXIT
R="$WORK/app"; mkdir -p "$R" && cd "$R" || exit 1
git init -q && git config user.email t@t && git config user.name t
dotnet new classlib -o Lib -n Lib >/dev/null 2>&1 || { echo "FAIL dotnet new classlib"; exit 1; }
dotnet new xunit -o Lib.Tests -n Lib.Tests >/dev/null 2>&1 || { echo "FAIL dotnet new xunit"; exit 1; }
dotnet new xunit -o Stray.Tests -n Stray.Tests >/dev/null 2>&1 || { echo "FAIL dotnet new xunit"; exit 1; }
printf '<Solution>\n  <Project Path="Lib/Lib.csproj" />\n  <Project Path="Lib.Tests/Lib.Tests.csproj" />\n</Solution>\n' > App.slnx
mkdir -p .claude && echo '{}' > .claude/dotnet-kit.json
printf 'bin/\nobj/\n' > .gitignore
git add -A && git commit -qm init
kit() { dotnet run --file "$KIT" -- "$@"; }
fails=0
check() { if eval "$2"; then echo "ok   $1"; else echo "FAIL $1"; fails=$((fails+1)); fi; }

printf 'namespace Lib;\npublic class Added { }\n' > Lib/Added.cs
printf 'namespace Lib;\npublic class Class1 { }\n' > Lib/Class1.cs  # LF file: git warns about CRLF where autocrlf is on
kit review-bundle HEAD >/dev/null 2>&1
check "review-bundle handles an untracked file" 'grep -qx "Lib/Added.cs" .claude/.state/review/files.txt'
check "no carriage returns in the bundle" '! grep -q $'"'"'\r'"'"' .claude/.state/review/files.txt'
check "no git warnings in the bundle" '! grep -q "^warning:" .claude/.state/review/files.txt .claude/.state/review/diff.patch'

echo "{\"hook_event_name\":\"Stop\",\"cwd\":\"$(pwd -W 2>/dev/null || pwd)\"}" | kit gate >/dev/null
check "gate passed" '[ -f .claude/.state/gate-pass ]'
check "gate tested the solution's test project" 'grep -q "Lib.Tests" .claude/.state/last-dotnet.log'
check "gate skipped the test project outside the solution" '! grep -q "Stray.Tests" .claude/.state/last-dotnet.log'

echo; [ $fails = 0 ] && echo "all passed" || echo "$fails failed"
exit $fails

#!/usr/bin/env bash
# The Stop gate must not fire on .claude/ files and must only reformat C# files that changed.
# Run from anywhere: bash tests/dotnet-kit/gate-format-test.sh
set -u
KIT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../../plugins/dotnet-kit/kit" && pwd)/kit.cs"
WORK="${KEEP:-$(mktemp -d)}"; [ -n "${KEEP:-}" ] || trap 'rm -rf "$WORK"' EXIT
R="$WORK/app"; mkdir -p "$R" && cd "$R" || exit 1
git init -q && git config user.email t@t && git config user.name t
dotnet new classlib -o Lib -n Lib >/dev/null 2>&1 || { echo "FAIL dotnet new"; exit 1; }
printf 'namespace Lib;\npublic class Untouched { public int[] A() => new[]{ 1,2 }; }\n' > Lib/Untouched.cs
printf 'namespace Lib;\npublic class Edited { public int B() => 1; }\n' > Lib/Edited.cs
mkdir -p .claude && echo '{}' > .claude/dotnet-kit.json
printf 'bin/\nobj/\n' > .gitignore
git add -A && git commit -qm init
dotnet build Lib -v q >/dev/null 2>&1
gate() { echo "{\"hook_event_name\":\"Stop\",\"cwd\":\"$(pwd -W 2>/dev/null || pwd)\"}" | dotnet run --file "$KIT" -- gate; }
fails=0
check() { if eval "$2"; then echo "ok   $1"; else echo "FAIL $1"; fails=$((fails+1)); fi; }

echo '{"permissions":{}}' > .claude/settings.json
gate >/dev/null
check ".claude/ change doesn't trigger the gate" '[ -z "$(git status --porcelain -- "*.cs")" ] && [ ! -f .claude/.state/gate-pass ]'

printf 'namespace Lib;\npublic class Edited { public int B() =>  2; }\n' > Lib/Edited.cs
gate >/dev/null
check "changed file is formatted" 'grep -q "public int B() => 2;" Lib/Edited.cs'
check "untouched file is left alone" 'git diff --quiet -- Lib/Untouched.cs'
check "gate passed" '[ -f .claude/.state/gate-pass ]'

echo; [ $fails = 0 ] && echo "all passed" || echo "$fails failed"
exit $fails

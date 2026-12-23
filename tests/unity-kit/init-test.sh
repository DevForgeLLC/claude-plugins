#!/usr/bin/env bash
# init must add the Unity block to .gitignore once, whatever line endings the template and .gitignore have.
# Run from anywhere: bash tests/unity-kit/init-test.sh
set -u
SRC="$(cd "$(dirname "${BASH_SOURCE[0]}")/../../plugins/unity-kit" && pwd)"
WORK="$(mktemp -d)"; trap 'rm -rf "$WORK"' EXIT
fails=0
check() { if eval "$2"; then echo "ok   $1"; else echo "FAIL $1"; fails=$((fails+1)); fi; }
crlf() { sed -i 's/\r*$/\r/' "$1"; }
mkdir "$WORK/app" && cd "$WORK/app" && git init -q || exit 1
init() { bash "$WORK/kit/bin/unity-kit" init --mode new > /dev/null; }

for eol in lf crlf; do
  rm -rf "$WORK/kit" .gitignore; cp -r "$SRC" "$WORK/kit"
  sed -i 's/\r$//' "$WORK/kit/templates/gitignore"; [ $eol = lf ] || crlf "$WORK/kit/templates/gitignore"
  init; before="$(cksum < .gitignore)"
  check "$eol template: written with LF" 'grep -q "Ll.ibrary/" .gitignore && [ "$(tr -d "\r" < .gitignore | cksum)" = "$before" ]'
  init; check "$eol template: second run changes nothing" '[ "$(cksum < .gitignore)" = "$before" ]'
  crlf .gitignore; before="$(cksum < .gitignore)"
  init; check "$eol template: CRLF .gitignore is left alone" '[ "$(cksum < .gitignore)" = "$before" ]'
done

echo; [ $fails = 0 ] && echo "all passed" || echo "$fails failed"
exit $fails

#!/usr/bin/env bash
# 今のコミットを tower32 の作業フォルダへ差分だけ送って組み直す（tools/remote-arena.sh で 1 度作ってある前提。履歴の全部を固め直さない）。
set -euo pipefail
HOST=${HOST:-tower32}
TREE=$(basename "$(git rev-parse --show-toplevel)")
REMOTE_ROOT=$(bash "$(dirname "${BASH_SOURCE[0]}")/remote-root.sh" "$HOST")
R="$REMOTE_ROOT\\rt-arena-$TREE"; F=$(printf '%s' "$R" | tr '\\' '/')
BASE=$(ssh "$HOST" "cd /d $R\\src && git rev-parse HEAD" | tr -d '\r')
git merge-base --is-ancestor "$BASE" HEAD
if [ "$BASE" != "$(git rev-parse HEAD)" ]; then
  B=$(mktemp -u).bundle; git bundle create -q "$B" "$BASE..HEAD"; scp -q "$B" "$HOST:$F/step.bundle"; rm -f "$B"
  ssh "$HOST" "cd /d $R\\src && git fetch -q ..\\step.bundle HEAD && git checkout -q -f --detach FETCH_HEAD"
fi
ssh "$HOST" "cd /d $R\\src && dotnet build games\\MiniRing.Arena -c Release -nologo -v q > $R\\build.log 2>&1 && git log --oneline -1 || type $R\\build.log" < /dev/null

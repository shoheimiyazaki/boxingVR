#!/usr/bin/env bash
# 今のコミットを tower32 の作業フォルダ（tools/remote-arena.sh と同じ rt-arena-<ツリー>）へ送って組み直す。
set -euo pipefail
. "$(dirname "${BASH_SOURCE[0]}")/remote-lib.sh"
HOST=${HOST:-tower32}
REMOTE_ROOT=$(rt_root "$HOST")
R="$REMOTE_ROOT\\rt-arena-$(rt_tree)"
SHA=$(rt_send "$HOST" "$REMOTE_ROOT" HEAD)
ssh "$HOST" "if not exist $R\\src\\.git git init -q $R\\src" < /dev/null
ssh "$HOST" "cd /d $R\\src && git fetch -q $REMOTE_ROOT\\rt-store.git +refs/sent/$SHA:refs/rt/incoming && git checkout -q -f --detach refs/rt/incoming" < /dev/null
ssh "$HOST" "cd /d $R\\src && dotnet build games\\MiniRing.Arena -c Release -nologo -v q > $R\\build.log 2>&1 && git log --oneline -1 || type $R\\build.log" < /dev/null

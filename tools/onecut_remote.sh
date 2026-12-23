#!/usr/bin/env bash
# 条件の列（onecut --jobs のファイル）を tower32 で回して CSV を持ち帰る。先に tools/remote-arena.sh で今のコミットを組んでおく（この道具は組み直さない）。
#   bash tools/onecut_remote.sh <jobs.txt> <out.csv> [ほかの引数…]
set -euo pipefail
JOBS=$1; OUT=$2; shift 2
HOST=${HOST:-tower32}
TAG=onecut-$$ # 同時に回しても混ざらないように、ファイルの名前を分ける
TREE=$(basename "$(git rev-parse --show-toplevel)")
REMOTE_ROOT=$(bash "$(dirname "${BASH_SOURCE[0]}")/remote-root.sh" "$HOST")
R="$REMOTE_ROOT\\rt-arena-$TREE"; F=$(printf '%s' "$R" | tr '\\' '/')
bash "$(dirname "$0")/wait_perf.sh" "$HOST"
scp -q "$JOBS" "$HOST:$F/$TAG.txt"
ssh -o ServerAliveInterval=30 "$HOST" "cd /d $R\\src && dotnet games\\MiniRing.Arena\\bin\\Release\\net10.0\\miniring-arena.dll onecut --char ${CHAR:-jin} --jobs $R\\$TAG.txt --out $R\\$TAG.csv --parallel 28 $* > $R\\$TAG.log 2>&1 & type $R\\$TAG.log" < /dev/null | tail -1
scp -q "$HOST:$F/$TAG.csv" "$OUT"
ssh "$HOST" "del $R\\$TAG.*" < /dev/null

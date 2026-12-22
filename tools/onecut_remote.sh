#!/usr/bin/env bash
# 条件の列（onecut --jobs のファイル）を tower32 で回して CSV を持ち帰る。先に tools/remote-arena.sh で今のコミットを組んでおく（この道具は組み直さない）。
#   bash tools/onecut_remote.sh <jobs.txt> <out.csv> [ほかの引数…]
set -euo pipefail
JOBS=$1; OUT=$2; shift 2
HOST=${HOST:-tower32}
TREE=$(basename "$(git rev-parse --show-toplevel)")
HOME_WIN=$(ssh "$HOST" "echo %USERPROFILE%" | tr -d '\r')
R="$HOME_WIN\\repos\\rt-arena-$TREE"; F=$(printf '%s' "$R" | tr '\\' '/')
scp -q "$JOBS" "$HOST:$F/jobs.txt"
ssh -o ServerAliveInterval=30 "$HOST" "cd /d $R\\src && dotnet games\\MiniRing.Arena\\bin\\Release\\net10.0\\miniring-arena.dll onecut --char ${CHAR:-jin} --jobs $R\\jobs.txt --out $R\\onecut.csv --parallel 28 $* > $R\\onecut.log 2>&1 & type $R\\onecut.log" < /dev/null | tail -1
scp -q "$HOST:$F/onecut.csv" "$OUT"

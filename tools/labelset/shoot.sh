#!/usr/bin/env bash
# 1 試合を見た目だけの動画（--blind 1: 右下の脳の経路を出さない）と台帳つきで撮る。リポジトリの根で、先にビルドしておく:
#   bash tools/labelset/shoot.sh <ラベルの場所> 赤-青-種 秒 [重ねる教育の JSON]
# 秒は選んだ打ちが当たる時刻より少し後（5 以上）。途中で止めてもそこまでの試合は同じ。
set -euo pipefail
M=$1; shift
IFS=- read r b s <<<"$1"
mkdir -p "$M/$1"
OV=${3:+--overlay $3}
dotnet run --project games/MiniRing.Arena -c Release --no-build -- weaponexcitement --only $r:$b --bouts 1 --seed $s --seconds $2 $OV --events 1 --blind 1 --ledger "$M/$1" --video "$M/$1/$1.mp4" > "$M/$1/run.log" 2>&1

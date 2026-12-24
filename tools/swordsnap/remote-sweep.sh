#!/usr/bin/env bash
# 剣の折れの測定: この枝の Release ビルドを tower32 へ送り、VFC の 2 ラウンドの試合を組 × 種で並列に回して、折れの年表（*.snaps.tsv）を持って帰る。
#
#   bash tools/swordsnap/remote-sweep.sh <名前> <持ち帰る先> [組] [種] [並列]
#
# 先に dotnet build games/MiniRing.Arena -c Release。まとめは py -3 tools/swordsnap/tally.py <先>。リモートの置き場 ss-snap\<名前> は終わったら消す。
set -euo pipefail
NAME=${1:?名前}; DEST=${2:?持ち帰る先}
PAIRS=${3:-edgar:konrad,jin:edgar,konrad:jin,daichi:sean}
SEEDS=${4:-21,22,23,24,25,26,27,28,101,102,103,104,105,106,107,108}
JOBS=${5:-10}
HOST=tower32
HERE=$(dirname "${BASH_SOURCE[0]}")
R="$(bash "$HERE/../remote-root.sh" $HOST)\\ss-snap\\$NAME"
ssh $HOST "if not exist $R\\exe mkdir $R\\exe"
trap 'ssh $HOST "rmdir /s /q $R" || true' EXIT
tar -C "$HERE/../../games/MiniRing.Arena/bin/Release/net10.0" -cf - . | ssh $HOST "tar -xf - -C $R\\exe"
scp -q "$HERE/sweep.ps1" "$HOST:${R//\\//}/sweep.ps1"
ssh -o ServerAliveInterval=30 $HOST "powershell -NoProfile -ExecutionPolicy Bypass -File $R\\sweep.ps1 -Exe $R\\exe\\miniring-arena.exe -Out $R\\out -Pairs $PAIRS -Seeds $SEEDS -Jobs $JOBS" < /dev/null
mkdir -p "$DEST"
ssh $HOST "tar -cf - -C $R\\out ." < /dev/null | tar -C "$DEST" -xf -

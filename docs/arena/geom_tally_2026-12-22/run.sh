#!/usr/bin/env bash
# §31.3 と同じ 288 試合（jin・konrad・edgar、16 × 3 組 × 種 9001・9101・9201、u1 あり / なし、60 秒）を、刃の軌道の幾何と守りの台帳つきで撮る（tower32）。
# 生の記録は vgv-media/defense-observability/geom288/<案>/g-<案>-<種>/ へ。読むのは tools/swinggeom/survey.py（手元。tower32 には numpy が無い）。
set -euo pipefail
D=docs/arena/geom_tally_2026-12-22
U=docs/arena/u1_match_2026-12-21
R='C:\Users\Miyazaki\repos\rt-arena-defense-observability'
M=E:/repos/ClaudeProjects/vgv-media/defense-observability/geom288
REV=${1:-HEAD}
for CASE in off u1; do
  OVER=""; [ $CASE = u1 ] && OVER="--overlay $U/u1_only.json"
  for S in 9001 9101 9201; do
    N=g-$CASE-$S
    bash tools/remote-arena.sh $D/wex_${CASE}_$S.md --host tower32 --rev $REV -- weaponexcitement --chars jin,konrad,edgar --bouts 16 --seconds 60 --seed $S --events 1 --parallel 12 $OVER --ledger "$R\\$N" --geom "$R\\$N"
    ssh tower32 "cd repos\\rt-arena-defense-observability && tar -czf $N.tgz $N"
    mkdir -p $M/$CASE
    scp -q "tower32:repos/rt-arena-defense-observability/$N.tgz" $M/$CASE/
    (cd $M/$CASE && tar -xzf $N.tgz && rm $N.tgz)   # tar -f に E:/ を渡すとホスト名と読まれる
    echo "$N $(ls $M/$CASE/$N/*.geom.jsonl | wc -l) $(du -sh $M/$CASE/$N | cut -f1)"
  done
done

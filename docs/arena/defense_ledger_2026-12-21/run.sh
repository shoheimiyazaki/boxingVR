#!/usr/bin/env bash
# §29 と同じ 144 試合（jin・konrad・edgar の総当たり 16 × 3 組 × 種 9001・9101・9201、u1 あり / なし）を、守りの台帳つきで回す（tower32）。
# 台帳（jsonl）は vgv-media/defense-observability/ledger-<案>-<種>/ へ持ち帰る。集計は summary.md。
set -euo pipefail
D=docs/arena/defense_ledger_2026-12-21
U=docs/arena/u1_match_2026-12-21
R='C:\Users\Miyazaki\repos\rt-arena-defense-observability'
M=E:/repos/ClaudeProjects/vgv-media/defense-observability
for CASE in u1 off; do
  OVER=""; [ $CASE = u1 ] && OVER="--overlay $U/u1_only.json"
  for S in 9001 9101 9201; do
    bash tools/remote-arena.sh $D/wex_${CASE}_$S.md --host tower32 -- weaponexcitement --chars jin,konrad,edgar --bouts 16 --seconds 60 --seed $S --events 1 --parallel 12 $OVER --ledger "$R\\ledger-$CASE-$S" --ledger-every 2
    mkdir -p $M/ledger-$CASE-$S
    scp -q "tower32:repos/rt-arena-defense-observability/ledger-$CASE-$S/*" $M/ledger-$CASE-$S/
    cp $M/ledger-$CASE-$S/summary.md $D/summary_${CASE}_$S.md
  done
done

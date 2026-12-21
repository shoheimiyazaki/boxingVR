#!/usr/bin/env bash
# u1 の構えが決着の打ちのときに発動していたかを測り直す（run.sh の weaponexcitement だけ。出力は wex2_*）。
set -u
D=docs/arena/u1_match_2026-12-21
for S in 9001 9101 9201; do
  bash tools/remote-arena.sh $D/wex2_off_$S.md --host tower32 -- weaponexcitement --chars jin,konrad,edgar --bouts 16 --seconds 60 --seed $S --events 1 --parallel 12
  bash tools/remote-arena.sh $D/wex2_u1_$S.md --host tower32 -- weaponexcitement --chars jin,konrad,edgar --bouts 16 --seconds 60 --seed $S --events 1 --parallel 12 --overlay $D/u1_only.json
done

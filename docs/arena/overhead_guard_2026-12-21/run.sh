#!/usr/bin/env bash
# 頭へ上から決まる打ちの比べ（weaponexcitement、jin・konrad・edgar の総当たり 16 × 3 組、種 9001・9101・9201）。
# 基準の u1 なしは docs/arena/u1_match_2026-12-21/wex4_u1_*.md の仲間（wex3_off_*）を使う。
D=docs/arena/overhead_guard_2026-12-21
for C in c2_defense_only c1_u1_defense c3_u2d_defense c4_overhead_read_only; do
  for S in 9001 9101 9201; do
    bash tools/remote-arena.sh $D/${C}_$S.md --host tower32 -- weaponexcitement --chars jin,konrad,edgar --bouts 16 --seconds 60 --seed $S --events 1 --parallel 12 --overlay $D/$C.json
  done
done

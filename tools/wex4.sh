#!/usr/bin/env bash
# 4 構成 × 種 701〜704 の weaponexcitement を tower32 で順に回す（docs/WEAPON_DEFENSE.md 14.x）
cd "$(git rev-parse --show-toplevel)"
for cfg in ${CFGS:-A_ts_only B_ts_stance C_ts_margin D_all}; do
  ov=""; [ "$cfg" != D_all ] && ov="--overlay docs/arena/defense_overlays/cfg$cfg.json"
  for s in 701 702 703 704; do
    out=docs/arena/wex4_${cfg}_s$s.md
    [ -s "$out" ] && continue
    bash tools/remote-arena.sh "$out" -- weaponexcitement --chars jin,konrad,edgar,sean,daichi --bouts 8 --seconds 90 --seed $s --parallel 8 $ov
  done
done

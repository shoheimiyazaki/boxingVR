#!/usr/bin/env bash
# u1（上段の受けの構え）あり / なしの試合での比べ（統合役の指示 2026-12-21）。tower32 で順に回す。
set -u
D=docs/arena/u1_match_2026-12-21
for S in 9001 9101 9201; do
  bash tools/remote-arena.sh $D/wex_off_$S.md --host tower32 -- weaponexcitement --chars jin,konrad,edgar --bouts 16 --seconds 60 --seed $S --events 1 --parallel 12
  bash tools/remote-arena.sh $D/wex_u1_$S.md --host tower32 -- weaponexcitement --chars jin,konrad,edgar --bouts 16 --seconds 60 --seed $S --events 1 --parallel 12 --overlay $D/u1_only.json
done
for C in jin konrad edgar; do
  case $C in jin) OPP=konrad,edgar,sean,daichi;; konrad) OPP=jin,edgar,sean,daichi;; edgar) OPP=jin,konrad,sean,daichi;; esac
  bash tools/remote-arena.sh $D/conf_$C.txt --host tower32 -- educonfirm --a $D/chars/$C-off.json --b $D/chars/$C-u1.json --opponents $OPP --seeds 9101,9102,9103,9104 --seconds 60 --parallel 12 --label-a off --label-b u1 --log no
done

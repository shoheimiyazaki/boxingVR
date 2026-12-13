#!/usr/bin/env bash
cd "$(git rev-parse --show-toplevel)"
T="kesa,oberhau,zwerchhau,nuki-do,kiriage,unterhau,tsuki,stich"
for s in 101 301; do
  bash tools/remote-arena.sh docs/arena/guardlab_merge_katana_s$s.md -- guardlab --forms yes --compare cycle4margin --techniques $T --seeds 8 --seed $s --seconds 4.5 --parallel 8
  bash tools/remote-arena.sh docs/arena/guardlab_merge_shield_s$s.md -- guardlab --forms yes --compare cycle4margin --defender swordshield --techniques $T --seeds 8 --seed $s --seconds 4.5 --parallel 8
done

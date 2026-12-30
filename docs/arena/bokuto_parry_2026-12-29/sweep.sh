#!/usr/bin/env bash
# 4 人を 2 台に分けて同時に回す: sweep.sh <案の親> <名前> <種> <試合数> <相手> [run.py の引数…]
C=$1; N=$2; S=$3; B=$4; OPP=$5; shift 5
R=docs/arena/bokuto_styles_2026-12-29/run.py
one() { [ -d $C/$2 ] && py -3 $R run $C/$2 $N-$2 --host $1 --who $2 --opp $OPP --bouts $B --seed $S --workers $3 --bin bin-parry "${@:4}" 2>&1 | grep -aE 'xception|jsonl|rror' | cut -c1-300; }
(one desktop071 ren-kazama 15 "$@"; one desktop071 shun-nikaido 15 "$@") &
(one tower32 daichi-domon 28 "$@" & one tower32 toru-nagase 28 "$@" & wait) & wait

#!/usr/bin/env bash
# 5 人の案を 2 台に分けて同時に: sweepall.sh <案の親> <名前> <種> <相手> <試合数> [run.py の追加の引数...]
D=$(dirname "$0"); C=$1; N=$2; S=$3; O=$4; B=$5; shift 5
one() { h=$1; w=$2; shift 2; for i in $w; do [ -d $C/$i ] && py -3 $D/run.py run $C/$i $N-$i --host $h --who $i --opp $O --bouts $B --seed $S "$@" 2>&1 | grep -aE 'Exception|jsonl' | cut -c1-300; done; }
one desktop071 "${DT:-tsuyoshi-iwaki ren-kazama}" --workers 15 "$@" &
one tower32 "${TW:-daichi-domon toru-nagase shun-nikaido}" --workers 28 "$@" & wait

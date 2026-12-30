#!/usr/bin/env bash
# 4 人の案を desktop071 と tower32 に分けて同時に回す: sweep.sh <案の親> <名前> <種> <試合数> <相手A> <相手B> [ビルドの名前]。二階堂は相手で 2 つに割る。
C=$1; N=$2; S=$3; B=$4; OA=$5; OB=$6; BIN=${7:-bin-def}
R=docs/arena/bokuto_styles_2026-12-29/run.py
one() { [ -d $C/$2 ] && py -3 $R run $C/$2 $N$5-$2 --host $1 --who $2 --opp $3 --bouts $B --seed $S --workers $4 --bin $BIN 2>&1 | grep -aE 'xception|jsonl|rror' | cut -c1-300; }
(one desktop071 ren-kazama $OA,$OB 15; one desktop071 shun-nikaido $OA 15 a) &
(one tower32 daichi-domon $OA,$OB 28; one tower32 toru-nagase $OA,$OB 28; one tower32 shun-nikaido $OB 28 b) & wait

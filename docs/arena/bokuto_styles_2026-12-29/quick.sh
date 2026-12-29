#!/usr/bin/env bash
# 5 人の今の技を手元で少しだけ試す: quick.sh <出力> [相手] [試合数] [種]
D=$(dirname "$0"); O=$1; A="dotnet games/MiniRing.Arena/bin/Release/net10.0/miniring-arena.dll"; mkdir -p $O
py -3 $D/make.py --cands --out $O/c
for w in ${WHO:-tsuyoshi-iwaki ren-kazama daichi-domon toru-nagase shun-nikaido}; do ($A orgduel --org vkf --division open --who $w --opponents ${2:-ryo-nishikawa,haruki-miyagi} --cands $O/c/$w ${STILL:+--still yes} --bouts ${3:-1} --seed ${4:-1} --out $O/$w.jsonl > $O/$w.log 2>&1 || grep -a -m2 "xception\|rror:" $O/$w.log) & done; wait
for w in ${WHO:-tsuyoshi-iwaki ren-kazama daichi-domon toru-nagase shun-nikaido}; do py -3 $D/techs.py $O/$w.jsonl; done

#!/usr/bin/env bash
# 開始線で構えて待つ間に自分を傷めていないか: 始まって 15 秒の意識（vitals の csv）を 5 人で並べる。 selfhurt.sh <出力>
D=$(dirname "$0"); O=$1; mkdir -p $O; A="dotnet games/MiniRing.Arena/bin/Release/net10.0/miniring-arena.dll"
for w in ${WHO:-tsuyoshi-iwaki ren-kazama daichi-domon toru-nagase shun-nikaido}; do $A video --org vkf --tv on --red-char games/MiniRing.Arena/Ranking/fighters/$w.json --blue-char dongwook-park --seed ${SEED:-2} --render off --vitals $O/$w.csv --vitals-every 1 > $O/$w.log 2>&1 & done; wait
head -1 $O/*.csv | grep -a ',' | head -1
for w in ${WHO:-tsuyoshi-iwaki ren-kazama daichi-domon toru-nagase shun-nikaido}; do echo "== $w"; head -${N:-14} $O/$w.csv | tail -4; done

#!/usr/bin/env bash
# usage: run.sh <who> <host> <opponents>  — forecastaudit and educonfirm for racefc (base) and rd05/rd1/rd2
who=$1; host=$2; opp=$3; O=docs/arena/redecide_2026-12-19; C=docs/arena/cand/forecast
for v in racefc racefc-rd05 racefc-rd1 racefc-rd2; do
  bash tools/remote-arena.sh $O/fa_$who-$v.md --host $host -- forecastaudit --who $C/$who-$v --opponents $opp --seeds 101,102,103,104,105,106,107,108 --seconds 40 --strike-speed 10 > $O/log_fa_$who-$v.txt 2>&1
done
for v in racefc-rd05 racefc-rd1 racefc-rd2; do
  bash tools/remote-arena.sh $O/ec_$who-$v.md --host $host -- educonfirm --a $C/$who-racefc --b $C/$who-$v --opponents $opp --seeds 301,302,303,304,305,306,307,308 --seconds 40 > $O/log_ec_$who-$v.txt 2>&1
done

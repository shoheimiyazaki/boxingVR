#!/usr/bin/env bash
# 脚の数・歩容・結合の有無・乱れ・初期位相の種を総当たりして、1 行ずつの結果にする（docs/plans/GAIT_SPIKE.md の表）。
# 使い方: bash tools/gait-spike/matrix.sh > media_tmp/gait/matrix.txt
DLL="$(dirname "$0")/bin/Release/net10.0/GaitSpike.dll"
BASE="--Seconds 20 --Amp 0.10 --Lift 0.12 --Height 0.46 --PostureGain 1 --FootMass 1.5 --TorsoMass 20 --Freq 0.9 --HipForce 80 --KneeForce 80 --ServoSpeed 15"

run() {
  echo "### $*"
  dotnet "$DLL" multi $BASE "$@" | awk 'NR==1{print substr($0,1,220)} NR>=3{print}'
}

run --Legs 2 --Gait alt
run --Legs 4 --Gait alt
run --Legs 4 --Gait wave
run --Legs 4 --Gait pace
run --Legs 4 --Gait bound
run --Legs 6 --Gait alt
run --Legs 6 --Gait wave
run --Legs 6 --Gait pace
run --Legs 8 --Gait alt
run --Legs 8 --Gait wave
run --Legs 6 --Gait alt --Uncoupled true
run --Legs 6 --Gait alt --Push 60
run --Legs 6 --Gait alt --Seed 5
run --Legs 6 --Gait alt --Seed 9

#!/usr/bin/env bash
# Run the Arena `perf` scenes (docs/PERFORMANCE.md) on a quiet remote PC (default raytrek = the slowest PC the game is meant for, 2026-12-25) against HEAD of this tree
# (committed work only), and append the tables to a local markdown file.
#
#   bash tools/remote-perf.sh <out.md> [--host raytrek] [--rev <commit>] [--scenes "fist|--seconds 40 --seeds 1;katana|..."] [--budget no] [--rounds N] [--tries N] [--idle 2.0] [--env "NAME=value ..."]
#
# The default scenes are the ones docs/perf/budget.json has limits for (ring, weapons, six fighters, the five venues). When the
# measured commit contains that file, every scene is checked against it; the exit code is 3 when one is over budget (the guard
# the integrator runs before merging, docs/WORKFLOW.md §4) and 1 when a scene failed (checksum mismatch or crash).
#
# The default scenes warm up as the hosts do at start (--warm game = GameWarmup): without it the maxima are mostly first-time JIT.
# Each scene line runs in its own process (one seed per line keeps a crash or a mismatch to that line).
#
# Times are only comparable on the same machine with nothing else running (tests, leagues, CFD solvers). The commit is sent and built once;
# every scene then waits until the PC is idle, and the CPU time of every other process is sampled while it runs. A run during which they
# used more than one core is thrown away and repeated (--tries, default 8). A scene that never got a quiet run is written with a note and
# the exit code is 4 (3 if another, quiet scene was over budget): a pass or an over-budget result from such a run means nothing. --rounds N measures every scene N times (maxima vary).
# --idle S: the CPU seconds per 2 s the other processes may use and still count as idle (default 2.0 = one core). Raise it only for a steady
# load that cannot be removed (say so with the numbers); the value and the load seen are written under every table.
# --env: environment variables for the measured process (compare runtime settings such as DOTNET_TieredCompilation=0 on one build).
# Remote layout: <remote-root.sh>\rt-perf-<tree>\src (a clone used only by this script, detached at the sent commit).
set -euo pipefail

OUT=${1:?usage: remote-perf.sh <out.md> [--host H] [--scenes list]}
shift
HOST=raytrek
SCENES='fist|--seconds 40 --seeds 1 --warm game;katana|--seconds 40 --seeds 1 --warm game;katana|--seconds 40 --seeds 2 --warm game;katana|--seconds 40 --seeds 3 --warm game;vfc2|--seconds 90 --seeds 1 --warm game;vfc2|--seconds 90 --seeds 2 --warm game;royale|--seconds 30 --seeds 1 --warm game;fist|--seconds 30 --seeds 1 --venue building --warm game;fist|--seconds 30 --seeds 1 --venue press-factory --warm game;fist|--seconds 30 --seeds 1 --venue restaurant --warm game;fist|--seconds 30 --seeds 1 --venue demolition --warm game;fist|--seconds 30 --seeds 1 --venue station --warm game;katana|--seconds 30 --seeds 1 --venue restaurant --warm game'
BUDGET=yes
ROUNDS=1
TRIES=8
IDLE=2.0
ENVS=
REV=HEAD
while [ $# -gt 0 ]; do
  case "$1" in
    --host) HOST="$2"; shift 2 ;;
    --scenes) SCENES="$2"; shift 2 ;;
    --rev) REV="$2"; shift 2 ;;
    --budget) BUDGET="$2"; shift 2 ;;
    --rounds) ROUNDS="$2"; shift 2 ;;
    --tries) TRIES="$2"; shift 2 ;;
    --idle) IDLE="$2"; shift 2 ;;
    --env) ENVS="$2"; shift 2 ;;
    *) echo "unknown argument: $1" >&2; exit 2 ;;
  esac
done

REMOTE_ROOT=$(bash "$(dirname "${BASH_SOURCE[0]}")/remote-root.sh" "$HOST")
ROOT=$(git rev-parse --show-toplevel)
cd "$ROOT"
TREE=$(basename "$ROOT" | tr -c 'A-Za-z0-9_.\n-' '_')
REMOTE="$REMOTE_ROOT\\rt-perf-$TREE"
REMOTE_FWD=$(printf '%s' "$REMOTE" | tr '\\' '/')
WORK=$(mktemp -d)
trap 'rm -rf "$WORK"' EXIT
LIMITS=
if [ "$BUDGET" != no ] && git cat-file -e "$REV:docs/perf/budget.json" 2>/dev/null; then LIMITS=' --budget docs\perf\budget.json'; fi
[ "$BUDGET" != no ] && [ -z "$LIMITS" ] && echo "remote-perf: warning: $REV has no docs/perf/budget.json: nothing is checked against a budget" >&2
SEND=rt-send-$$; git branch -f "$SEND" "$REV" >/dev/null
git bundle create -q "$WORK/rt.bundle" "$SEND"
git branch -D "$SEND" >/dev/null
{
  echo '@echo off'
  echo "set R=$REMOTE"
  echo 'set DOTNET_CLI_UI_LANGUAGE=en'
  echo 'if not exist %R%\src\.git git init -q %R%\src'
  echo 'cd /d %R%\src || exit /b 3'
  echo "git fetch -q %R%\\rt.bundle +refs/heads/$SEND:refs/rt/incoming || exit /b 4"
  echo 'git checkout -q -f --detach refs/rt/incoming || exit /b 5'
  echo 'git clean -fdq'
  echo 'dotnet build games\MiniRing.Arena -c Release -nologo -v q -nodeReuse:false -p:UseSharedCompilation=false > %R%\build.log 2>&1 || exit /b 6'
  echo 'exit /b 0'
} | sed 's/$/\r/' > "$WORK/build.cmd"

# "<own arena processes> <CPU seconds the other processes used in 2 s> <the busiest of them>"
cat > "$WORK/others.ps1" <<PS
\$own = 'rt-perf-$TREE\\\\'
# The idle process and what this sampler itself costs (powershell, the WMI host) do not count.
function Get-All { Get-CimInstance Win32_Process | Where-Object { \$_.ProcessId -ne 0 -and \$_.Name -notin 'powershell.exe', 'WmiPrvSE.exe' } }
function Test-Own(\$p) { "\$(\$p.CommandLine) \$(\$p.ExecutablePath)" -match \$own }
\$before = @{}
Get-All | Where-Object { -not (Test-Own \$_) } | ForEach-Object { \$before[\$_.ProcessId] = \$_.KernelModeTime + \$_.UserModeTime }
Start-Sleep -Seconds 2
\$used = 0.0; \$mine = 0; \$most = 0.0; \$name = '-'
Get-All | ForEach-Object {
  if (Test-Own \$_) { if (\$_.Name -eq 'miniring-arena.exe') { \$mine++ } }
  else {
    \$cpu = \$_.KernelModeTime + \$_.UserModeTime - [double]\$before[\$_.ProcessId]
    \$used += \$cpu
    if (\$cpu -gt \$most) { \$most = \$cpu; \$name = \$_.Name -replace '\s', '_' }
  }
}
[string]::Format([Globalization.CultureInfo]::InvariantCulture, '{0} {1:F2} {2}:{3:F2}', \$mine, \$used / 1e7, \$name, \$most / 1e7)
PS

others() { ssh -o ConnectTimeout=20 "$HOST" "powershell -NoProfile -ExecutionPolicy Bypass -File $REMOTE\\others.ps1" < /dev/null 2>/dev/null | tr -d '\r' || true; }

# Wait until three samples in a row show the PC idle.
wait_idle() {
  local quiet=0 used
  while [ "$quiet" -lt 3 ]; do
    used=$(others | awk '{ print $2 }')
    if [ -n "$used" ] && awk -v u="$used" -v i="$IDLE" 'BEGIN { exit !(u <= i) }'; then quiet=$((quiet + 1)); else quiet=0; sleep 20; fi
  done
}

# One scene in its own process: 0 = kept, 4 = other work overlapped, 1 = failed. The table lands in $WORK/perf.md.
measure() {
  local scene=${1%%|*} args=${1#*|} run=0 samples worst busiest
  # Until the table of THIS scene arrives, the file says it failed (a failed transfer must not append the previous scene's table).
  printf 'FAILED %s %s transfer\n' "$scene" "$args" > "$WORK/perf.md"
  {
    echo '@echo off'
    echo "cd /d $REMOTE\\src || exit /b 9"
    echo "del /q $REMOTE\\perf.md 2>nul"
    for pair in $ENVS; do echo "set $pair"; done
    echo "games\\MiniRing.Arena\\bin\\Release\\net10.0\\miniring-arena.exe perf --render 1 --scene $scene $args$LIMITS --out $REMOTE\\perf.md > $REMOTE\\last.log 2>&1"
  } | sed 's/$/\r/' > "$WORK/scene.cmd"
  scp -q "$WORK/scene.cmd" "$HOST:$REMOTE_FWD/" || return 1
  : > "$WORK/others.txt"
  touch "$WORK/running"
  ( while [ -f "$WORK/running" ]; do others >> "$WORK/others.txt"; sleep 3; done ) &
  local sampler=$!
  ssh -o ServerAliveInterval=30 -o ServerAliveCountMax=10 "$HOST" "$REMOTE\\scene.cmd" < /dev/null || run=$?
  rm -f "$WORK/running"
  wait "$sampler" || true
  # 3 = over budget (the table says which); anything else but 0 is a failure (255 = the connection).
  if [ "$run" -ne 0 ] && [ "$run" -ne 3 ]; then
    printf 'FAILED %s %s exit %s\n' "$scene" "$args" "$run" > "$WORK/perf.md"
    ssh "$HOST" "type $REMOTE\\last.log" < /dev/null 2>/dev/null | tr -d '\r' | tail -20 >&2 || true
    return 1
  fi
  scp -q "$HOST:$REMOTE_FWD/perf.md" "$WORK/perf.md" || return 1
  read -r samples worst busiest < <(awk '$1 > 0 { n++; if ($2 > w) { w = $2; b = $3 } } END { printf "%d %.2f %s\n", n, w, b }' "$WORK/others.txt")
  printf '\n他のプロセスの CPU: 2 秒に最大 %s 秒（いちばん使った物 %s、%s 標本、上限 %s）。%s\n\n' "$worst" "$busiest" "$samples" "$IDLE" "${ENVS:+環境変数: $ENVS}" >> "$WORK/perf.md"
  if awk -v n="$samples" -v w="$worst" -v i="$IDLE" 'BEGIN { exit !(n == 0 || w > i) }'; then
    printf '**他の作業と重なった測定。時間は比べに使わない。**\n\n' >> "$WORK/perf.md"
    echo "remote-perf: others used $worst s of CPU in 2 s (limit $IDLE), most by $busiest" >&2
    return 4
  fi
}

ssh "$HOST" "if not exist $REMOTE mkdir $REMOTE" >/dev/null
scp -q "$WORK/build.cmd" "$WORK/rt.bundle" "$WORK/others.ps1" "$HOST:$REMOTE_FWD/"
echo "remote-perf: $(git rev-parse --short "$REV") on $HOST ($(date +%H:%M))" >&2
ssh -o ServerAliveInterval=30 -o ServerAliveCountMax=10 "$HOST" "$REMOTE\\build.cmd" < /dev/null || { echo "remote-perf: build.cmd failed on $HOST with exit $? (6 = build)" >&2; exit 1; }

FAILED=0; OVERLAPPED=0; OVER=0
IFS=';' read -ra LIST <<< "$SCENES"
for round in $(seq 1 "$ROUNDS"); do
  for item in "${LIST[@]}"; do
    for try in $(seq 1 "$TRIES"); do
      wait_idle
      rc=0; measure "$item" || rc=$?
      [ "$rc" -eq 0 ] && break
      echo "remote-perf: $item round $round try $try: $([ "$rc" -eq 4 ] && echo 'other work overlapped' || echo failed)" >&2
    done
    cat "$WORK/perf.md" >> "$OUT"
    echo "$(date +%H:%M) round $round $item"
    grep -E '^\| (\*\*)?物理|^\| 描画|^FAILED|予算超え|^予算|^\*\*他の作業' "$WORK/perf.md" || true
    case "$rc" in 0) ;; 4) OVERLAPPED=1 ;; *) FAILED=1 ;; esac
    if [ "$rc" -eq 0 ] && grep -q '予算超え' "$WORK/perf.md"; then OVER=1; fi
  done
done
[ "$FAILED" -eq 0 ] || exit 1
[ "$OVER" -eq 0 ] || exit 3
[ "$OVERLAPPED" -eq 0 ] || exit 4

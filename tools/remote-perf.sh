#!/usr/bin/env bash
# Run the Arena `perf` scenes (docs/PERFORMANCE.md) on a quiet remote PC (default tower32) against HEAD of this tree
# (committed work only), and append the tables to a local markdown file.
#
#   bash tools/remote-perf.sh <out.md> [--host tower32] [--rev <commit>] [--scenes "fist|--seconds 40 --seeds 1;katana|..."] [--budget no]
#
# The default scenes are the ones docs/perf/budget.json has limits for (ring, weapons, six fighters, the five venues). When the
# measured commit contains that file, every scene is checked against it; the exit code is 3 when one is over budget (the guard
# the integrator runs before merging, docs/WORKFLOW.md §4) and 1 when a scene failed (checksum mismatch or crash).
#
# The default scenes warm up as the hosts do at start (--warm game = GameWarmup): without it the maxima are mostly first-time JIT.
# Each scene line runs in its own process (one seed per line keeps a crash or a mismatch to that line).
#
# Times are only comparable on the same machine with nothing else running. While a scene runs, the CPU time of every other process there is
# sampled (tests, leagues, CFD solvers); when they used more than one core the output says so and the exit code is 4 (measure again:
# a pass or an over-budget result from such a run means nothing).
# Remote layout: <remote-root.sh>\rt-perf-<tree>\src (a clone used only by this script, detached at the sent commit).
set -euo pipefail

OUT=${1:?usage: remote-perf.sh <out.md> [--host H] [--scenes list]}
shift
HOST=tower32
SCENES='fist|--seconds 40 --seeds 1 --warm game;katana|--seconds 40 --seeds 1 --warm game;katana|--seconds 40 --seeds 2 --warm game;katana|--seconds 40 --seeds 3 --warm game;vfc2|--seconds 90 --seeds 1 --warm game;vfc2|--seconds 90 --seeds 2 --warm game;royale|--seconds 30 --seeds 1 --warm game;fist|--seconds 30 --seeds 1 --venue building --warm game;fist|--seconds 30 --seeds 1 --venue press-factory --warm game;fist|--seconds 30 --seeds 1 --venue restaurant --warm game;fist|--seconds 30 --seeds 1 --venue demolition --warm game;fist|--seconds 30 --seeds 1 --venue station --warm game;katana|--seconds 30 --seeds 1 --venue restaurant --warm game'
BUDGET=yes
REV=HEAD
while [ $# -gt 0 ]; do
  case "$1" in
    --host) HOST="$2"; shift 2 ;;
    --scenes) SCENES="$2"; shift 2 ;;
    --rev) REV="$2"; shift 2 ;;
    --budget) BUDGET="$2"; shift 2 ;;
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
  echo 'del /q %R%\perf.md 2>nul'
  echo 'dotnet build games\MiniRing.Arena -c Release -nologo -v q > %R%\build.log 2>&1 || exit /b 6'
  IFS=';' read -ra LIST <<< "$SCENES"
  for item in "${LIST[@]}"; do
    scene=${item%%|*}
    args=${item#*|}
    echo "games\\MiniRing.Arena\\bin\\Release\\net10.0\\miniring-arena.exe perf --render 1 --scene $scene $args$LIMITS --out %R%\\perf.md > %R%\\last.log 2>&1"
    echo 'set RC=%errorlevel%'
    # 3 = over budget (the table says which); anything else but 0 is a failure.
    echo "if not \"%RC%\"==\"0\" if not \"%RC%\"==\"3\" (echo FAILED $scene $args exit %RC% >> %R%\\perf.md & type %R%\\last.log >> %R%\\failed.log)"
  done
  echo 'exit /b 0'
} | sed 's/$/\r/' > "$WORK/run.cmd"

# "<own arena processes> <CPU seconds the other processes used in 2 s>"
cat > "$WORK/others.ps1" <<PS
\$own = 'rt-perf-$TREE\\\\'
# The idle process and what this sampler itself costs (powershell, the WMI host) do not count.
function Get-All { Get-CimInstance Win32_Process | Where-Object { \$_.ProcessId -ne 0 -and \$_.Name -notin 'powershell.exe', 'WmiPrvSE.exe' } }
function Test-Own(\$p) { "\$(\$p.CommandLine) \$(\$p.ExecutablePath)" -match \$own }
\$before = @{}
Get-All | Where-Object { -not (Test-Own \$_) } | ForEach-Object { \$before[\$_.ProcessId] = \$_.KernelModeTime + \$_.UserModeTime }
Start-Sleep -Seconds 2
\$used = 0.0; \$mine = 0
Get-All | ForEach-Object {
  if (Test-Own \$_) { if (\$_.Name -eq 'miniring-arena.exe') { \$mine++ } }
  else { \$used += \$_.KernelModeTime + \$_.UserModeTime - [double]\$before[\$_.ProcessId] }
}
[string]::Format([Globalization.CultureInfo]::InvariantCulture, '{0} {1:F2}', \$mine, \$used / 1e7)
PS

ssh "$HOST" "if not exist $REMOTE mkdir $REMOTE" >/dev/null
scp -q "$WORK/run.cmd" "$WORK/rt.bundle" "$WORK/others.ps1" "$HOST:$REMOTE_FWD/"
echo "remote-perf: $(git rev-parse --short "$REV") on $HOST ($(date +%H:%M))" >&2
touch "$WORK/running" "$WORK/others.txt"
(
  while [ -f "$WORK/running" ]; do
    ssh -o ConnectTimeout=20 "$HOST" "powershell -NoProfile -ExecutionPolicy Bypass -File $REMOTE\\others.ps1" < /dev/null 2>/dev/null | tr -d '\r' >> "$WORK/others.txt" || true
    sleep 3
  done
) &
SAMPLER=$!
RUN=0
ssh -o ServerAliveInterval=30 -o ServerAliveCountMax=10 "$HOST" "$REMOTE\\run.cmd" < /dev/null || RUN=$?
rm -f "$WORK/running"
wait "$SAMPLER" || true
[ "$RUN" -eq 0 ] || { echo "remote-perf: run.cmd failed on $HOST with exit $RUN (6 = build)" >&2; exit 1; }
# Only the samples taken while a scene ran count (the build of this script itself uses dotnet processes).
read -r SAMPLES WORST < <(awk '$1 > 0 { n++; if ($2 > w) w = $2 } END { printf "%d %.2f\n", n, w }' "$WORK/others.txt")
OVERLAP=$(awk -v n="$SAMPLES" -v w="$WORST" 'BEGIN { print (n == 0 || w > 2.0) ? "yes" : "no" }')
scp -q "$HOST:$REMOTE_FWD/perf.md" "$WORK/perf.md"
if [ "$OVERLAP" = yes ]; then
  printf '\n**他の作業と重なった測定（%s 標本、他のプロセスの CPU は 2 秒に最大 %s 秒）。時間は比べに使わない。**\n\n' "$SAMPLES" "$WORST" >> "$WORK/perf.md"
  echo "remote-perf: other work ran on $HOST while measuring (samples $SAMPLES, worst $WORST CPU s per 2 s): times are not comparable" >&2
fi
cat "$WORK/perf.md" >> "$OUT"
grep -E '^## perf|^\| 物理|^\| 描画|^FAILED|予算超え|^予算' "$WORK/perf.md"
if grep -q '^FAILED' "$WORK/perf.md"; then exit 1; fi
if [ "$OVERLAP" = yes ]; then exit 4; fi
if grep -q '予算超え' "$WORK/perf.md"; then exit 3; fi

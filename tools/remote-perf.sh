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
# Times are only comparable on the same machine with nothing else running (it warns when other dotnet processes run there).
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

ssh "$HOST" "if not exist $REMOTE mkdir $REMOTE" >/dev/null
scp -q "$WORK/run.cmd" "$WORK/rt.bundle" "$HOST:$REMOTE_FWD/"
BUSY=$(ssh "$HOST" 'tasklist /fo csv /nh' 2>/dev/null | grep -c '^"\(dotnet\|miniring-arena\)\.exe"' || true)
[ "${BUSY:-0}" -gt 0 ] && echo "remote-perf: warning: $BUSY dotnet / arena process(es) already run on $HOST: times are not comparable" >&2
echo "remote-perf: $(git rev-parse --short "$REV") on $HOST ($(date +%H:%M))" >&2
ssh -o ServerAliveInterval=30 -o ServerAliveCountMax=10 "$HOST" "$REMOTE\\run.cmd" < /dev/null
scp -q "$HOST:$REMOTE_FWD/perf.md" "$WORK/perf.md"
cat "$WORK/perf.md" >> "$OUT"
grep -E '^## perf|^\| 物理|^\| 描画|^FAILED|予算超え|^予算' "$WORK/perf.md"
if grep -q '^FAILED' "$WORK/perf.md"; then exit 1; fi
if grep -q '予算超え' "$WORK/perf.md"; then exit 3; fi

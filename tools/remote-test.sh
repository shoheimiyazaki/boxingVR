#!/usr/bin/env bash
# Run the test suite on a remote PC (default tower32, `ssh tower32`) against this working tree, and print a summary.
#
#   bash tools/remote-test.sh [all|fast|probe:<Name>|filter:<expr>] [--parallel N] [--host tower32|raytrek]
#
#   --host H        the ssh alias to run on. Default tower32 (2 x Xeon, 32 logical CPUs, 64 GB; kept free for tests
#                   so raytrek can run other jobs). raytrek (i7-11700K) is faster per core but often busy.
#   all (default)   everything except visual and probes (about an hour serially; under 5 min with 12 workers on tower32)
#   fast            the quick tier (no slow/visual/probe; about 1.5 min, mostly the build)
#   probe:<Name>    one probe class, e.g. probe:StaminaFeelProbe
#   filter:<expr>   any dotnet test filter
#   --parallel N    run test classes in parallel with N workers (MSTest ClassLevel). Default 12 for `all`, 0 (serial)
#                   otherwise. 2026-11-19: `all` with 12 workers gave the same results as serial (AGENT_DX_PLAN 段 2);
#                   the wall time is bounded by the slowest class (before 2026-11-20 CharacterSamenessTests at about
#                   4.5 min; it dropped its golden tables then), so more workers help little. Pass --parallel 0 to run serially.
#
# What it sends: the commit HEAD (tools/remote-lib.sh: only what the store of the remote PC lacks), the uncommitted
# diff (tracked files) and the untracked, non-ignored files. Remote layout (<remote-root.sh>\rt-<local tree folder name>-<slot 1..4>;
# a run takes the first free slot, so several can go at once):
#   remote-test\        a dedicated clone used only by this script (detached at the sent commit, then patched)
#   remote-test-in\     what was sent;   remote-test-out\  trx and the log of the last run
# Writes the trx to TestResults/remote/<time>.trx here and prints counts, failures and the slowest classes.
# Runs in the foreground for the whole test run; start it in the background from an agent.
set -euo pipefail
. "$(dirname "${BASH_SOURCE[0]}")/remote-lib.sh"

HOST=tower32
MODE=all
PARALLEL=
while [ $# -gt 0 ]; do
  case "$1" in
    --parallel) PARALLEL="$2"; shift 2 ;;
    --host) HOST="$2"; shift 2 ;;
    all|fast|probe:*|filter:*) MODE="$1"; shift ;;
    *) echo "unknown argument: $1" >&2; exit 2 ;;
  esac
done

case "$MODE" in
  all) FILTER='TestCategory!=visual&TestCategory!=Probe' ;;
  fast) FILTER='TestCategory!=slow&TestCategory!=visual&TestCategory!=Probe' ;;
  probe:*) FILTER="FullyQualifiedName~${MODE#probe:}" ;;
  filter:*) FILTER="${MODE#filter:}" ;;
esac
case "$FILTER" in *'"'*|*'%'*|*'^'*) echo "the filter must not contain \" % ^ (cmd.exe quoting)" >&2; exit 2 ;; esac
if [ -z "$PARALLEL" ]; then
  if [ "$MODE" = all ]; then PARALLEL=12; else PARALLEL=0; fi
fi
case "$PARALLEL" in *[!0-9]*) echo "--parallel takes a number" >&2; exit 2 ;; esac

cd "$(git rev-parse --show-toplevel)"
REMOTE_ROOT=$(rt_root "$HOST")
# 1. The commit goes to the store of the remote PC (only what it lacks), the run into a free slot of this tree (tools/remote-lib.sh).
SHA=$(rt_send "$HOST" "$REMOTE_ROOT" HEAD)
REMOTE=$(rt_take_slot "$HOST" "$REMOTE_ROOT")
REMOTE_FWD=$(printf '%s' "$REMOTE" | tr '\\' '/')
WORK=$(mktemp -d)
trap 'rm -rf "$WORK"; rt_free_slot "$HOST" "$REMOTE"' EXIT
rt_pack_uncommitted "$WORK"

# 2. The remote script (cmd.exe). Kept in a file so the filter's & and ! are not re-parsed by ssh.
{
  echo '@echo off'
  echo "set R=$REMOTE"
  echo 'set DOTNET_CLI_UI_LANGUAGE=en'
  echo 'if not exist %R%\remote-test-out mkdir %R%\remote-test-out'
  echo 'del /q %R%\remote-test-out\* 2>nul'
  echo 'if not exist %R%\remote-test\.git git init -q %R%\remote-test'
  echo 'cd /d %R%\remote-test || exit /b 3'
  rt_checkout_lines "$REMOTE_ROOT" "$SHA"
  rt_uncommitted_lines '%R%\remote-test-in'
  ARGS=''
  if [ "$PARALLEL" != 0 ]; then ARGS=" -- MSTest.Parallelize.Workers=$PARALLEL MSTest.Parallelize.Scope=ClassLevel"; fi
  echo "dotnet test tests\\MiniRing.Tests -c Release -nologo --filter \"$FILTER\" --logger \"trx;LogFileName=remote.trx\" --results-directory %R%\\remote-test-out$ARGS > %R%\\remote-test-out\\test.log 2>&1"
  echo 'set RC=%errorlevel%'
  echo 'echo dotnet test exit %RC% >> %R%\remote-test-out\test.log'
  echo 'exit /b %RC%'
} | sed 's/$/\r/' > "$WORK/run.cmd"

ssh "$HOST" "if exist $REMOTE\\remote-test-in rmdir /s /q $REMOTE\\remote-test-in & mkdir $REMOTE\\remote-test-in" >/dev/null
FILES=("$WORK/run.cmd" "$WORK/rt.patch")
[ -f "$WORK/rt-untracked.tar" ] && FILES+=("$WORK/rt-untracked.tar")
scp -q "${FILES[@]}" "$HOST:$REMOTE_FWD/remote-test-in/"

BUSY=$(ssh "$HOST" 'tasklist /fi "imagename eq dotnet.exe" /fo csv /nh' 2>/dev/null | grep -c '^"dotnet.exe"' || true)
if [ "${BUSY:-0}" -gt 0 ]; then
  echo "remote-test: warning: $BUSY dotnet process(es) already run on $HOST (other jobs?): tests compete for the CPU and times are not comparable" >&2
fi
echo "remote-test: if this ssh is killed, the run goes on over there: find the 'dotnet test ... remote.trx' process on $HOST and stop only it with taskkill /PID <pid> /T /F" >&2
echo "remote-test: $MODE on $HOST at $(git rev-parse --short HEAD)$( [ -s "$WORK/rt.patch" ] && echo ' + uncommitted diff')$( [ "$PARALLEL" != 0 ] && echo " parallel $PARALLEL") ($(date +%H:%M))" >&2
START=$(date +%s)
set +e
ssh -o ServerAliveInterval=30 -o ServerAliveCountMax=10 "$HOST" "$REMOTE\\remote-test-in\\run.cmd" < /dev/null
STATUS=$?
set -e
echo "remote-test: finished in $(( ($(date +%s) - START) / 60 )) min (remote script exit $STATUS; 1 = some test failed, 3-7 = setup step, 255 = ssh dropped)" >&2

mkdir -p TestResults/remote
STAMP=$(date +%Y%m%d-%H%M%S)
scp -q "$HOST:$REMOTE_FWD/remote-test-out/test.log" "TestResults/remote/$STAMP.log" || true
if ! scp -q "$HOST:$REMOTE_FWD/remote-test-out/remote.trx" "TestResults/remote/$STAMP.trx"; then
  echo "remote-test: no trx came back" >&2
  rt_show_log "TestResults/remote/$STAMP.log"
  exit 1
fi
set +e
PYTHONIOENCODING=utf-8 py -3 -I "$RT_LIB_DIR/trx-summary.py" "TestResults/remote/$STAMP.trx"
SUMMARY=$?
set -e
# A build failure or a crashed test host can leave a partial trx: fail if either side says so.
[ "$STATUS" = 0 ] && [ "$SUMMARY" = 0 ] || exit 1

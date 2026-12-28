#!/usr/bin/env bash
# Run `boutstat` (Arena) on a remote PC (default tower32) against this working tree: many seeds in parallel, so small effects can be judged
# (12 seeds = 48 player-matches have a standard deviation of 5-6 falls; 48 seeds x 2 pairs bring it to about 3).
#
#   bash tools/remote-boutstat.sh [--host tower32|raytrek] [--jobs N] [--out NAME] -- <boutstat arguments>
#
#   --jobs N       parallel matches on the remote (default 24)
#   --out NAME     local copy of the table: docs/arena/NAME.md (default media_tmp/remote-boutstat/<time>.md)
#   --             what follows goes to `boutstat` as is (no " % ^ & characters; they would be re-parsed by cmd.exe), e.g.
#                  -- --bodies pair --seeds 1,2,3,4,5,6,7,8,9,10,11,12 --seconds 60 --set StepSeconds=0.18
#                  (--jobs and --out of boutstat are set here. Do not pass them after --.)
# Sends what tools/remote-test.sh sends (HEAD, the uncommitted diff, the untracked files) and uses the same remote slots (tools/remote-lib.sh).
# Compare two runs on the same seeds with `py -3 tools/boutstat_paired.py a.md b.md` (paired difference per pair and seed).
set -euo pipefail
. "$(dirname "${BASH_SOURCE[0]}")/remote-lib.sh"

HOST=tower32
JOBS=24
OUT=
BOUTARGS=()
while [ $# -gt 0 ]; do
  case "$1" in
    --host) HOST="$2"; shift 2 ;;
    --jobs) JOBS="$2"; shift 2 ;;
    --out) OUT="$2"; shift 2 ;;
    --) shift; BOUTARGS=("$@"); break ;;
    *) echo "unknown argument: $1 (boutstat arguments go after --)" >&2; exit 2 ;;
  esac
done
case "$JOBS" in *[!0-9]*) echo "--jobs takes a number" >&2; exit 2 ;; esac
BOUTSTR="${BOUTARGS[*]:-}"
case "$BOUTSTR" in *'"'*|*'%'*|*'^'*|*'&'*|*'|'*|*'<'*|*'>'*) echo "boutstat arguments must not contain \" % ^ & | < > (cmd.exe quoting)" >&2; exit 2 ;; esac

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
  echo "dotnet run --project games\\MiniRing.Arena -c Release -- boutstat $BOUTSTR --jobs $JOBS --out %R%\\remote-test-out\\bout.md > %R%\\remote-test-out\\test.log 2>&1"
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
  echo "remote-boutstat: warning: $BUSY dotnet process(es) already run on $HOST (other jobs?): the run competes for the CPU" >&2
fi
echo "remote-boutstat: boutstat $BOUTSTR --jobs $JOBS on $HOST at $(git rev-parse --short HEAD)$( [ -s "$WORK/rt.patch" ] && echo ' + uncommitted diff') ($(date +%H:%M))" >&2
START=$(date +%s)
set +e
ssh -o ServerAliveInterval=30 -o ServerAliveCountMax=10 "$HOST" "$REMOTE\\remote-test-in\\run.cmd" < /dev/null
STATUS=$?
set -e
echo "remote-boutstat: finished in $(( ($(date +%s) - START) / 60 )) min (remote script exit $STATUS; 3-7 = setup step, 255 = ssh dropped)" >&2

mkdir -p media_tmp/remote-boutstat
STAMP=$(date +%Y%m%d-%H%M%S)
scp -q "$HOST:$REMOTE_FWD/remote-test-out/test.log" "media_tmp/remote-boutstat/$STAMP.log" || true
DEST="media_tmp/remote-boutstat/$STAMP.md"
[ -n "$OUT" ] && DEST="$OUT"
mkdir -p "$(dirname "$DEST")"
if ! scp -q "$HOST:$REMOTE_FWD/remote-test-out/bout.md" "$DEST"; then
  echo "remote-boutstat: no table came back" >&2
  rt_show_log "media_tmp/remote-boutstat/$STAMP.log"
  exit 1
fi
echo "remote-boutstat: table in $DEST (log media_tmp/remote-boutstat/$STAMP.log)" >&2
sed -n '/### 合計/,/胴の傾き/p' "$DEST" | grep '^| ' >&2 || true
[ "$STATUS" = 0 ]

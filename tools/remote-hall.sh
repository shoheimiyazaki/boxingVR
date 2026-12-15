#!/usr/bin/env bash
# Run one `hall` command (docs/plans/LADDER_PLAN.md) on a remote PC (default tower32) against the committed tree,
# then copy the hall folder and docs/arena/confirm.jsonl back over the local ones.
#
#   bash tools/remote-hall.sh <hall dir> [--host tower32] -- <hall subcommand and its arguments, without --dir>
#   bash tools/remote-hall.sh docs/arena/ladder/katana -- fill --bouts 8 --parallel 12
#
# The hall state travels in git: commit the hall folder (and any --fighter file) first, run, then review and commit what came back.
# Local edits to the hall folder or confirm.jsonl made while the remote run is going are overwritten.
set -euo pipefail

HALL=${1:?usage: remote-hall.sh <hall dir> [--host H] -- <hall args>}
shift
HOST=tower32
ARGS=
while [ $# -gt 0 ]; do
  case "$1" in
    --host) HOST="$2"; shift 2 ;;
    --) shift; ARGS="$*"; break ;;
    *) echo "unknown argument: $1" >&2; exit 2 ;;
  esac
done
[ -n "$ARGS" ] || { echo "give the hall subcommand after --" >&2; exit 2; }
ROOT=$(git rev-parse --show-toplevel)
cd "$ROOT"
if [ -n "$(git status --porcelain -- "$HALL")" ]; then
  echo "remote-hall: $HALL has uncommitted changes; commit them first (the remote runs the committed tree)" >&2
  exit 2
fi

REMOTE_HOME=$(ssh "$HOST" "echo %USERPROFILE%" | tr -d '\r')
TREE=$(basename "$ROOT" | tr -c 'A-Za-z0-9_.\n-' '_')
REMOTE="$REMOTE_HOME\\repos\\rt-hall-$TREE"
REMOTE_FWD=$(printf '%s' "$REMOTE" | tr '\\' '/')
HALL_WIN=$(printf '%s' "$HALL" | tr '/' '\\')
WORK=$(mktemp -d)
trap 'rm -rf "$WORK"' EXIT
SEND=rt-send-$$; git branch -f "$SEND" HEAD >/dev/null
git bundle create -q "$WORK/rt.bundle" "$SEND"
git branch -D "$SEND" >/dev/null
{
  echo '@echo off'
  echo "set R=$REMOTE"
  echo 'set DOTNET_CLI_UI_LANGUAGE=en'
  echo 'if not exist %R%\src\.git git init -q %R%\src'
  echo 'cd /d %R%\src || exit /b 3'
  echo "git fetch -q ..\\rt.bundle +refs/heads/$SEND:refs/rt/incoming || exit /b 4"
  echo 'git checkout -q -f --detach refs/rt/incoming || exit /b 5'
  echo 'git clean -fdq'
  echo 'dotnet build games\MiniRing.Arena -c Release -nologo -v q > %R%\build.log 2>&1 || exit /b 6'
  echo "dotnet games\\MiniRing.Arena\\bin\\Release\\net10.0\\miniring-arena.dll hall $ARGS --dir $HALL_WIN > %R%\\run.log 2> %R%\\err.log"
  echo 'exit /b 0'
} | sed 's/$/\r/' > "$WORK/run.cmd"

ssh "$HOST" "if not exist $REMOTE mkdir $REMOTE" >/dev/null
scp -q "$WORK/run.cmd" "$WORK/rt.bundle" "$HOST:$REMOTE_FWD/"
echo "remote-hall: $(git rev-parse --short HEAD) on $HOST ($(date +%H:%M)): hall $ARGS" >&2
ssh -o ServerAliveInterval=30 -o ServerAliveCountMax=10 "$HOST" "$REMOTE\\run.cmd" < /dev/null
scp -q "$HOST:$REMOTE_FWD/run.log" "$WORK/run.log"
scp -q "$HOST:$REMOTE_FWD/err.log" "$WORK/err.log" || true
grep -vE '^\s+\[[0-9]+/[0-9]+\]' "$WORK/err.log" >&2 || true
rm -rf "$HALL"
scp -q -r "$HOST:$REMOTE_FWD/src/$HALL" "$(dirname "$HALL")/"
scp -q "$HOST:$REMOTE_FWD/src/docs/arena/confirm.jsonl" docs/arena/confirm.jsonl
cat "$WORK/run.log"

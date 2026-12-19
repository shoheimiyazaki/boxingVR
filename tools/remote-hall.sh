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
    --) shift
        # keep arguments with spaces together for cmd (e.g. --note "a b")
        for a in "$@"; do case "$a" in *" "*) ARGS="$ARGS \"$a\"" ;; *) ARGS="$ARGS $a" ;; esac; done
        break ;;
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
SENT=$(git rev-parse HEAD)
SENT_CONFIRM=$(git show HEAD:docs/arena/confirm.jsonl | wc -l)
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
  echo 'del /q %R%\run.log %R%\err.log 2>nul'  # a failed build must not leave the last run's log to be shown as this one's
  echo 'dotnet build-server shutdown >nul 2>&1'
  echo 'dotnet build games\MiniRing.Arena -c Release -nologo -v q > %R%\build.log 2>&1 || exit /b 6'
  echo "dotnet games\\MiniRing.Arena\\bin\\Release\\net10.0\\miniring-arena.dll hall $ARGS --dir $HALL_WIN > %R%\\run.log 2> %R%\\err.log"
  echo 'exit /b %ERRORLEVEL%'
} | sed 's/$/\r/' > "$WORK/run.cmd"

ssh "$HOST" "if not exist $REMOTE mkdir $REMOTE" >/dev/null
scp -q "$WORK/run.cmd" "$WORK/rt.bundle" "$HOST:$REMOTE_FWD/"
echo "remote-hall: $(git rev-parse --short HEAD) on $HOST ($(date +%H:%M)): hall $ARGS" >&2
set +e
ssh -o ServerAliveInterval=30 -o ServerAliveCountMax=10 "$HOST" "$REMOTE\\run.cmd" < /dev/null
RC=$?
set -e
scp -q "$HOST:$REMOTE_FWD/run.log" "$WORK/run.log"
scp -q "$HOST:$REMOTE_FWD/err.log" "$WORK/err.log" || true
grep -vE '^\s+\[[0-9]+/[0-9]+\]' "$WORK/err.log" >&2 || true
cat "$WORK/run.log"
# 0 = done, 1 = a gate that did not pass (the hall state is still valid); anything else = the run failed: keep the local hall as it is
if [ "$RC" -ne 0 ] && [ "$RC" -ne 1 ]; then
  echo "remote-hall: the remote run failed (exit $RC); the local $HALL is left untouched" >&2
  exit "$RC"
fi
mkdir -p "$WORK/back"
scp -q -r "$HOST:$REMOTE_FWD/src/$HALL" "$WORK/back/"
scp -q "$HOST:$REMOTE_FWD/src/docs/arena/confirm.jsonl" "$WORK/confirm.jsonl"
# Lay the remote hall over the local one instead of replacing it: another run on another host (or local work) may have added files
# to the hall since this run was sent, and replacing the folder deleted them (2026-12-19: evo/ and brain/ were lost that way).
# Only files this run changed (differ from the sent commit, or are new) are copied: an unchanged file carries the sent state and
# would undo what happened locally meanwhile (2026-12-19: a training run's return reverted hall.json and bouts.jsonl past two gates).
BACK="$WORK/back/$(basename "$HALL")"
(cd "$BACK" && find . -type f) | while IFS= read -r f; do
  rel="${f#./}"
  if ! git show "$SENT:$HALL/$rel" 2>/dev/null | cmp -s - "$BACK/$rel"; then
    mkdir -p "$(dirname "$HALL/$rel")"
    cp "$BACK/$rel" "$HALL/$rel"
  fi
done
# confirm.jsonl is an append-only log: append only the lines this run added after the sent commit's copy.
tail -n +"$((SENT_CONFIRM + 1))" "$WORK/confirm.jsonl" >> docs/arena/confirm.jsonl
exit "$RC"

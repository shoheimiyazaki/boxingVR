#!/usr/bin/env bash
# Run one Arena command on a remote PC (default tower32) against the committed tree and copy one folder it wrote back.
#
#   bash tools/remote-league.sh <folder> [--host tower32] -- <arena command and its arguments>
#   bash tools/remote-league.sh league/ranking -- rankleague run --org all --workers 27
#
# <folder> is relative to the repository root and travels in git: commit it first. Files that came back overwrite the local ones; none are deleted.
# A failed run also brings back what it had finished, so a command that skips the bouts already in its record (rankleague run) goes on from there:
# commit the folder and run the same line again.
# Each folder has its own remote clone (repos\rt-league-<tree>-<folder>), so runs for different folders can go at the same time.
set -euo pipefail
FOLDER=${1:?usage: remote-league.sh <folder> [--host H] -- <arena args>}
shift
HOST=tower32
if [ "${1:-}" = "--host" ]; then HOST=$2; shift 2; fi
[ "${1:-}" = "--" ] && shift
ARGS="$*"
[ -n "$ARGS" ] || { echo "give the arena command after --" >&2; exit 2; }
cd "$(git rev-parse --show-toplevel)"
REMOTE_HOME=$(ssh "$HOST" "echo %USERPROFILE%" | tr -d '\r')
TAG=$(printf '%s-%s' "$(basename "$PWD")" "$FOLDER" | tr -c 'A-Za-z0-9_.-' '_')
REMOTE="$REMOTE_HOME\\repos\\rt-league-$TAG"
REMOTE_FWD=$(printf '%s' "$REMOTE" | tr '\\' '/')
WORK=$(mktemp -d)
trap 'rm -rf "$WORK"' EXIT
# Send only what the remote clone lacks: packing the whole history takes many minutes and gigabytes of memory on this PC.
# The parents of the commit it holds are left out (not the commit itself: an empty bundle is an error).
HELD=$(ssh "$HOST" "git -C $REMOTE\\src rev-parse --verify -q refs/rt/incoming 2>nul" < /dev/null | tr -d '\r' || true)
BASIS=()
if [ -n "$HELD" ] && git merge-base --is-ancestor "$HELD" HEAD 2>/dev/null; then
  while read -r parent; do BASIS+=("^$parent"); done < <(git rev-parse "$HELD^@")
fi
SEND=rt-send-$$; git branch -f "$SEND" HEAD >/dev/null
git bundle create -q "$WORK/rt.bundle" "$SEND" "${BASIS[@]}"
echo "remote-league: bundle $(du -k "$WORK/rt.bundle" | cut -f1) KB (the remote holds ${HELD:-nothing})" >&2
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
  echo 'del /q %R%\run.log %R%\err.log 2>nul'
  echo 'dotnet build games\MiniRing.Arena -c Release -nologo -v q > %R%\build.log 2>&1 || exit /b 6'
  echo "dotnet games\\MiniRing.Arena\\bin\\Release\\net10.0\\miniring-arena.dll $ARGS > %R%\\run.log 2> %R%\\err.log"
  echo 'exit /b %ERRORLEVEL%'
} | sed 's/$/\r/' > "$WORK/run.cmd"
ssh "$HOST" "if not exist $REMOTE mkdir $REMOTE" >/dev/null
scp -q "$WORK/run.cmd" "$WORK/rt.bundle" "$HOST:$REMOTE_FWD/"
echo "remote-league: $(git rev-parse --short HEAD) on $HOST ($(date +%H:%M)): $ARGS" >&2
set +e
ssh -o ServerAliveInterval=30 -o ServerAliveCountMax=10 "$HOST" "$REMOTE\\run.cmd" < /dev/null
RC=$?
set -e
scp -q "$HOST:$REMOTE_FWD/run.log" "$WORK/run.log" && cat "$WORK/run.log" || true
scp -q "$HOST:$REMOTE_FWD/err.log" "$WORK/err.log" && tail -40 "$WORK/err.log" >&2 || true
if [ "$RC" -ne 0 ]; then
  echo "remote-league: the remote run failed (exit $RC; 6 = build, see $REMOTE\\build.log); finished work, if any, is copied to $FOLDER" >&2
fi
if [ "$RC" -lt 3 ] || [ "$RC" -gt 6 ]; then # 3-6: stopped before the command started, so there is nothing new to bring back
  scp -q -r "$HOST:$REMOTE_FWD/src/$FOLDER" "$WORK/back"
  mkdir -p "$FOLDER"
  cp -r "$WORK/back/." "$FOLDER/"
fi
exit "$RC"

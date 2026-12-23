#!/usr/bin/env bash
# Run one Arena command on a remote PC (default tower32) against the committed tree and copy one folder it wrote back.
#
#   bash tools/remote-league.sh <folder> [--host tower32] -- <arena command and its arguments>
#   bash tools/remote-league.sh league/ranking -- rankleague run --org all --workers 27
#
# <folder> is relative to the repository root and travels in git: commit it first (uncommitted changes in it are refused, because what comes back
# overwrites it). Files that came back overwrite the local ones; none are deleted.
#
# The command runs detached on the remote PC, so a dropped connection does not stop it. If this script stops early, give the same line again:
# it joins the run that is still going, or brings back the results of one that has ended, before anything is started anew.
# A failed run also brings back what it had finished, so a command that skips the bouts already in its record (rankleague run) goes on from there:
# commit the folder and run the same line again.
# If the remote PC was restarted in the middle of a run, <remote-root.sh>\rt-league-<tree>-<folder>\state.txt still says "running":
# put "exit1" in it, and the next call brings the finished bouts back.
# Each folder has its own remote clone (<remote-root.sh>\rt-league-<tree>-<folder>), so runs for different folders can go at the same time.
set -euo pipefail
FOLDER=${1:?usage: remote-league.sh <folder> [--host H] -- <arena args>}
shift
HOST=tower32
if [ "${1:-}" = "--host" ]; then HOST=$2; shift 2; fi
[ "${1:-}" = "--" ] && shift
ARGS="$*"
[ -n "$ARGS" ] || { echo "give the arena command after --" >&2; exit 2; }
REMOTE_ROOT=$(bash "$(dirname "${BASH_SOURCE[0]}")/remote-root.sh" "$HOST")
cd "$(git rev-parse --show-toplevel)"
if [ -n "$(git status --porcelain -- "$FOLDER")" ]; then
  echo "remote-league: $FOLDER has uncommitted changes; commit them first (what comes back would overwrite them)" >&2; exit 2
fi
TAG=$(printf '%s-%s' "$(basename "$PWD")" "$FOLDER" | tr -c 'A-Za-z0-9_.-' '_')
REMOTE="$REMOTE_ROOT\\rt-league-$TAG"
REMOTE_FWD=$(printf '%s' "$REMOTE" | tr '\\' '/')
WORK=$(mktemp -d)
trap 'rm -rf "$WORK"' EXIT

# A busy remote PC refuses connections now and then. Every remote step here can be repeated, so try again for about 20 minutes.
again() {
  local i
  for i in $(seq 1 300); do
    if timeout 900 "$@" < /dev/null 2>"$WORK/ssh.err"; then return 0; fi
    sleep 4
  done
  tail -3 "$WORK/ssh.err" >&2; echo "remote-league: cannot reach $HOST" >&2; return 1
}
# Prints the output of a remote command line; the marker tells a finished command from a dropped connection
# (the parentheses keep cmd from reading the marker as part of an "if ...").
remote() {
  again bash -c 'out=$(ssh -o ConnectTimeout=30 "$0" "($1) & echo REMOTE-DONE" | tr -d "\r"); case "$out" in *REMOTE-DONE*) printf "%s\n" "${out%REMOTE-DONE*}" ;; *) exit 1 ;; esac' "$HOST" "$1"
}
state() { remote "if exist $REMOTE\\state.txt (type $REMOTE\\state.txt) else (echo new)" | tr -d ' \n'; }

STATE=$(state)
if [ "$STATE" = new ] || [ "$STATE" = fetched ]; then
  remote "if not exist $REMOTE mkdir $REMOTE" >/dev/null
  # Send only what the remote clone lacks: packing the whole history takes many minutes and gigabytes of memory on this PC.
  # The parents of the commit it holds are left out (not the commit itself: an empty bundle is an error).
  HELD=$(remote "git -C $REMOTE\\src rev-parse --verify -q refs/rt/incoming 2>nul" | tr -d ' \n')
  BASIS=()
  if [ -n "$HELD" ] && git merge-base --is-ancestor "$HELD" HEAD 2>/dev/null; then
    while read -r parent; do BASIS+=("^$parent"); done < <(git rev-parse "$HELD^@")
  fi
  SEND=rt-send-$$; git branch -f "$SEND" HEAD >/dev/null
  git bundle create -q "$WORK/rt.bundle" "$SEND" "${BASIS[@]}"
  git branch -D "$SEND" >/dev/null
  echo "remote-league: bundle $(du -k "$WORK/rt.bundle" | cut -f1) KB (the remote holds ${HELD:-nothing})" >&2
  {
    echo '@echo off'
    echo "set R=$REMOTE"
    echo 'call :work'
    echo '> %R%\state.txt echo exit%ERRORLEVEL%'
    echo 'exit /b 0'
    echo ':work'
    echo 'set DOTNET_CLI_UI_LANGUAGE=en'
    echo 'del /q %R%\run.log %R%\err.log 2>nul'
    echo 'if not exist %R%\src\.git git init -q %R%\src'
    echo 'cd /d %R%\src || exit /b 3'
    echo "git fetch -q ..\\rt.bundle +refs/heads/$SEND:refs/rt/incoming || exit /b 4"
    echo 'git checkout -q -f --detach refs/rt/incoming || exit /b 5'
    echo 'git clean -fdq'
    echo 'dotnet build games\MiniRing.Arena -c Release -nologo -v q > %R%\build.log 2>&1 || exit /b 6'
    echo "dotnet games\\MiniRing.Arena\\bin\\Release\\net10.0\\miniring-arena.dll $ARGS > %R%\\run.log 2> %R%\\err.log"
    echo 'exit /b %ERRORLEVEL%'
  } | sed 's/$/\r/' > "$WORK/run.cmd"
  again scp -q "$WORK/run.cmd" "$WORK/rt.bundle" "$HOST:$REMOTE_FWD/"
  # Start it outside the ssh session (Win32_Process.Create), so that it outlives the connection. "running" is written first and only once:
  # a repeat of this step after a dropped connection finds it and starts nothing.
  remote "findstr /b running $REMOTE\\state.txt >nul 2>nul || (echo running> $REMOTE\\state.txt & powershell -NoProfile -Command \"Invoke-CimMethod -ClassName Win32_Process -MethodName Create -Arguments @{CommandLine='cmd /c $REMOTE\\run.cmd'} | Out-Null\")" >/dev/null
  echo "remote-league: $(git rev-parse --short HEAD) on $HOST ($(date +%H:%M)): $ARGS" >&2
  STATE=running
else
  echo "remote-league: an earlier run is '$STATE' on $HOST; joining it instead of starting a new one" >&2
fi

while [ "$STATE" = running ]; do sleep 30; STATE=$(state); done
RC=${STATE#exit}
if [ "$RC" -lt 3 ] || [ "$RC" -gt 6 ]; then # 3-6: stopped before the command started, so there is nothing new to bring back
  again scp -q "$HOST:$REMOTE_FWD/run.log" "$WORK/run.log" && cat "$WORK/run.log"
  again scp -q "$HOST:$REMOTE_FWD/err.log" "$WORK/err.log" && tail -40 "$WORK/err.log" >&2
  again bash -c 'rm -rf "$1/back"; scp -q -r "$0" "$1/back"' "$HOST:$REMOTE_FWD/src/$FOLDER" "$WORK"
  mkdir -p "$FOLDER"
  cp -r "$WORK/back/." "$FOLDER/"
elif [ "$RC" = 6 ]; then
  again scp -q "$HOST:$REMOTE_FWD/build.log" "$WORK/build.log" && { grep -m5 "error" "$WORK/build.log" >&2 || true; }
fi
remote "echo fetched> $REMOTE\\state.txt" >/dev/null
if [ "$RC" -ne 0 ]; then
  echo "remote-league: the remote run failed (exit $RC; 3-5 = checkout, 6 = build); finished work, if any, is copied to $FOLDER" >&2
fi
exit "$RC"

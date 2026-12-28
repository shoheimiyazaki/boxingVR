#!/usr/bin/env bash
# Run one Arena command on a remote PC (default tower32) against a commit of this tree (committed work only), print the file it writes with
# --out, and append it to a local text file. A picture, a sound, a video or a source file (.png .wav .mp4 .cs) is copied to the local path instead.
#
#   bash tools/remote-arena.sh <out.md|out.mp4> [--host tower32] [--rev <commit>] [--env NAME=value]... -- <arena args without --out>
#
# Lines the command adds to docs/arena/confirm.jsonl over there (educonfirm and the like) are added to the file here, as a local run would.
# Exit code: that of the Arena command, after its output was brought back (some commands say 1 or 3 with a valid report); 2 = wrong use or
# the clone is in use, 3-6 = setup or build, 255 = ssh.
#
# Remote layout: <remote-root.sh>\rt-arena-<tree>\src (a clone used only by this script, detached at the sent commit). onecut_push.sh,
# onecut_remote.sh and swinggeom/strikes.py work in the same folder: keep the path.
set -euo pipefail
. "$(dirname "${BASH_SOURCE[0]}")/remote-lib.sh"

OUT=${1:?usage: remote-arena.sh <out.md> [--host H] [--rev X] [--env N=v] -- <arena args without --out>}
shift
HOST=tower32
ARGS=
ENVS=()
REV=HEAD
while [ $# -gt 0 ]; do
  case "$1" in
    --host) HOST="$2"; shift 2 ;;
    --rev) REV="$2"; shift 2 ;;
    --env) ENVS+=("$2"); shift 2 ;;
    --)
      shift
      for a in "$@"; do # in a .cmd file a % is doubled, and a word with a blank or an operator needs quotes
        a=${a//%/%%}
        case "$a" in ''|*[\ \&\|\<\>\^\(\)]*) a="\"$a\"" ;; esac
        ARGS="$ARGS $a"
      done
      break ;;
    *) echo "unknown argument: $1" >&2; exit 2 ;;
  esac
done
[ -n "$ARGS" ] || { echo "remote-arena: no arena command after --" >&2; exit 2; }
case "$OUT" in *.png|*.wav|*.mp4|*.cs) KEEP=copy; RESULT="result.${OUT##*.}" ;; *) KEEP=append; RESULT=result.md ;; esac

REMOTE_ROOT=$(rt_root "$HOST")
ROOT=$(git rev-parse --show-toplevel)
OUT=$(realpath -m "$OUT") # as the caller meant it, before the cd
cd "$ROOT"
REMOTE="$REMOTE_ROOT\\rt-arena-$(rt_tree)"
REMOTE_FWD=$(printf '%s' "$REMOTE" | tr '\\' '/')
WORK=$(mktemp -d)
trap 'rm -rf "$WORK"' EXIT
SHA=$(rt_send "$HOST" "$REMOTE_ROOT" "$REV")
{
  echo '@echo off'
  echo "set R=$REMOTE"
  echo 'set DOTNET_CLI_UI_LANGUAGE=en'
  echo 'del /q %R%\result.* %R%\build.log %R%\run.log %R%\confirm.diff 2>nul'
  echo 'if not exist %R%\src\.git git init -q %R%\src'
  echo 'cd /d %R%\src || exit /b 3'
  rt_checkout_lines "$REMOTE_ROOT" "$SHA"
  for e in "${ENVS[@]}"; do echo "set $e"; done
  echo 'dotnet build games\MiniRing.Arena -c Release -nologo -v q > %R%\build.log 2>&1 || exit /b 6'
  echo "dotnet games\\MiniRing.Arena\\bin\\Release\\net10.0\\miniring-arena.dll$ARGS --out %R%\\$RESULT > %R%\\run.log 2>&1"
  echo 'set RC=%ERRORLEVEL%'
  echo 'git diff -U0 -- docs/arena/confirm.jsonl > %R%\confirm.diff'
  echo 'exit /b %RC%'
} | sed 's/$/\r/' > "$WORK/run.cmd"

rt_again ssh "$HOST" "if not exist $REMOTE mkdir $REMOTE" >/dev/null
if ! ssh "$HOST" "mkdir $REMOTE\\.lock" < /dev/null >/dev/null 2>&1; then
  echo "remote-arena: $REMOTE is in use by another run of this tree. If nothing runs there (a run was killed), remove $REMOTE\\.lock on $HOST" >&2
  exit 2
fi
trap 'rt_free_slot "$HOST" "$REMOTE"; rm -rf "$WORK"' EXIT
rt_again scp -q "$WORK/run.cmd" "$HOST:$REMOTE_FWD/"
BUSY=$(ssh "$HOST" 'tasklist /fo csv /nh' < /dev/null 2>/dev/null | grep -c '^"\(dotnet\|miniring-arena\)\.exe"' || true)
[ "${BUSY:-0}" -gt 0 ] && echo "remote-arena: warning: $BUSY dotnet / arena process(es) already run on $HOST: times are not comparable" >&2
echo "remote-arena: $(git rev-parse --short "$SHA") on $HOST ($(date +%H:%M))" >&2
RC=0
ssh -o ServerAliveInterval=30 -o ServerAliveCountMax=10 "$HOST" "$REMOTE\\run.cmd" < /dev/null || RC=$?

# Bring back whatever there is, also when the command said something other than 0: the report may be complete.
for f in "$RESULT" build.log run.log confirm.diff; do scp -q "$HOST:$REMOTE_FWD/$f" "$WORK/" 2>/dev/null || true; done
if [ "$RC" -ne 0 ]; then
  echo "remote-arena: the command ended with $RC" >&2
  if [ -s "$WORK/run.log" ]; then rt_show_log "$WORK/run.log"; else rt_show_log "$WORK/build.log"; fi
fi
if [ -s "$WORK/confirm.diff" ]; then
  tr -d '\r' < "$WORK/confirm.diff" | sed -n 's/^+{/{/p' > "$WORK/confirm.jsonl"
  cat "$WORK/confirm.jsonl" >> docs/arena/confirm.jsonl
  echo "remote-arena: $(wc -l < "$WORK/confirm.jsonl") line(s) added to docs/arena/confirm.jsonl" >&2
fi
if [ ! -s "$WORK/$RESULT" ]; then
  echo "remote-arena: the command wrote no result" >&2
  [ "$RC" -ne 0 ] || { rt_show_log "$WORK/run.log"; RC=1; }
elif [ "$KEEP" = copy ]; then
  cp "$WORK/$RESULT" "$OUT"
else
  cat "$WORK/$RESULT" >> "$OUT"
  cat "$WORK/$RESULT"
fi
exit "$RC"

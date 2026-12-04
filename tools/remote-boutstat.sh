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
# Same sending as tools/remote-test.sh (the commits of HEAD as a git bundle, the uncommitted diff, the untracked files), and the same remote slots.
# Compare two runs on the same seeds with `py -3 tools/boutstat_paired.py a.md b.md` (paired difference per pair and seed).
set -euo pipefail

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

# The remote user differs per machine (smiya on raytrek, Miyazaki on tower32): ask for the profile folder.
REMOTE_HOME=$(ssh "$HOST" "echo %USERPROFILE%" | tr -d '\r')
case "$REMOTE_HOME" in [A-Za-z]:\\*) ;; *) echo "could not read the remote profile folder on $HOST: '$REMOTE_HOME'" >&2; exit 2 ;; esac
# Remote folders are per local working tree and slot: rt-<tree>-<1..4>. A run takes the first slot whose lock
# folder it can create (mkdir is atomic), so several sessions, even in one tree, can test at the same time.
# A run killed hard leaves its lock behind: remove %USERPROFILE%\repos\rt-<tree>-<n>\.lock when nothing runs there.
ROOT=$(git rev-parse --show-toplevel)
cd "$ROOT"
TREE=$(basename "$ROOT" | tr -c 'A-Za-z0-9_.\n-' '_')
REMOTE=
for SLOT in 1 2 3 4; do
  CANDIDATE="$REMOTE_HOME\\repos\\rt-$TREE-$SLOT"
  if ssh "$HOST" "mkdir $CANDIDATE\\.lock" >/dev/null 2>&1; then REMOTE="$CANDIDATE"; break; fi
done
[ -n "$REMOTE" ] || { echo "all 4 slots of rt-$TREE on $HOST are locked (runs going on, or stale .lock folders)" >&2; exit 2; }
REMOTE_FWD=$(printf '%s' "$REMOTE" | tr '\\' '/')
WORK=$(mktemp -d)
trap 'rm -rf "$WORK"; ssh "$HOST" "rmdir $REMOTE\\.lock" >/dev/null 2>&1 || true' EXIT
HEAD_SHA=$(git rev-parse HEAD)

# 1. Bundle only what the remote lacks. The remote remembers the last sent commit in refs/rt/last.
ssh "$HOST" "if not exist $REMOTE\\remote-test\\.git git init -q $REMOTE\\remote-test" >/dev/null
LAST=$(ssh "$HOST" "git -C $REMOTE\\remote-test rev-parse -q --verify refs/rt/last" 2>/dev/null | tr -d '\r' || true)
if [ -n "$LAST" ] && git cat-file -e "$LAST^{commit}" 2>/dev/null && git merge-base --is-ancestor "$LAST" HEAD 2>/dev/null; then
  if [ "$LAST" = "$HEAD_SHA" ]; then BUNDLE=0; else git bundle create -q "$WORK/rt.bundle" HEAD "^$LAST"; BUNDLE=1; fi
else
  git bundle create -q "$WORK/rt.bundle" HEAD; BUNDLE=1
fi
git diff HEAD --binary > "$WORK/rt.patch"
git ls-files --others --exclude-standard -z > "$WORK/untracked.lst"
if [ -s "$WORK/untracked.lst" ]; then tar --null -T "$WORK/untracked.lst" -cf "$WORK/rt-untracked.tar"; fi

# 2. The remote script (cmd.exe). Kept in a file so the filter's & and ! are not re-parsed by ssh.
{
  echo '@echo off'
  echo "set R=$REMOTE"
  echo 'set DOTNET_CLI_UI_LANGUAGE=en'
  echo 'if not exist %R%\remote-test-out mkdir %R%\remote-test-out'
  echo 'del /q %R%\remote-test-out\* 2>nul'
  echo 'cd /d %R%\remote-test || exit /b 3'
  if [ "$BUNDLE" = 1 ]; then echo 'git fetch -q %R%\remote-test-in\rt.bundle +HEAD:refs/rt/incoming || exit /b 4'; else echo 'git update-ref refs/rt/incoming refs/rt/last'; fi
  echo 'git checkout -q -f --detach refs/rt/incoming || exit /b 5'
  echo 'git update-ref refs/rt/last refs/rt/incoming'
  echo 'git clean -fdq'
  echo 'for %%F in (%R%\remote-test-in\rt.patch) do if %%~zF GTR 0 git apply --whitespace=nowarn %R%\remote-test-in\rt.patch || exit /b 6'
  echo 'if exist %R%\remote-test-in\rt-untracked.tar tar -xf %R%\remote-test-in\rt-untracked.tar || exit /b 7'
  echo "dotnet run --project games\\MiniRing.Arena -c Release -- boutstat $BOUTSTR --jobs $JOBS --out %R%\\remote-test-out\\bout.md > %R%\\remote-test-out\\test.log 2>&1"
  echo 'set RC=%errorlevel%'
  echo 'echo dotnet test exit %RC% >> %R%\remote-test-out\test.log'
  echo 'exit /b %RC%'
} | sed 's/$/\r/' > "$WORK/run.cmd"

ssh "$HOST" "if exist $REMOTE\\remote-test-in rmdir /s /q $REMOTE\\remote-test-in & mkdir $REMOTE\\remote-test-in" >/dev/null
FILES=("$WORK/run.cmd" "$WORK/rt.patch")
[ "$BUNDLE" = 1 ] && FILES+=("$WORK/rt.bundle")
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
  echo "no table came back; the end of the log:" >&2
  tail -n 40 "media_tmp/remote-boutstat/$STAMP.log" 2>/dev/null >&2 || true
  exit 1
fi
echo "remote-boutstat: table in $DEST (log media_tmp/remote-boutstat/$STAMP.log)" >&2
sed -n '/### 合計/,/胴の傾き/p' "$DEST" | grep '^| ' >&2 || true
[ "$STATUS" = 0 ]

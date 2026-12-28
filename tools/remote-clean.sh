#!/usr/bin/env bash
# Delete what the remote-*.sh scripts left on a remote PC (default tower32) for one working tree: its clones, logs and copied-back results.
# Run it when the work of the tree is finished (after the results are committed or copied here). Later runs build the clones again.
#
#   bash tools/remote-clean.sh [--host tower32] [--tree <name>] [--yes]
#
# Without --yes it only lists the folders with their size. A folder that is in use (a .lock, a running league, or a process whose command line
# names it) is kept and reported. Only folders named by the scripts for exactly this tree are touched:
# rt-<tree>-<1..4>, rt-arena-<tree>, rt-perf-<tree>, rt-hall-<tree>, rt-report-<tree>, rt-same-<tree>, rt-league-<tree>-<folder>. The shared store rt-store.git stays.
set -euo pipefail
HOST=tower32; YES=0; TREE=$(basename "$(git rev-parse --show-toplevel)")
while [ $# -gt 0 ]; do
  case "$1" in
    --host) HOST=$2; shift 2 ;;
    --tree) TREE=$2; shift 2 ;;
    --yes) YES=1; shift ;;
    *) echo "usage: remote-clean.sh [--host H] [--tree T] [--yes]" >&2; exit 2 ;;
  esac
done
case "$TREE" in ''|*[!A-Za-z0-9_.-]*) echo "bad tree name: '$TREE'" >&2; exit 2 ;; esac
ROOT=$(bash "$(dirname "${BASH_SOURCE[0]}")/remote-root.sh" "$HOST")
WORK=$(mktemp -d); trap 'rm -rf "$WORK"' EXIT
cat > "$WORK/clean.ps1" <<PS
\$tree='$TREE'; \$yes=$YES
\$t=[regex]::Escape(\$tree)
\$cmds=@(Get-CimInstance Win32_Process | Where-Object { \$_.ProcessId -ne \$PID -and \$_.CommandLine } | ForEach-Object { \$_.CommandLine })
foreach(\$d in Get-ChildItem -LiteralPath '$ROOT' -Directory | Where-Object { \$_.Name -match "^rt-(\$t-[1-4]|(arena|perf|hall|report|same)-\$t|league-\$t-.+)\$" }){
  \$gb=[math]::Round((Get-ChildItem -LiteralPath \$d.FullName -Recurse -Force -File | Measure-Object Length -Sum).Sum/1GB,2)
  \$state=Join-Path \$d.FullName 'state.txt'
  \$busy=(Test-Path (Join-Path \$d.FullName '.lock')) -or ((Test-Path \$state) -and (Get-Content \$state -Raw) -match 'running') -or @(\$cmds | Where-Object { \$_ -like "*\\\$(\$d.Name)\\*" -or \$_ -like "*/\$(\$d.Name)/*" }).Count -gt 0
  if(\$busy){ "KEPT (in use)  \$gb GB  \$(\$d.Name)" }
  elseif(-not \$yes){ "would delete   \$gb GB  \$(\$d.Name)" }
  else { Remove-Item -LiteralPath \$d.FullName -Recurse -Force; if(Test-Path -LiteralPath \$d.FullName){ "FAILED         \$gb GB  \$(\$d.Name)" } else { "deleted        \$gb GB  \$(\$d.Name)" } }
}
'CLEAN-DONE'
PS
CODE=$(iconv -f UTF-8 -t UTF-16LE "$WORK/clean.ps1" | base64 -w0)
for i in $(seq 1 20); do # a busy remote PC refuses connections now and then; every step can be repeated
  if ssh -o ConnectTimeout=30 "$HOST" "powershell -NoProfile -ExecutionPolicy Bypass -EncodedCommand $CODE" < /dev/null > "$WORK/out" 2>"$WORK/err" && grep -q CLEAN-DONE "$WORK/out"; then
    tr -d '\r' < "$WORK/out" | grep -v CLEAN-DONE || echo "nothing for $TREE on $HOST"
    exit 0
  fi
  sleep 15
done
cat "$WORK/err" >&2; echo "remote-clean: cannot reach $HOST" >&2; exit 1

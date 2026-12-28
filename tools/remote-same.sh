#!/usr/bin/env bash
# Does this tree still play the same bouts, bit for bit, as another commit? Builds both on a remote PC (default tower32), runs the
# same Arena commands in both and compares the files they write byte by byte. For clean-ups, optimisations and drawing work that must not
# change a result, and to see that a change that does alter results raised a version (bump-version skill).
#
#   bash tools/remote-same.sh [--base <commit>] [--cases <file>] [--host tower32] [--jobs 12]
#
#   --base    what to compare with. Default: the merge base with master.
#   --cases   one Arena command per line, without --out (default tools/remote-same.cases: weapons, bodies and venues, about 3 min)
# This side is HEAD plus the uncommitted and untracked files, as in remote-test.sh.
#
# Exit code: 0 = no difference in these cases (it says how many; a case that is not listed is not covered), 1 = a difference and no version was
# raised, 3 = a difference and a version was raised, 2 = wrong use or the folder is in use, 4 and up = setup.
# To find where a bout went apart: diagnose-divergence skill (statedump, statediff).
# Remote layout: <remote-root.sh>\rt-same-<tree>\{base,head} (two clones used only by this script).
set -euo pipefail
. "$(dirname "${BASH_SOURCE[0]}")/remote-lib.sh"

BASE=
CASES="$RT_LIB_DIR/remote-same.cases"
HOST=tower32
JOBS=12
while [ $# -gt 0 ]; do
  case "$1" in
    --base) BASE=$2; shift 2 ;;
    --cases) CASES=$2; shift 2 ;;
    --host) HOST=$2; shift 2 ;;
    --jobs) JOBS=$2; shift 2 ;;
    *) echo "usage: remote-same.sh [--base <commit>] [--cases <file>] [--host H] [--jobs N]" >&2; exit 2 ;;
  esac
done
case "$JOBS" in ''|*[!0-9]*) echo "--jobs takes a number" >&2; exit 2 ;; esac
CASES=$(realpath "$CASES")
cd "$(git rev-parse --show-toplevel)"
BASE=${BASE:-$(git merge-base HEAD master)}

REMOTE_ROOT=$(rt_root "$HOST")
BASE_SHA=$(rt_send "$HOST" "$REMOTE_ROOT" "$BASE")
HEAD_SHA=$(rt_send "$HOST" "$REMOTE_ROOT" HEAD)
REMOTE="$REMOTE_ROOT\\rt-same-$(rt_tree)"
REMOTE_FWD=$(printf '%s' "$REMOTE" | tr '\\' '/')
WORK=$(mktemp -d)
trap 'rm -rf "$WORK"' EXIT
mkdir "$WORK/in"
rt_pack_uncommitted "$WORK/in"
cp "$CASES" "$WORK/in/cases.txt"
setup() { # <base|head> <sha>
  {
    echo '@echo off'
    echo 'set DOTNET_CLI_UI_LANGUAGE=en'
    echo "if not exist $REMOTE\\$1\\.git git init -q $REMOTE\\$1"
    echo "cd /d $REMOTE\\$1 || exit /b 4"
    rt_checkout_lines "$REMOTE_ROOT" "$2"
    if [ "$1" = head ]; then rt_uncommitted_lines "$REMOTE\\in"; fi
    echo "dotnet build games\\MiniRing.Arena -c Release -nologo -v q > $REMOTE\\$1.build.log 2>&1 || exit /b 8"
  } | sed 's/$/\r/' > "$WORK/in/$1.cmd"
}
setup base "$BASE_SHA"
setup head "$HEAD_SHA"
cat > "$WORK/in/same.ps1" <<'PS'
param([string]$R, [int]$Jobs)
$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [Text.Encoding]::UTF8
$cases = @(Get-Content -LiteralPath "$R\in\cases.txt" -Encoding UTF8 | Where-Object { $_.Trim() -and $_ -notmatch '^\s*#' })
$dll = 'games\MiniRing.Arena\bin\Release\net10.0\miniring-arena.dll'
$out = 'media_tmp\same'
foreach ($side in 'base', 'head') { if (Test-Path "$R\$side\$out") { Remove-Item -LiteralPath "$R\$side\$out" -Recurse -Force } }
$all = New-Object System.Collections.ArrayList
$n = 0
foreach ($case in $cases) {
  $n++
  foreach ($side in 'base', 'head') {
    $dir = "$out\{0:00}" -f $n
    [void](New-Item -ItemType Directory -Force "$R\$side\$dir")
    while (@($all | Where-Object { -not $_.P.HasExited }).Count -ge $Jobs) { Start-Sleep -Milliseconds 300 }
    $p = Start-Process dotnet -ArgumentList "$dll $case --out $dir\r.txt" -WorkingDirectory "$R\$side" -NoNewWindow -PassThru -RedirectStandardOutput "$R\$side\$out\$n.stdout" -RedirectStandardError "$R\$side\$out\$n.stderr"
    [void]$p.Handle # without this the exit code is lost
    [void]$all.Add([pscustomobject]@{ N = $n; Side = $side; Dir = "$R\$side\$dir"; P = $p })
  }
}
foreach ($j in $all) { $j.P.WaitForExit() }
$version = @{}
foreach ($side in 'base', 'head') { Push-Location "$R\$side"; $version[$side] = (& dotnet $dll version) -join ' '; Pop-Location }
$versions = 'physics \d+( material \d+)? logic \d+'
$differ = 0; $failed = 0
for ($n = 1; $n -le $cases.Count; $n++) {
  $b = $all | Where-Object { $_.N -eq $n -and $_.Side -eq 'base' }; $h = $all | Where-Object { $_.N -eq $n -and $_.Side -eq 'head' }
  $files = @(Get-ChildItem -LiteralPath $b.Dir -File; Get-ChildItem -LiteralPath $h.Dir -File) | Select-Object -ExpandProperty Name -Unique
  if (-not $files -or $b.P.ExitCode -ne $h.P.ExitCode) {
    $failed++
    "FAILED  $($cases[$n - 1])  (exit base $($b.P.ExitCode), head $($h.P.ExitCode), $(@($files).Count) file(s))"
    foreach ($j in $b, $h) { Get-Content "$R\$($j.Side)\$out\$n.stderr" -Encoding UTF8 -TotalCount 3 | ForEach-Object { "        $($j.Side): $_" } }
    continue
  }
  $where = $null
  foreach ($f in $files) {
    $x = Join-Path $b.Dir $f; $y = Join-Path $h.Dir $f
    if (-not (Test-Path $x) -or -not (Test-Path $y)) { $where = "$f is only on one side"; break }
    if ((Get-FileHash $x).Hash -eq (Get-FileHash $y).Hash) { continue }
    # The files name the versions they were made with; those numbers are reported below and are no difference in the bout.
    $p = [IO.File]::ReadAllLines($x) -replace $versions, 'versions'; $q = [IO.File]::ReadAllLines($y) -replace $versions, 'versions'; $i = 0
    while ($i -lt $p.Length -and $i -lt $q.Length -and $p[$i] -ceq $q[$i]) { $i++ }
    if ($i -eq $p.Length -and $i -eq $q.Length) { continue }
    $where = "$f line $($i + 1) of $($p.Length)`n        base: $($p[$i])`n        head: $($q[$i])"; break
  }
  if ($where) { $differ++; "DIFFERS $($cases[$n - 1])`n        $where" } else { "same    $($cases[$n - 1])" }
}
"base: $($version['base'])"
"head: $($version['head'])"
if ($failed) { "SAME-RESULT failed $failed of $($cases.Count)"; exit 9 }
if (-not $differ) { "no difference in $($cases.Count) case(s)$(if ($version['base'] -cne $version['head']) { ', although a version was raised' })"; exit 0 }
if ($version['base'] -cne $version['head']) { "$differ of $($cases.Count) case(s) differ; a version was raised"; exit 3 }
"$differ of $($cases.Count) case(s) differ and NO version was raised"; exit 1
PS

rt_again ssh "$HOST" "if not exist $REMOTE mkdir $REMOTE" >/dev/null
if ! ssh "$HOST" "mkdir $REMOTE\\.lock" < /dev/null >/dev/null 2>&1; then
  echo "remote-same: $REMOTE is in use by another run of this tree. If nothing runs there (a run was killed), remove $REMOTE\\.lock on $HOST" >&2
  exit 2
fi
trap 'rt_free_slot "$HOST" "$REMOTE"; rm -rf "$WORK"' EXIT
ssh "$HOST" "if exist $REMOTE\\in rmdir /s /q $REMOTE\\in" < /dev/null >/dev/null
rt_again scp -q -r "$WORK/in" "$HOST:$REMOTE_FWD/"
echo "remote-same: ${BASE_SHA:0:9} against ${HEAD_SHA:0:9}$([ -s "$WORK/in/rt.patch" ] && echo ' + uncommitted diff') on $HOST ($(date +%H:%M))" >&2
pids=()
for side in base head; do ssh -o ServerAliveInterval=30 "$HOST" "$REMOTE\\in\\$side.cmd" < /dev/null & pids+=($!); done
RC=0
for i in 0 1; do
  side=$([ "$i" = 0 ] && echo base || echo head)
  if ! wait "${pids[$i]}"; then
    RC=4
    echo "remote-same: $side could not be set up or built" >&2
    scp -q "$HOST:$REMOTE_FWD/$side.build.log" "$WORK/" 2>/dev/null || true
    rt_show_log "$WORK/$side.build.log"
  fi
done
[ "$RC" = 0 ] || exit "$RC"
ssh -o ServerAliveInterval=30 -o ServerAliveCountMax=10 "$HOST" "powershell -NoProfile -ExecutionPolicy Bypass -File $REMOTE\\in\\same.ps1 -R $REMOTE -Jobs $JOBS" < /dev/null | tr -d '\r'

#!/usr/bin/env bash
# ほかのセッションが同じ PC で性能を計っている間（miniring-arena の perf）は待つ。重い掃引を重ねると向こうの数字が狂うため。最長 40 分。
#   bash tools/wait_perf.sh [host]
for _ in $(seq 120); do
  echo "Get-CimInstance Win32_Process | ? { \$_.Name -match 'miniring|dotnet' -and \$_.CommandLine -match 'miniring-arena\S*\s+perf ' } | % { 'busy' }" | ssh "${1:-tower32}" 'powershell -NoProfile -Command -' | grep -aq busy || exit 0
  sleep 20
done
echo "perf が 40 分終わらないので待つのをやめた" >&2; exit 1

#!/usr/bin/env bash
# 総当たり（rosterleague --matrix）と間合いの測定（maailab --ranges）を raytrek で回し、結果を RUN/league・RUN/maai へ持ち帰る。
# 今のコミット（HEAD）をそのまま送る。作業ツリーに未コミットの変更があっても送らない（測る物をコミットで固定するため）。
# 17 人・各組 20 試合・60 秒で、総当たり約 80 分 + 間合い約 30 分（raytrek の 14 並列）。長いので run_in_background で回すこと。
# 使い方: bash tools/roster-report/run-raytrek.sh <RUN> [各組の試合数（既定 20）] [間合いの各組の試合数（既定 4）] [秒（既定 60）]
# 環境変数: HOST（既定 raytrek）・SETUP_ONLY=1（送ってビルドするだけ）。終わったら bash tools/remote-clean.sh --host raytrek --yes で消す。
set -euo pipefail
. "$(dirname "${BASH_SOURCE[0]}")/../remote-lib.sh"
RUN="${1:?usage: run-raytrek.sh <RUN> [boutsPerPair] [maaiBouts] [seconds]}"
PAIR="${2:-20}"
MAAI="${3:-4}"
SECONDS_PER_BOUT="${4:-60}"
PARALLEL=14
HOST=${HOST:-raytrek}
REMOTE_ROOT=$(rt_root "$HOST")
R="$REMOTE_ROOT\\rt-report-$(rt_tree)" # この道具だけのクローン（向こうの本体のリポジトリには触れない）
F=$(printf '%s' "$R" | tr '\\' '/')
STAMP="$(git rev-parse --short HEAD)"

if [ -n "$(git status --porcelain -- games src)" ]; then
  echo "注意: games/ src/ に未コミットの変更があります。送るのはコミット $STAMP だけです。" >&2
fi
mkdir -p "$RUN/league" "$RUN/maai"
SHA=$(rt_send "$HOST" "$REMOTE_ROOT" HEAD)
WORK=$(mktemp -d)
trap 'rm -rf "$WORK"' EXIT
{
  echo '@echo off'
  echo 'set DOTNET_CLI_UI_LANGUAGE=en'
  echo "if not exist $R\\src\\.git git init -q $R\\src"
  echo "cd /d $R\\src || exit /b 3"
  rt_checkout_lines "$REMOTE_ROOT" "$SHA"
  echo "dotnet build games\\MiniRing.Arena -c Release -v q -nologo > $R\\build.log 2>&1 || exit /b 6"
} | sed 's/$/\r/' > "$WORK/setup.cmd"
rt_again ssh "$HOST" "if not exist $R mkdir $R"
rt_again scp -q "$WORK/setup.cmd" "$HOST:$F/"
if ! ssh "$HOST" "$R\\setup.cmd" < /dev/null; then
  scp -q "$HOST:$F/build.log" "$WORK/" 2>/dev/null || true
  rt_show_log "$WORK/build.log"
  exit 1
fi

ARENA='dotnet games/MiniRing.Arena/bin/Release/net10.0/miniring-arena.dll'
if [ "${SETUP_ONLY:-0}" = "1" ]; then echo "setup only: $HOST の $R をビルドした（$STAMP）"; exit 0; fi
ssh "$HOST" "cd /d $R\\src && $ARENA rosterleague --bouts $PAIR --seconds $SECONDS_PER_BOUT --parallel $PARALLEL --out league.md --matrix league.csv > league.stdout 2> league.log" < /dev/null
ssh "$HOST" "cd /d $R\\src && $ARENA maailab --bouts $MAAI --seconds $SECONDS_PER_BOUT --parallel $PARALLEL --out maai.md --json maai.json --csv maai.csv --ranges ranges > maai.stdout 2> maai.log" < /dev/null

scp -q "$HOST:$F/src/league.md" "$HOST:$F/src/league.csv" "$HOST:$F/src/league.log" "$RUN/league/"
scp -q "$HOST:$F/src/maai.md" "$HOST:$F/src/maai.json" "$HOST:$F/src/maai.csv" "$HOST:$F/src/maai.log" \
  "$HOST:$F/src/ranges_bins.csv" "$HOST:$F/src/ranges_summary.csv" "$RUN/maai/"
echo "$STAMP" > "$RUN/commit.txt"
tail -1 "$RUN/league/league.log"
tail -1 "$RUN/maai/maai.log"

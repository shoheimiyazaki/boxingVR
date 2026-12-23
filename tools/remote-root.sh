#!/usr/bin/env bash
# Print the folder on a remote PC where the remote-*.sh scripts keep their clones (a Windows path, no trailing backslash).
# tower32: D:\LegacyCFDWork\miyazaki (the user's choice, 2026-12-23: C: ran full). Any other host: %USERPROFILE%\repos.
#
#   ROOT=$(bash tools/remote-root.sh tower32)
set -euo pipefail
HOST=${1:?usage: remote-root.sh <ssh alias>}
case "$HOST" in
  tower32) printf '%s\n' 'D:\LegacyCFDWork\miyazaki' ;;
  *) home=$(ssh "$HOST" "echo %USERPROFILE%" < /dev/null | tr -d '\r'); [ -n "$home" ] || { echo "cannot reach $HOST" >&2; exit 1; }; printf '%s\n' "$home\\repos" ;;
esac

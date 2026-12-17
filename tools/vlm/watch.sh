#!/usr/bin/env bash
# Ask the video model on tower32 about a local video: tools/vlm/watch.sh VIDEO "QUESTION or @file" [watch.py options]
set -euo pipefail
video=$1; q=$2; shift 2
name=$(basename "$video")
qf=$(mktemp)
if [[ $q == @* ]]; then cp "${q#@}" "$qf"; else printf '%s' "$q" > "$qf"; fi
scp -q "$video" tower32:C:/vlm/in_"$name"
scp -q "$qf" tower32:C:/vlm/question.txt
scp -q "$(dirname "$0")/watch.py" tower32:C:/vlm/watch.py
rm -f "$qf"
ssh tower32 "C:\\vlm\\venv\\Scripts\\python C:\\vlm\\watch.py C:\\vlm\\in_$name @C:\\vlm\\question.txt $*"

#!/usr/bin/env bash
# Shared steps of the remote-*.sh scripts: how a commit (and, for tests, the uncommitted work) of this tree reaches a remote PC.
# Source it; it only defines functions. The callers run with `set -euo pipefail`.
#
#   . "$(dirname "${BASH_SOURCE[0]}")/remote-lib.sh"
#   RT_ROOT=$(rt_root tower32)                      # where the clones live there (a Windows path)
#   SHA=$(rt_send tower32 "$RT_ROOT" HEAD)          # the commit is now in the store of that PC
#   rt_checkout_lines "$RT_ROOT" "$SHA"             # the lines of a run.cmd that bring it into the current clone
#
# Why a store: every clone on the remote PC used to be fed by its own bundle. A new clone (a new working tree, or the next slot of
# one) got the whole history, and three of the scripts sent the whole history on every run: 145 MB, and on 2026-12-26 more than
# ten minutes of packing on the busy hard disk of the development PC, twice at the same time. Now the remote PC keeps one bare
# repository, <root>\rt-store.git, that remembers every commit it was ever sent (refs/sent/<sha>). Only what it lacks is packed, for
# all trees and all scripts together, and the clones fetch from it over there. It can be deleted at any time when nothing runs: the
# next run sends the history once more. remote-clean.sh does not touch it.

RT_LIB_DIR=$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)

# Repeat a step that may fail because the remote PC refuses connections while it is busy. RT_TRIES (default 5) attempts, 4 s apart.
# Everything run through it must be safe to repeat.
rt_again() {
  local i err rc=1
  err=$(mktemp)
  for i in $(seq 1 "${RT_TRIES:-5}"); do
    rc=0
    timeout "${RT_TIMEOUT:-900}" "$@" < /dev/null 2>"$err" || rc=$?
    if [ "$rc" -eq 0 ]; then rm -f "$err"; return 0; fi
    # 255 = ssh itself failed, 1 from scp covers both; any other code is the answer of the remote command.
    case "$1" in ssh) [ "$rc" -eq 255 ] || [ "$rc" -eq 124 ] || break ;; esac
    [ "$i" -lt "${RT_TRIES:-5}" ] && sleep 4
  done
  tail -n 3 "$err" >&2
  rm -f "$err"
  return "$rc"
}

# The folder of the clones on a host (tools/remote-root.sh), checked to look like a Windows path.
rt_root() {
  local root
  root=$(bash "$RT_LIB_DIR/remote-root.sh" "$1")
  case "$root" in
    [A-Za-z]:\\*) printf '%s\n' "$root" ;;
    *) echo "could not read the remote folder on $1: '$root'" >&2; return 2 ;;
  esac
}

# The name of this working tree as it appears in the remote folder names.
rt_tree() { basename "$(git rev-parse --show-toplevel)" | tr -c 'A-Za-z0-9_.\n-' '_'; }

# rt_send <host> <root> [<commit>, default HEAD]: put the commit into the store of the host. Prints its full id.
rt_send() {
  local host=$1 root=$2 sha store fwd held known=() not=() name kb
  sha=$(git rev-parse --verify --quiet "${3:-HEAD}^{commit}") || { echo "no such commit: ${3:-HEAD}" >&2; return 2; }
  store="$root\\rt-store.git"
  fwd=$(printf '%s' "$store" | tr '\\' '/')
  rt_again ssh "$host" "if not exist $store\\HEAD git init -q --bare $store" >/dev/null || return
  # Newest first: the first ones are the likely bases, and a long list costs nothing but the look-up of its ids.
  held=$(rt_again ssh "$host" "git -C $store for-each-ref --sort=-committerdate --count=200 --format=%(objectname) refs/sent" | tr -d '\r') || return
  if ! grep -qx "$sha" <<< "$held"; then
    # What the store holds and this repository knows too (commits of other PCs or of deleted branches are skipped).
    mapfile -t known < <([ -z "$held" ] || git cat-file --batch-check='%(objectname) %(objecttype)' <<< "$held" | awk '$2 == "commit" { print $1 }')
    not=("${known[@]/#/^}")
    name="in-${sha:0:12}-$$"
    if [ -n "$(git rev-list --max-count=1 "$sha" "${not[@]}")" ]; then
      (
        # A bundle needs a ref to name; this one is gone again before anyone sees it.
        # (`set -e` does not reach into a list that ends in `|| return`, so every step says itself that it failed.)
        work=$(mktemp -d) || exit 1
        trap 'git update-ref -d "refs/rt/$name"; rm -rf "$work"' EXIT
        git update-ref "refs/rt/$name" "$sha" || exit 1
        git bundle create -q "$work/rt.bundle" "refs/rt/$name" "${not[@]}" || exit 1
        kb=$(du -k "$work/rt.bundle" | cut -f1)
        echo "remote: sending ${sha:0:9} to $host: $kb KB ($([ "${#not[@]}" -gt 0 ] && echo 'only what its store lacks' || echo 'the whole history, once'))" >&2
        rt_again scp -q "$work/rt.bundle" "$host:$fwd/$name.bundle"
      ) || return
      rt_again ssh "$host" "git -C $store fetch -q --no-write-fetch-head $store\\$name.bundle +refs/rt/$name:refs/sent/$sha && del $store\\$name.bundle" >/dev/null || return
    else
      # An ancestor of something already there (an older --rev): the store has it, it only needs a name.
      rt_again ssh "$host" "git -C $store update-ref refs/sent/$sha $sha" >/dev/null || return
    fi
  fi
  printf '%s\n' "$sha"
}

# rt_checkout_lines <root> <sha>: cmd.exe lines that bring the current folder (a clone) to exactly that commit.
# Exit codes of the script they are in: 4 = fetch, 5 = checkout.
rt_checkout_lines() {
  echo "git fetch -q $1\\rt-store.git +refs/sent/$2:refs/rt/incoming || exit /b 4"
  echo 'git checkout -q -f --detach refs/rt/incoming || exit /b 5'
  echo 'git clean -fdq'
}

# rt_take_slot <host> <root>: take the first free of the four slots <root>\rt-<tree>-<1..4> and print its path.
# mkdir is atomic, so several sessions, even in one tree, can run at the same time. The caller removes the lock with rt_free_slot in
# its EXIT trap. A run killed hard leaves its lock behind: remove <slot>\.lock when nothing runs there.
rt_take_slot() {
  local slot tree
  tree=$(rt_tree)
  for slot in 1 2 3 4; do
    if ssh "$1" "mkdir $2\\rt-$tree-$slot\\.lock" < /dev/null >/dev/null 2>&1; then printf '%s\n' "$2\\rt-$tree-$slot"; return 0; fi
  done
  echo "all 4 slots of rt-$tree on $1 are locked (runs going on, or stale .lock folders)" >&2
  return 2
}
rt_free_slot() { ssh "$1" "rmdir $2\\.lock" < /dev/null >/dev/null 2>&1 || true; }

# rt_pack_uncommitted <folder>: write rt.patch (the uncommitted changes of tracked files) and, when there are any, rt-untracked.tar
# (untracked, not ignored files) into the folder. The remote side applies them with rt_uncommitted_lines.
rt_pack_uncommitted() {
  git diff HEAD --binary > "$1/rt.patch"
  git ls-files --others --exclude-standard -z > "$1/untracked.lst"
  if [ -s "$1/untracked.lst" ]; then tar --null -T "$1/untracked.lst" -cf "$1/rt-untracked.tar"; fi
}
# rt_uncommitted_lines <remote folder the two files were copied to>. Exit codes: 6 = the patch, 7 = the untracked files.
rt_uncommitted_lines() {
  echo "for %%F in ($1\\rt.patch) do if %%~zF GTR 0 git apply --whitespace=nowarn $1\\rt.patch || exit /b 6"
  echo "if exist $1\\rt-untracked.tar tar -xf $1\\rt-untracked.tar || exit /b 7"
}

# rt_show_log <local copy of a remote log>: why a run brought nothing back, on stderr: the build errors (each once, without the long remote
# paths) when there are any, otherwise the end of the log.
rt_show_log() {
  local errors
  [ -s "$1" ] || { echo "(no log either: $1)" >&2; return 0; }
  errors=$(tr -d '\r' < "$1" | grep -E '(: error [A-Z]+[0-9]+:|^error )' | sed -E 's/ \[[^][]*\]$//; s/ \(https?:[^)]*\)//; s/^.*\\(src|games|tests)\\/\1\\/' | sort -u || true)
  if [ -n "$errors" ]; then
    echo "$(wc -l <<< "$errors") build error(s) (whole log: $1):" >&2
    head -n 40 <<< "$errors" >&2
  else
    echo "the end of $1:" >&2
    tail -n 40 "$1" >&2
  fi
}

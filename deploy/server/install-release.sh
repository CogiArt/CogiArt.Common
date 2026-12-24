#!/usr/bin/env bash
# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#
# Installs one release of an app: <app>-<version>.tar.gz with its .sha256 (required). The archive is checked, unpacked read-only for
# the service and switched in by one rename. On an upgrade the service stops, a backup with a trial restore is made, then the new
# release starts (and migrates). When it does not get healthy, the previous release comes back together with the database as it was:
# restored into a NEW database that takes the app's name, the migrated one is kept beside it. Files of the data folder are not rolled
# back. --rollback switches to the previous release without touching the database. The three newest releases are kept.
#
# Usage (as root): install-release.sh <app.conf> <archive.tar.gz> | --rollback [--check]

set -euo pipefail
umask 022

here="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
readonly here
# shellcheck source=lib.sh
source "$here/lib.sh"

config="${1:?app.conf}"; shift
archive="" rollback=0
for argument in "$@"; do
  case "$argument" in
    --check) CHECK=1 ;;
    --rollback) rollback=1 ;;
    *) [[ -n "$archive" ]] || archive="$argument" ;;
  esac
done
require_root
load_config "$config"
[[ -s "$CONF_DIR/host" ]] || die "Run setup.sh first."
exec 9>"/run/kc-$APP-deploy.lock"
flock -n 9 || die "Another install of $APP is running."

previous=""
[[ ! -L "$CURRENT" ]] || previous="$(readlink -f "$CURRENT")"

if ((rollback)); then
  target="$(find "$RELEASES" -mindepth 1 -maxdepth 1 -type d -name "$APP-*" ! -path "$previous" -printf '%T@ %p\n' | sort -rn | sed -n '1s/^[^ ]* //p')"
  [[ -n "$target" ]] || die "No other release to roll back to."
  change "switch to $(basename "$target") (the database stays as it is)" || exit 0
  switch_release "$target"
  systemctl restart "$UNIT"
  healthy || die "Rolled back to $(basename "$target"), but it does not get healthy."
  echo "Rolled back to $(basename "$target")."
  exit 0
fi

[[ -n "$archive" && -f "$archive" && -f "$archive.sha256" ]] || die "The archive or its .sha256 is missing."
name="$(basename "$archive" .tar.gz)"
[[ "$name" =~ ^$APP-[0-9A-Za-z._-]+$ ]] || die "Unexpected archive name $name."
[[ "$(sha256sum "$archive" | cut -d' ' -f1)" == "$(awk 'NR==1{print $1}' "$archive.sha256")" ]] || die "The checksum does not match; nothing was changed."
entries="$(tar -tzf "$archive")"
if grep -v -E "^$name(/|$)" <<< "$entries" >/dev/null || grep -E '(^|/)\.\.(/|$)' <<< "$entries" >/dev/null; then
  die "The archive holds paths outside $name/."
fi
target="$RELEASES/$name"
[[ ! -e "$target" ]] || die "$name is installed already."
change "install $name into $target and switch to it" || exit 0

work="" switched=0 done_well=0 stopped=0
finish() {
  local status=$?
  trap - EXIT
  if ((!done_well)); then
    if ((switched)); then
      echo "The new release does not work: going back." >&2
      systemctl stop "$UNIT" || true
      if [[ -n "$previous" ]]; then
        echo "Restoring the database. Should this fail, $UNIT stays stopped and the dump as before stays in $work." >&2
        switch_release "$previous"
        replace_database "$work/dump" failed
        systemctl start "$UNIT"
        if healthy; then echo "Back on $(basename "$previous") with the database as before the install." >&2
        else echo "The previous release does not get healthy either; see journalctl -u $UNIT." >&2; fi
      else
        rm -f "$CURRENT"
        echo "There is no previous release; the service is stopped." >&2
      fi
    elif ((stopped)); then
      systemctl start "$UNIT" || true
    fi
    rm -rf -- "$target"
  fi
  [[ -z "$work" ]] || rm -rf -- "$work"
  exit "$status"
}
trap finish EXIT

tar -xzf "$archive" -C "$RELEASES" --no-same-owner
[[ -z "$(find "$target" ! -type f ! -type d -print -quit)" ]] || die "The archive holds links or special files."
chown -R root:root "$target"
chmod -R go-w,a+rX "$target"
# The archive carries its build time; rollback and pruning go by the time of the install.
touch "$target"
[[ -f "$target/$ENTRY" ]] || die "The release has no $ENTRY."

if [[ -n "$previous" ]]; then
  work="$(mktemp -d "$BACKUPS/.rollback-XXXXXX")"
  change "stop $UNIT for the backup before the migration"
  systemctl stop "$UNIT"
  stopped=1
  bash "$here/backup.sh" "$config" pre-deploy --keep-plain "$work"
fi

switch_release "$target"
switched=1
systemctl restart "$UNIT"
healthy || die "$name does not get healthy."
done_well=1

find "$RELEASES" -mindepth 1 -maxdepth 1 -type d -name "$APP-*" ! -path "$target" -printf '%T@ %p\n' | sort -rn | sed -n '3,$s/^[^ ]* //p' \
  | while IFS= read -r old; do echo "change: remove the old release $(basename "$old")"; rm -rf -- "$old"; done
echo "Installed $name."

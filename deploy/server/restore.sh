#!/usr/bin/env bash
# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#
# Restores one backup of an app. Nothing is overwritten: the dump goes into a NEW database that takes the app's name, the present
# one is kept beside it; with --files the data folder is replaced the same way and the present one kept as <folder>.before-<time>.
# The private backup key is needed and is never copied.
#
# Usage (as root): restore.sh <app.conf> <backup.dump.age> --identity <key file> [--files] [--check]

set -euo pipefail
umask 077

# shellcheck source=lib.sh
source "$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)/lib.sh"

config="${1:?app.conf}"; shift
dump="" identity="" with_files=0
while (($#)); do
  case "$1" in
    --identity) identity="${2:?key file}"; shift ;;
    --files) with_files=1 ;;
    --check) CHECK=1 ;;
    *) dump="$1" ;;
  esac
  shift
done
require_root
load_config "$config"
[[ -f "$dump" && "$dump" == *.dump.age ]] || die "Name a .dump.age backup."
[[ -f "$identity" ]] || die "Name the private backup key with --identity."
prefix="${dump%.dump.age}"
checksums="$prefix.sha256"
[[ -f "$checksums" ]] || die "The checksum file $checksums is missing."
(cd "$(dirname "$dump")" && sha256sum --check --quiet "$(basename "$checksums")") || die "The backup does not match its checksum."
change "restore $(basename "$dump") for $APP" || exit 0

install -d -m 0700 "$BACKUPS"
work="$(mktemp -d "$BACKUPS/.restore-XXXXXX")"
trap 'rm -rf -- "$work"; systemctl start "$UNIT" 2>/dev/null || true' EXIT
age --decrypt --identity "$identity" --output "$work/dump" "$dump"
if ((with_files)); then
  age --decrypt --identity "$identity" --output "$work/files.tar.gz" "$prefix.files.tar.gz.age"
fi

change "stop $UNIT"
systemctl stop "$UNIT"
replace_database "$work/dump" before
if ((with_files)); then
  now="$(stamp)"
  install -d -o "$APP" -g "$APP" -m 0700 "$DATA.new-$now"
  tar -C "$DATA.new-$now" -xzf "$work/files.tar.gz" --no-same-owner
  chown -R "$APP:$APP" "$DATA.new-$now"
  change "replace $DATA, keep the present folder as $DATA.before-$now"
  mv -T "$DATA" "$DATA.before-$now"
  mv -T "$DATA.new-$now" "$DATA"
fi
if [[ -e "$CURRENT" ]]; then
  systemctl start "$UNIT"
  healthy || die "Restored, but the app does not get healthy; see journalctl -u $UNIT."
fi
echo "Restored."

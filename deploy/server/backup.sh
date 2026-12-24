#!/usr/bin/env bash
# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#
# One backup of an app: the database and the data folder (with the key ring). Before it counts, the dump is restored into a
# throwaway database and the files archive is read through. Both are encrypted with age to the app's public key, so the server
# holds nothing that opens them later, and a checksum file names both. Backups of this app older than the retention are deleted,
# nothing else. --keep-plain <folder> (used by the release switch) also leaves the checked plain dump in a root-only folder.
#
# Usage (as root): backup.sh <app.conf> [nightly|pre-deploy] [--keep-plain <folder>] [--check]

set -euo pipefail
umask 077

# shellcheck source=lib.sh
source "$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)/lib.sh"

config="${1:?app.conf}"; shift
kind=nightly keep_plain=""
while (($#)); do
  case "$1" in
    nightly|pre-deploy) kind="$1" ;;
    --keep-plain) keep_plain="${2:?folder}"; shift ;;
    --check) CHECK=1 ;;
    *) die "Unknown argument $1." ;;
  esac
  shift
done
require_root
load_config "$config"
require_setup
recipient="$CONF_DIR/backup-recipient.txt"
[[ -s "$recipient" ]] || die "The recipient file $recipient is missing or empty."
# A restore that is not finished may have left database and files apart: such a state is no backup, and no good one is deleted for it.
# The release switch (--keep-plain) still takes its dump, to go back to what was there.
require_whole() {
  [[ -n "$keep_plain" || ! -e "$CLOSED_MARK" ]] \
    || die "A restore of $APP is unfinished; no backup was made and none was deleted. First: $APP-restore --finish"
}
require_whole
change "back up the database $APP and $DATA into $BACKUPS, delete this app's backups older than $RETENTION_DAYS days" || exit 0

lock_app 3600
# A restore may have run while this waited.
require_whole
install -d -m 0700 "$BACKUPS"
require_space
now="$(stamp)"
work="$(mktemp -d "$BACKUPS/.work-XXXXXX")"
trial="${APP}_verify_$(date -u +%Y%m%d%H%M%S)"
trial_created=0
cleanup() {
  rm -rf -- "$work"
  if ((trial_created)); then drop_database "$trial" >/dev/null 2>&1 || true; fi
}
trap cleanup EXIT

dump_database > "$work/dump"
[[ -s "$work/dump" ]] || die "The dump is empty."

exclude=()
for name in $BACKUP_EXCLUDE; do exclude+=("--exclude=./$name"); done
status=0
tar -C "$DATA" "${exclude[@]}" -czf "$work/files.tar.gz" . || status=$?
((status <= 1)) || die "The data folder could not be archived."

count="SELECT count(*) FROM pg_tables WHERE schemaname NOT IN ('pg_catalog', 'information_schema')"
create_database "$trial"
trial_created=1
restore_dump "$trial" "$work/dump"
[[ "$(app_sql "$trial" "$count")" == "$(app_sql "$APP" "$count")" ]] || die "The trial restore has another number of tables."
tar -tzf "$work/files.tar.gz" >/dev/null || die "The files archive cannot be read."
drop_database "$trial"
trial_created=0
echo "Trial restore passed." || true

base="$BACKUPS/$APP-$kind-$now"
age --encrypt --recipients-file "$recipient" --output "$base.dump.age" "$work/dump"
age --encrypt --recipients-file "$recipient" --output "$base.files.tar.gz.age" "$work/files.tar.gz"
(cd "$BACKUPS" && sha256sum "${base##*/}.dump.age" "${base##*/}.files.tar.gz.age" > "${base##*/}.sha256")
[[ -z "$keep_plain" ]] || install -m 0600 "$work/dump" "$keep_plain/dump"

[[ -e "$CLOSED_MARK" ]] || find "$BACKUPS" -maxdepth 1 -type f -mtime "+$((RETENTION_DAYS - 1))" -regextype posix-extended \
  -regex ".*/$APP-(nightly|pre-deploy)-[0-9]{8}T[0-9]{6}Z\.(dump\.age|files\.tar\.gz\.age|sha256)" -delete

echo "Backup written: $base.dump.age and $base.files.tar.gz.age" || true
# Inside an install its own dump folder is still in use; the install reports at its end.
[[ -n "$keep_plain" ]] || report_leftovers

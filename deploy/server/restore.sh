#!/usr/bin/env bash
# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#
# Restores one backup of an app. Nothing is overwritten. First everything is prepared while the app keeps running: the dump goes
# into a NEW database and, with --files, the files into a new folder. Then the service stops and both take the place of the present
# ones, which are kept (<app>_before_<time>, <folder>.before-<time>). When that fails half way it is undone; a database and files
# that do not belong together are never started. The private backup key is needed and is never copied.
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
require_setup
[[ -f "$dump" && "$(basename "$dump")" == "$APP"-*.dump.age ]] || die "Name a $APP-....dump.age backup."
[[ -f "$identity" ]] || die "Name the private backup key with --identity."
prefix="${dump%.dump.age}"
checksums="$prefix.sha256"
[[ -f "$checksums" ]] || die "The checksum file $checksums is missing."
(cd "$(dirname "$dump")" && sha256sum --check --quiet "$(basename "$checksums")") || die "The backup does not match its checksum."
change "restore $(basename "$dump") for $APP" || exit 0
lock_app 0

install -d -m 0700 "$BACKUPS"
files=()
((!with_files)) || files=("$prefix.files.tar.gz.age")
require_space "$dump" "${files[@]}"
work="$(mktemp -d "$BACKUPS/.restore-XXXXXX")"
stopped=0 swapped=0 consistent=1 new_data="" done_well=0 now=""

# The restored database may bring back an access that was ended since: every secret this app issued to another app and every one it holds
# from another app ends, and the owner decides anew. to_end holds what is still to do.
to_end=""
[[ -z "$SAME_MACHINE_SWITCH" ]] || to_end+=" issued"
[[ -z "$CONNECTS_TO" ]] || to_end+=" stored"
end_connections() {
  local part left=""
  for part in $to_end; do
    case "$part" in
      issued) owner_of "$APP" --app-token revoke-all || left+=" $part" ;;
      stored) owner_of "$APP" --app-connection separate-all || left+=" $part" ;;
    esac
  done
  to_end="$left"
}

report_connections() {
  local entry
  if [[ " $to_end " == *" issued "* ]]; then
    say "What $APP issued to other apps was NOT revoked. Do it by hand: $APP-owner --app-token revoke-all"
  elif [[ -n "$SAME_MACHINE_SWITCH" ]]; then
    note "no other app has access to $APP any more; connect each one anew: <other app>-connect $APP --again"
  fi
  if [[ " $to_end " == *" stored "* ]]; then
    say "The secrets $APP holds from other apps were NOT taken. Do it by hand: $APP-owner --app-connection separate-all"
  fi
  for entry in $CONNECTS_TO; do
    note "$APP is no longer connected to ${entry%%=*}; connect it anew: $APP-connect ${entry%%=*} --again"
  done
}

finish() {
  local status=$?
  trap - EXIT
  set +e
  trap '' HUP INT TERM PIPE
  # A signal leaves $? at 0: without the mark of a finished restore every end is a failure.
  ((done_well)) || ((status)) || status=1
  ((swapped)) || [[ -z "$FRESH_DB" ]] || drop_database "$FRESH_DB"
  ((!consistent)) || [[ -z "$new_data" || ! -d "$new_data" ]] || rm -rf -- "$new_data"
  rm -rf -- "$work"
  if ((!consistent)); then
    say "Database and files do not belong together: $UNIT stays stopped."
    if ((swapped)); then say "The database $APP is the restored one; the one as before is $KEPT_DB."
    else say "The database $APP is the one as before."; fi
    say "Data folders (in use before: $DATA.before-$now): $(find "$(dirname "$DATA")" -maxdepth 1 -name "$APP*" | tr '\n' ' ')"
  elif ((stopped)) && [[ -e "$CURRENT" ]]; then
    ((status == 0)) || { systemctl start "$UNIT" && healthy; } || say "$UNIT does not get healthy; see journalctl -u $UNIT."
  fi
  if ((swapped)); then
    # What failed before the start gets a second try, now that the service has migrated the database.
    [[ ! -e "$CURRENT" ]] || end_connections
    report_connections
    [[ -z "$to_end" ]] || ((status)) || status=1
  fi
  report_leftovers
  exit "$status"
}
trap finish EXIT

age --decrypt --identity "$identity" --output "$work/dump" "$dump"
prepare_database "$work/dump" || die "The dump could not be restored; nothing was changed."
now="$(stamp)"
if ((with_files)); then
  age --decrypt --identity "$identity" --output "$work/files.tar.gz" "$prefix.files.tar.gz.age"
  new_data="$DATA.new-$now"
  install -d -o "$APP" -g "$APP" -m 0700 "$new_data"
  tar -C "$new_data" -xzf "$work/files.tar.gz" --no-same-owner
  chown -R "$APP:$APP" "$new_data"
fi

trap '' HUP PIPE
change "stop $UNIT"
stopped=1
systemctl stop "$UNIT"
# Database and folder change places together: no interrupt in between.
trap '' INT TERM
change "the restored database takes the name $APP"
swap_database before || die "The databases could not be renamed; nothing was changed."
swapped=1
if ((with_files)); then
  change "replace $DATA, keep the present folder as $DATA.before-$now"
  moved=0
  if mv -T "$DATA" "$DATA.before-$now"; then
    if mv -T "$new_data" "$DATA"; then moved=1; else mv -T "$DATA.before-$now" "$DATA" || consistent=0; fi
  fi
  if ((!moved)); then
    if unswap_database; then swapped=0; else consistent=0; fi
    die "The data folder could not be replaced."
  fi
fi
trap - INT TERM
if [[ -e "$CURRENT" ]]; then
  # Before the service starts, so that no restored secret signs in.
  end_connections
  systemctl start "$UNIT"
  healthy || die "Restored, but the app does not get healthy; see journalctl -u $UNIT. The database as before is $KEPT_DB."
fi
done_well=1
echo "Restored. The database as before is $KEPT_DB." || true

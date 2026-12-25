#!/usr/bin/env bash
# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#
# Restores one backup of an app. Nothing is overwritten. First everything is prepared while the app keeps running: the dump goes
# into a NEW database and, with --files, the files into a new folder. Then the service stops and both take the place of the present
# ones, which are kept (<app>_before_<time>, <folder>.before-<time>). When that fails half way it is undone; a database and files
# that do not belong together are never started. The private backup key is needed and is never copied.
# The restored database may bring back an access that was ended since. So a mark lies in /etc/<app> from before the databases change
# places until every access to and from other apps is ended, and the service does not start while it lies there, also not after a reboot.
# --finish ends what a run left open and starts the service. When that run ended while database and files changed places, a person has to
# look first which of them are in use, and says so with --files-checked.
#
# Usage (as root): restore.sh <app.conf> <backup.dump.age> --identity <key file> [--files | --database-only] [--check] | --finish [--files-checked] [--check]

set -euo pipefail
umask 077

# shellcheck source=lib.sh
source "$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)/lib.sh"

config="${1:?app.conf}"; shift
dump="" identity="" with_files=0 database_only=0 only_finish=0 files_checked=0
while (($#)); do
  case "$1" in
    --identity) identity="${2:?key file}"; shift ;;
    --files) with_files=1 ;;
    --database-only) database_only=1 ;;
    --finish) only_finish=1 ;;
    --files-checked) files_checked=1 ;;
    --check) CHECK=1 ;;
    *) dump="$1" ;;
  esac
  shift
done
require_root
load_config "$config"
require_setup

((only_finish || !files_checked)) || die "--files-checked belongs to --finish."

# What a person needs to see which database and which files are in use.
say_mixed() {
  say "A restore with files ended while database and files changed places; they may not belong together, and $UNIT stays stopped."
  say "Databases: $(pg -c "SELECT string_agg(datname, ' ' ORDER BY datname) FROM pg_database WHERE datname ~ '^${APP}(_(before|new)_[0-9]{14})?\$'")"
  say "Data folders: $(find "$(dirname "$DATA")" -maxdepth 1 \( -name "$APP" -o -name "$APP.before-*" -o -name "$APP.new-*" \) | sort | tr '\n' ' ')"
  say "In use are the database $APP and the folder $DATA. A database ${APP}_new_<time> means that the databases had not changed places yet; a folder $DATA.new-<time> holds the restored files that are not in use yet. Rename so that both are from the backup or both are as before (README.md, Going back), then: $APP-restore --finish --files-checked"
}

# What a person needs after a way back of a release that did not get to its end.
say_release() {
  local note before="" since="" installed kept replaced database exchanged=0 steps=""
  note="$(find "$BACKUPS" -maxdepth 2 -path '*/.rollback-*/release-before' -printf '%T@ %p\n' | sort -rn | sed -n '1s/^[^ ]* //p')"
  # A full disk can leave the note empty or cut off.
  [[ -z "$note" ]] || read -r before since < "$note" || true
  installed="$(basename "$(readlink -f "$CURRENT")")"
  kept="$(pg -c "SELECT string_agg(datname, ' ' ORDER BY datname) FROM pg_database WHERE datname ~ '^${APP}_failed_[0-9]{14}\$'")"
  say "The way back to the release before did not get to its end; database and installed release may not fit together, and $UNIT stays stopped."
  say "Release installed now: $installed. Databases ${APP}_failed_<time>: ${kept:-none}."
  if [[ -z "$before" || ! "$since" =~ ^[0-9]{14}$ ]]; then
    say "The release before is not on record. Find the dump in $BACKUPS/.rollback-*, make database and release fit (README.md, Going back), then: $APP-restore --finish --files-checked"
    return
  fi
  # A restore that was cut off right after its databases changed places leaves the word in the mark.
  replaced="$(pg -c "SELECT string_agg(datname, ' ' ORDER BY datname) FROM pg_database WHERE datname ~ '^${APP}_before_[0-9]{14}\$'")"
  for database in $replaced; do
    [[ "${database##*_}" < "$since" ]] || {
      say "A restore has put a backup in place of the database since; the one it replaced is $database. Do not put the dump of that install back."
      say "Next: see that $installed is the release for that backup, then: $APP-restore --finish --files-checked"
      return
    }
  done
  for database in $kept; do [[ "${database##*_}" < "$since" ]] || exchanged=1; done
  say "Release before the install: $before. Dump of the database as before the install: ${note%/*}/dump. It belongs to $before."
  [[ "$installed" == "$before" ]] || steps+=" Point $CURRENT at it: ln -sfn $RELEASES/$before $CURRENT."
  if ((exchanged)); then say "The database $APP is already the one as before the install."
  else
    say "The database $APP is still the one migrated for the newer release."
    steps+=" Then put the dump back (README.md, Going back)."
  fi
  say "Next:$steps Then: $APP-restore --finish --files-checked"
}

# A backup from before the app was joined to its house brings the password of that time back.
report_own_sign_in() {
  local state
  [[ -n "$HOUSE_APP" && -e "$CURRENT" && ! -e "$CLOSED_MARK" ]] && release_has way-back || return 0
  state="$(owner_of "$APP" --way-back 2>/dev/null)" || return 0
  state="$(tr -d '\r' <<< "$state")" || return 0
  grep -qx 'owner=own' <<< "$state" || return 0
  if grep -qx 'house-setting=on' <<< "$state"; then
    note "the owner in this backup has a password of their own in $APP; it does not count, as $APP signs in at $HOUSE_APP."
  else
    note "the owner in this backup has a password of their own in $APP, and it counts again: the one of the time of the backup."
  fi
  note "if $APP is to sign in at $HOUSE_APP: $APP-join-house --replace-own-sign-in"
}

if ((only_finish)); then
  [[ -z "$dump$identity" ]] && ((!with_files)) || die "--finish takes no backup."
  if [[ ! -e "$CLOSED_MARK" && ! -e "$REPEAT_MARK" ]]; then echo "No restore of $APP is unfinished."; exit 0; fi
  ! grep -qwE 'issued|stored|disconnect' "$CLOSED_MARK" 2>/dev/null \
    || say "This ends the access of $APP to and from other apps: afterwards every connection and pairing has to be made anew (README.md, Pairing and Connections)."
  change "end the access of $APP to and from other apps, then start $UNIT" || exit 0
  lock_app 0
  if [[ ! -e "$CURRENT" ]]; then
    # Without a release only the word after a look can be taken: no release is installed while the mark says mixed.
    open="$(cat "$CLOSED_MARK" 2>/dev/null || true)"
    if [[ " $open " == *" mixed "* ]]; then
      ((files_checked)) || { say_mixed; exit 1; }
      mark "$CLOSED_MARK" "${open//mixed/}"
      echo "Noted: database and files belong together. Install a release of $APP now; it does the rest before it starts."
      exit 0
    fi
    die "$APP has no release installed; the first one does this before it starts."
  fi
  if [[ -e "$CLOSED_MARK" ]]; then
    open="$(cat "$CLOSED_MARK")"
    if [[ " $open " == *" mixed "* || " $open " == *" release "* ]]; then
      if ((!files_checked)); then
        [[ " $open " != *" mixed "* ]] || say_mixed
        [[ " $open " != *" release "* ]] || say_release
        exit 1
      fi
      open="${open//mixed/}"
      mark "$CLOSED_MARK" "${open//release/}"
    fi
    # As after a restore that ran through: a door a killed run of join-house closed may not be the one of this owner.
    rm -f -- "$JOIN_MARK"
    settle_restore || die "$STILL_CLOSED"
  fi
  systemctl start "$UNIT"
  healthy || die "$UNIT does not get healthy; see journalctl -u $UNIT."
  repeat_ending || die "$STILL_TO_REPEAT"
  echo "Done: $UNIT runs, and no access from before the restore is left."
  report_own_sign_in || true
  exit 0
fi

[[ -f "$dump" && "$(basename "$dump")" == "$APP"-*.dump.age ]] || die "Name a $APP-....dump.age backup."
[[ -f "$identity" ]] || die "Name the private backup key with --identity."
((!with_files || !database_only)) || die "Say --files or --database-only, not both."
# The key ring lies with the files: a database of another moment may hold secrets the present key ring cannot read, silently.
if [[ "$KEYRING_CERTIFICATE" == yes ]] && ((!with_files)); then
  ((database_only)) || die "$APP keeps a key ring: restore with --files, or say --database-only to put back the database alone."
  sign_in_after="pair and connect anew, and set up the authenticator anew if sign-in refuses its code."
  if [[ -n "$HOUSE_APP" && -n "$HOUSE_SIGN_IN_SETTING" ]] && [[ "$(env_value "$ENV_FILE" "$HOUSE_SIGN_IN_SETTING")" =~ ^[Tt][Rr][Uu][Ee]$ ]]; then
    sign_in_after="pair and connect anew. The owner's password and authenticator are at $HOUSE_APP and are not affected."
  fi
  note "only the database is restored. Every secret $APP stored encrypted that the present key ring cannot read is lost without a message: enter AI provider keys, passwords of mail accounts and other services anew, $sign_in_after"
fi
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

# Every secret this app issued to another app and every one it holds from another app ends, and the owner decides anew. So do the
# pairings: a house disconnects every app, and a paired app no longer counts its link as one of this server.
closed_before="$(cat "$CLOSED_MARK" 2>/dev/null || true)"
to_end="${closed_before//mixed/}"
to_end="${to_end//release/}"
# Stays in the mark until the restored database is in place.
unfit=""
[[ " $closed_before " != *" release "* ]] || unfit=" release"
[[ -z "$SAME_MACHINE_SWITCH" ]] || to_end+=" issued"
[[ -z "$CONNECTS_TO" ]] || to_end+=" stored"
# Both, whatever server.conf says: an app without a side of the pairing says so, and that is no failure.
to_end+=" disconnect forget"

# The database in use is the one as before: the mark is as before too.
mark_as_before() {
  if [[ -n "$closed_before" ]]; then mark "$CLOSED_MARK" "$closed_before"; else rm -f -- "$CLOSED_MARK"; fi
}

report_connections() {
  local entry
  if [[ -e "$CLOSED_MARK" ]]; then
    note "$APP has no release yet: the first one ends every access to and from other apps before it starts."
    return 0
  fi
  if [[ -e "$REPEAT_MARK" ]]; then say "$STILL_TO_REPEAT"; return 0; fi
  if release_has connections; then
    [[ -z "$SAME_MACHINE_SWITCH" ]] || note "no other app has access to $APP any more; connect each one anew: <other app>-connect $APP --again"
    for entry in $CONNECTS_TO; do
      note "$APP is no longer connected to ${entry%%=*}; connect it anew: $APP-connect ${entry%%=*} --again"
    done
  fi
  release_has pairing || return 0
  [[ "$IS_HOUSE" != yes ]] || note "no app is paired with $APP any more; pair each one anew: $APP-owner --pair-offer <name of the app> --return-origin https://<its host> | <app>-owner --link-to-house"
  [[ -z "$HOUSE_APP" || -z "$HOUSE_SIGN_IN_SETTING" ]] || { note "pair $APP with $HOUSE_APP anew: $APP-join-house"; return 0; }
  [[ -z "$HOUSE_APP" ]] || note "pair $APP with $HOUSE_APP anew: $HOUSE_APP-owner --pair-offer <name of $APP> --return-origin https://$(public_host) | $APP-owner --link-to-house"
}

finish() {
  local status=$?
  trap - EXIT
  set +e
  trap '' HUP INT TERM PIPE
  stop_commands "$APP" || say "A command of $APP could not be stopped."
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
    say "When both belong together again: $APP-restore --finish --files-checked"
  elif [[ -e "$CLOSED_MARK" && -e "$CURRENT" ]]; then
    say "$STILL_CLOSED"
    ((status)) || status=1
  else
    if ((stopped && status)) && [[ -e "$CURRENT" ]]; then
      { systemctl start "$UNIT" && healthy; } || say "$UNIT does not get healthy; see journalctl -u $UNIT."
    fi
    if ((swapped)); then
      # A database from before the connections has room for the owner's no only now that the service has migrated it.
      [[ ! -e "$CURRENT" ]] || repeat_ending || status=1
      report_connections
      ((status)) || report_own_sign_in
    fi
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
stop_commands "$APP" || die "A command of $APP could not be stopped; nothing was changed."
current_unit || die "systemd could not reload $UNIT; nothing was changed."
change "stop $UNIT"
stopped=1
systemctl stop "$UNIT"
# Database and folder change places together: no interrupt in between.
trap '' INT TERM
unfinished="$to_end"
((!with_files)) || unfinished+=" mixed"
mark "$CLOSED_MARK" "$unfinished$unfit"
change "the restored database takes the name $APP"
if ! swap_database before; then
  # The server may still finish a rename it has not answered for, so the mark stays.
  die "The databases could not be renamed, or that cannot be told yet."
fi
swapped=1
[[ -z "$unfit" ]] || mark "$CLOSED_MARK" "$unfinished"
if ((with_files)); then
  change "replace $DATA, keep the present folder as $DATA.before-$now"
  moved=0
  if mv -T "$DATA" "$DATA.before-$now"; then
    if mv -T "$new_data" "$DATA"; then moved=1; else mv -T "$DATA.before-$now" "$DATA" || consistent=0; fi
  fi
  if ((!moved)); then
    if unswap_database; then
      swapped=0
      ((!consistent)) || mark_as_before
    else
      consistent=0
    fi
    die "The data folder could not be replaced."
  fi
  mark "$CLOSED_MARK" "$to_end"
fi
# The door a killed run of join-house closed was the one of the owner before.
rm -f -- "$JOIN_MARK" || true
watch_interrupt
if [[ -e "$CURRENT" ]]; then
  # Before the service starts, so that no restored secret signs in.
  settle_restore || die "Restored, but the access to and from other apps is not ended. The database as before is $KEPT_DB."
  systemctl start "$UNIT"
  healthy || die "Restored, but the app does not get healthy; see journalctl -u $UNIT. The database as before is $KEPT_DB."
elif [[ -z "${to_end// /}" ]]; then
  rm -f -- "$CLOSED_MARK"
fi
done_well=1
echo "Restored. The database as before is $KEPT_DB." || true

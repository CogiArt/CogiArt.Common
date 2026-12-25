#!/usr/bin/env bash
# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#
# Installs one release of an app: <app>-<version>.tar.gz and its SHA-256 as the build run reports it. Archive and folder must be
# writable by root only, the archive may hold plain files and folders only; it is unpacked read-only for the service and switched in
# by one rename. On an upgrade the service stops, a backup with a trial restore is made, then the new release starts (and migrates).
# When it does not get healthy, the previous release comes back together with the database as it was: restored into a NEW database
# that takes the app's name, the migrated one is kept beside it. Files of the data folder are not rolled back. --rollback switches to
# the release that ran before and leaves the database as it is. The new release, the one before it and the newest other one are kept.
#
# Usage (as root): install-release.sh <app.conf> <archive.tar.gz> <sha256> | --rollback [--check]

set -euo pipefail
umask 022

here="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
readonly here
# shellcheck source=lib.sh
source "$here/lib.sh"

readonly KEY_RING_CHECK_SWITCH="--check-key-ring"
readonly EMERGENCY_LINK_SWITCH="--emergency-link"

config="${1:?app.conf}"; shift
archive="" checksum="" rollback=0
for argument in "$@"; do
  case "$argument" in
    --check) CHECK=1 ;;
    --rollback) rollback=1 ;;
    *)
      if [[ -z "$archive" ]]; then archive="$argument"
      elif [[ -z "$checksum" ]]; then checksum="${argument,,}"
      else die "Unknown argument $argument."; fi ;;
  esac
done
require_root
load_config "$config"
require_setup
((CHECK)) || lock_app 0
# No release is switched to while database and release, or database and files, may not fit together: a second way back would hide
# what restore.sh --finish has to tell about the first one.
! grep -qwE 'release|mixed' "$CLOSED_MARK" 2>/dev/null \
  || die "$APP stays closed: database, files and installed release may not fit together; nothing was changed. First: $APP-restore --finish"

previous=""
[[ ! -L "$CURRENT" ]] || previous="$(readlink -f "$CURRENT")"

# The move of the app's sign-in to its house (move-sign-in.sh). While it runs no release changes; only an app that gives is asked, a
# house lists owner-handover too and has no such command. An installed release that gives no answer (broken, or its database older
# than the program) must not hold the app for ever: it is replaced by a release that knows a running move.
move_unknown=0
if [[ -n "$HOUSE_APP" ]] && release_has owner-handover; then
  moving="$(owner_of "$APP" --move-state)" || moving=""
  case "$(tr -d '\r' <<< "$moving" | sed -n 's/^state=//p')" in
    none | moved) ;;
    running) die "The sign-in of $APP is being moved to $HOUSE_APP; nothing was changed. Finish or undo that first: $APP-move-sign-in" ;;
    *) move_unknown=1 ;;
  esac
fi
# What a release has to know before it is switched to.
require_fit_for_move() { # <release folder>
  local name
  name="$(basename "$1")"
  if ((move_unknown)); then
    release_has owner-handover "$1" \
      || die "$APP cannot tell whether its sign-in is being moved, and $name does not list owner-handover in RELEASE_COMMANDS, so it would not know a running move; nothing was switched. Install a release of $APP that lists it."
    say "NOTE: $APP could not tell whether its sign-in is being moved. $name lists owner-handover: a move that runs stays on record in the database and the sign-in stays closed. Going on; afterwards see $APP-move-sign-in --check."
  fi
  # Once root's file is there, a release that does not know the mark would accept the old password again.
  [[ ! -e "$CONF_DIR/sign-in-at-house" ]] || release_has owner-mark "$1" \
    || die "$name does not list owner-mark in RELEASE_COMMANDS, and the sign-in of $APP has moved to its house; nothing was switched."
  # The same for an app that joined its house by the setting: a release that does not know the setting has its own door open.
  [[ -z "$HOUSE_SIGN_IN_SETTING" || ! "$(env_value "$ENV_FILE" "$HOUSE_SIGN_IN_SETTING")" =~ ^[Tt][Rr][Uu][Ee]$ ]] || release_has way-back "$1" \
    || die "$name does not list way-back in RELEASE_COMMANDS, and $APP signs in at $HOUSE_APP; nothing was switched. $APP-way-back takes the sign-in back first."
}

if ((rollback)); then
  target="$(cat "$BASE/previous" 2>/dev/null || true)"
  [[ -n "$previous" && -n "$target" && -d "$target" && "$target" != "$previous" ]] || die "No release to roll back to."
  require_fit_for_move "$target"
  change "switch to $(basename "$target") (the database stays as it is)" || exit 0
  stop_commands "$APP" || die "A command of $APP could not be stopped; nothing was switched."
  trap '' HUP INT TERM PIPE
  # An older release would take the session of an emergency link for a normal one. The release that runs now ends links and sessions,
  # with its service stopped so that none is opened meanwhile. 8: its database has no table for them yet; 9: the app has no sign-in at
  # a house. Either way there is none.
  if release_has emergency-link "$previous"; then
    systemctl stop "$UNIT"
    ended=0
    command_of_release "$previous" "$EMERGENCY_LINK_SWITCH" revoke-all || ended=$?
    if ((ended != 0 && ended != 8 && ended != 9)); then
      refused="$(basename "$previous") could not end its emergency links (exit code $ended), so nothing was switched"
      [[ ! -e "$CLOSED_MARK" ]] || die "$refused. $STILL_CLOSED"
      { systemctl start "$UNIT" && healthy; } || die "$refused; it does not run again, see journalctl -u $UNIT."
      die "$refused; it runs again."
    fi
  fi
  switch_release "$target"
  if settle_restore && systemctl restart "$UNIT" && healthy; then
    printf '%s\n' "$previous" > "$BASE/previous"
    repeat_ending || say "$STILL_TO_REPEAT"
    say "Rolled back to $(basename "$target")."
    exit 0
  fi
  switch_release "$previous"
  [[ ! -e "$CLOSED_MARK" ]] || die "$STILL_CLOSED"
  systemctl restart "$UNIT"
  healthy || die "$(basename "$target") does not get healthy, and neither does $(basename "$previous") again."
  die "$(basename "$target") does not get healthy; back on $(basename "$previous")."
fi

[[ -n "$archive" && -f "$archive" ]] || die "The archive is missing."
[[ "$checksum" =~ ^[0-9a-f]{64}$ ]] || die "Give the archive's SHA-256, as the build run reports it, after the archive."
for thing in "$archive" "$(dirname "$archive")"; do
  [[ "$(stat -c %u "$thing")" == 0 && -z "$(find "$thing" -maxdepth 0 -perm /022)" ]] \
    || die "$thing must belong to root and be writable by nobody else."
done
name="$(basename "$archive" .tar.gz)"
[[ "$name" =~ ^$APP-[0-9A-Za-z._-]+$ ]] || die "Unexpected archive name $name."
[[ "$(sha256sum "$archive" | cut -d' ' -f1)" == "$checksum" ]] || die "The checksum does not match; nothing was changed."
listing="$(tar -tvzf "$archive")"
! grep -v '^[-d]' <<< "$listing" >/dev/null || die "The archive holds links or special files."
entries="$(tar -tzf "$archive")"
if grep -v -E "^$name(/|$)" <<< "$entries" >/dev/null || grep -E '(^|/)\.\.(/|$)' <<< "$entries" >/dev/null; then
  die "The archive holds paths outside $name/."
fi
target="$RELEASES/$name"
[[ ! -e "$target" ]] || die "$name is installed already."
change "install $name into $target and switch to it" || exit 0

work="" switched=0 done_well=0 stopped=0 keep_work=0
# What a restore left open. The dump before the install is of this moment, so with it these marks come back.
closed_before="$(cat "$CLOSED_MARK" 2>/dev/null || true)" repeat_before="$(cat "$REPEAT_MARK" 2>/dev/null || true)"
pending_before="$(cat "$PENDING_MARK" 2>/dev/null || true)"

# The way back. Nothing may end it early: no failing command, closed output, lost terminal or second Ctrl-C.
# Keeps the service closed, also after a reboot, when database and release may not fit together.
stay_closed() { mark "$CLOSED_MARK" "$closed_before release" || say "The mark $CLOSED_MARK could not be written."; }
FIT_AGAIN="When database and release fit together: $APP-restore --finish --files-checked"
go_back() {
  say "The new release does not work: going back."
  # For restore.sh --finish, when this does not get to its end: the release before, and since when the databases may have changed places.
  [[ -z "$previous" ]] || printf '%s %s\n' "$(basename "$previous")" "$(date -u +%Y%m%d%H%M%S)" > "$work/release-before" \
    || say "The release before could not be noted in $work."
  # No command of the release that goes may still work on the database that comes back.
  if ! stop_commands "$APP"; then
    keep_work=1
    stay_closed
    systemctl stop "$UNIT"
    say "A command of $APP could not be stopped: nothing was switched back, $UNIT stays stopped; the dump as before stays in $work. $FIT_AGAIN"
    return
  fi
  systemctl stop "$UNIT"
  # From before the switch until database and release fit again, so also a run that is killed in between leaves the app closed.
  [[ -z "$previous" ]] || stay_closed
  if [[ -z "$previous" ]]; then
    rm -f "$CURRENT"
    rm -rf -- "$target"
    say "There is no previous release; the service is stopped."
  elif ! switch_release "$previous"; then
    keep_work=1
    say "The release could not be switched back: $UNIT stays stopped; the dump as before stays in $work. $FIT_AGAIN"
  else
    rm -rf -- "$target"
    [[ -z "$repeat_before" ]] || mark "$REPEAT_MARK" "$repeat_before"
    [[ -z "$pending_before" ]] || mark "$PENDING_MARK" "$pending_before"
    if prepare_database "$work/dump" && swap_database failed; then
      # Database and release fit: the mark is as before the install.
      if [[ -n "$closed_before" ]]; then mark "$CLOSED_MARK" "$closed_before"; else rm -f -- "$CLOSED_MARK"; fi
      if ! settle_restore; then
        say "Back on $(basename "$previous") with the database as before the install; the migrated one is $KEPT_DB. $STILL_CLOSED"
        return
      fi
      systemctl start "$UNIT"
      if healthy; then
        repeat_ending || say "$STILL_TO_REPEAT"
        say "Back on $(basename "$previous") with the database as before the install; the migrated one is $KEPT_DB."
      else
        say "The previous release does not get healthy either; see journalctl -u $UNIT."
      fi
    else
      [[ -z "$FRESH_DB" ]] || drop_database "$FRESH_DB"
      keep_work=1
      say "The database was not restored: $UNIT stays stopped, also after a reboot; the dump as before stays in $work. $FIT_AGAIN"
    fi
  fi
}

finish() {
  local status=$?
  trap - EXIT
  set +e
  trap '' HUP INT TERM PIPE
  if ((!done_well)); then
    ((status)) || status=1
    if ((switched)); then
      go_back
    else
      rm -rf -- "$target"
      if ((stopped)); then
        if [[ -e "$CLOSED_MARK" ]]; then say "Nothing was switched. $STILL_CLOSED"
        elif systemctl start "$UNIT" && healthy; then say "Nothing was switched; $(basename "$previous") runs again."
        else say "Nothing was switched, but $(basename "$previous") does not get healthy again; see journalctl -u $UNIT."; fi
      fi
    fi
  fi
  [[ -z "$work" ]] || ((keep_work)) || rm -rf -- "$work"
  report_leftovers
  exit "$status"
}
trap finish EXIT

tar -xzf "$archive" -C "$RELEASES" --no-same-owner
chown -R root:root "$target"
chmod -R go-w,a+rX "$target"
chmod -R ug-s "$target"
# The archive carries its build time; pruning goes by the time of the install.
touch "$target"
[[ -f "$target/$ENTRY" ]] || die "The release has no $ENTRY."
require_fit_for_move "$target"

# Before anything is switched: whether the new release can open the key ring. Only a release that lists the check is asked. The word it
# prints decides, not its exit code (yes 0, no 1, empty 2, lost 3, unknown 4). Without a key the check asks the
# database: "empty" means nothing protected is there ("lost": something is, its keys are gone). "empty" goes on for a first installation only.
if [[ "$KEYRING_CERTIFICATE" == yes ]] && release_has key-ring-check "$target"; then
  answer="$(command_of_release "$target" "$KEY_RING_CHECK_SWITCH" || true)"
  answer="$(tr -d '\r' <<< "$answer" | grep -xE 'yes|empty|no|lost|unknown' | tail -1 || true)"
  [[ "$answer" == yes || ( "$answer" == empty && -z "$previous" ) ]] \
    || die "$name cannot open the key ring of $APP or the secrets stored with it (its check answered: ${answer:-nothing usable}); nothing was switched. See the README of CogiArt.Common, \"A lost key ring certificate\" and \"Key ring check of a new release\"."
fi

[[ -z "$previous" ]] || require_space
# From here on a lost terminal does not stop the job.
trap '' HUP PIPE
if [[ -n "$previous" ]]; then
  work="$(mktemp -d "$BACKUPS/.rollback-XXXXXX")"
  change "stop $UNIT for the backup before the migration"
  stopped=1
  systemctl stop "$UNIT"
  bash "$here/backup.sh" "$config" pre-deploy --keep-plain "$work"
fi

stop_commands "$APP" || die "A command of $APP could not be stopped; nothing was switched."
current_unit || die "systemd could not reload $UNIT; nothing was switched."
switched=1
switch_release "$target"
settle_restore || die "$name could not end the access to and from other apps that a restore brought back."
systemctl restart "$UNIT"
healthy || die "$name does not get healthy."
done_well=1
repeat_ending || say "$STILL_TO_REPEAT"
[[ -z "$previous" ]] || printf '%s\n' "$previous" > "$BASE/previous"

others=3
[[ -z "$previous" ]] || others=2
find "$RELEASES" -mindepth 1 -maxdepth 1 -type d -name "$APP-*" ! -path "$target" ! -path "${previous:-$target}" -printf '%T@ %p\n' \
  | sort -rn | sed -n "$others,\$s/^[^ ]* //p" \
  | while IFS= read -r old; do say "change: remove the old release $(basename "$old")"; rm -rf -- "$old"; done
say "Installed $name."
# A release changes the app only: app.conf and the server scripts take effect by another run of setup.
if [[ -f "$target/deploy/app.conf" && -d "$target/deploy/server" ]] \
  && [[ "$(setup_sum "$target/deploy/app.conf" "$target/deploy/server" 2>/dev/null)" != "$(cat "$CONF_DIR/setup.sum" 2>/dev/null)" ]]; then
  say "NOTE: deploy/app.conf or deploy/server differ from the last setup. Run:"
  say "  bash $target/deploy/server/setup.sh $target/deploy/app.conf $(cat "$CONF_DIR/host" 2>/dev/null || echo '<public-host>')"
fi

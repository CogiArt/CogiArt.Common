#!/usr/bin/env bash
# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#
# Moves the owner's sign-in of an app to the house of this server: the app gives, the house takes, root only connects the two.
# The message with the owner's password hash and authenticator secret goes through one pipe between the two commands; this script
# never reads it. The app's door is closed before the message is made and is opened again only when the house says it has not taken
# it, or has no account. A run that was cut at any point is finished, or undone, by running the command again: the app and the house
# are asked where they stand, nothing is remembered here. --check only says whether a run could start, and changes nothing.
# The configuration file needs two lines, APP and HOUSE_APP, so an app that these scripts did not set up can give as well. Both apps
# are reached as /usr/local/sbin/<app>-owner and -backup, with their releases in /opt/<app> and their lock /run/kc/<app>.lock.
#
# Usage (as root): move-sign-in.sh <configuration file> [--check]

set -euo pipefail
umask 077

# shellcheck source=lib.sh
source "$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)/lib.sh"

config="${1:?configuration file}"; shift
while (($#)); do
  case "$1" in
    --check) CHECK=1 ;;
    *) die "Unknown argument $1." ;;
  esac
  shift
done
require_root
[[ -f "$config" ]] && root_only "$config" || die "$config is missing, or does not belong to root alone."
APP="$(conf_value "$config" APP)" HOUSE_APP="$(conf_value "$config" HOUSE_APP)"
for name in "$APP" "$HOUSE_APP"; do
  [[ "$name" =~ ^[a-z][a-z0-9_]{1,30}$ ]] || die "$config needs APP=<app> and HOUSE_APP=<house>."
done
[[ "$APP" != "$HOUSE_APP" ]] || die "APP and HOUSE_APP must differ."
readonly root_file="/etc/$APP/sign-in-at-house"
readonly number_shape='^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$'
export KC_COMMAND_SECONDS="${KC_COMMAND_SECONDS:-120}"

# Checked before any command is run: a release without it would start a second server.
root_only "/etc/$APP" || die "/etc/$APP is missing, or does not belong to root alone."
[[ -x "/usr/local/sbin/$APP-owner" && -x "/usr/local/sbin/$APP-backup" && -e "/opt/$APP/current" ]] \
  || die "$APP is not installed here with $APP-owner, $APP-backup and a release."
require_partner "$HOUSE_APP"
# Held from here on, so the releases judged below are the ones the move meets.
((CHECK)) || lock_apps 0 "$APP" "$HOUSE_APP" || die "Another install, backup, restore or move of $APP or $HOUSE_APP is running."
for name in "$APP" "$HOUSE_APP"; do
  release_has owner-handover "/opt/$name/current" \
    || die "The installed release of $name does not list owner-handover in RELEASE_COMMANDS; nothing was changed."
done
# The release a rollback would switch to has to know the mark, or it would open the door again.
current="$(readlink -f "/opt/$APP/current")"
rollback="$(cat "/opt/$APP/previous" 2>/dev/null || true)"
[[ -n "$rollback" && -d "$rollback" ]] || rollback="$(find "/opt/$APP/releases" -mindepth 1 -maxdepth 1 -type d -name "$APP-*" ! -path "$current" \
  -printf '%T@ %p\n' | sort -rn | sed -n '1s/^[^ ]* //p')"
[[ ! -d "$rollback" || "$rollback" -ef "$current" ]] || release_has owner-mark "$rollback" \
  || die "The release $APP would roll back to, $(basename "$rollback"), does not list owner-mark in RELEASE_COMMANDS; nothing was changed. Install one more release of $APP."
require_finished "$APP" "$HOUSE_APP"
# Commands an interrupted run left behind.
((CHECK)) || stop_commands "$APP" "$HOUSE_APP" || die "A command of $APP or $HOUSE_APP could not be stopped; nothing was changed."
systemctl is-active --quiet "$HOUSE_APP.service" || die "$HOUSE_APP.service does not run; start it first. Nothing was changed."

value_of() { tr -d '\r' <<< "$1" | sed -n "s/^$2=//p"; }

state="" number=""
read_move() {
  local answer
  answer="$(owner_of "$APP" --move-state)" || die "$APP cannot tell the state of a move. Run this again when the cause is solved."
  state="$(value_of "$answer" state)" number="$(value_of "$answer" handover)"
  [[ "$state" == none || "$state" == moved || ("$state" == running && "$number" =~ $number_shape) ]] \
    || die "$APP does not tell the state of a move. Run this again when the cause is solved."
}
backup_of() { KC_LOCK_HELD="$1" "/usr/local/sbin/$1-backup" pre-deploy < /dev/null; }
# Word and exit code together: a command ended by a signal may answer 0 and say nothing. What the house says for a person is shown
# only with an unclear answer: to "account=present" it says that nothing was changed, which reads like a refusal in the middle of a move.
import_check() {
  local answer status=0 said
  said="$(mktemp)"
  answer="$(owner_of "$HOUSE_APP" --owner-import --check 2> "$said")" || status=$?
  case "$status $(value_of "$answer" account)" in
    "0 none") echo none ;;
    "6 present") echo present ;;
    *) cat "$said" >&2; echo "unclear, exit code $status" ;;
  esac
  rm -f -- "$said"
}
# The word decides, not the exit code.
house_has() {
  local answer
  answer="$(owner_of "$HOUSE_APP" --owner-handover "$number")" || true
  value_of "$answer" handover
}
readonly way_out="The way out without the house, at a terminal: $APP-owner --move-back --confirm (a new password)."
stays_closed() { die "$1 Nothing was switched; $APP takes no sign-in until the move ends. Run this again when the cause is solved. $way_out"; }
open_again() { # <why>
  local answer
  answer="$(owner_of "$APP" --move-abort "$number")" || stays_closed "$1 $APP did not open its door again."
  [[ "$(value_of "$answer" move-abort)" == "done" ]] || stays_closed "$1 $APP does not say that its door is open again."
  read_move
  [[ "$state" == none ]] || stays_closed "$1 $APP does not say that its door is open again."
  say "$1 $APP is open again."
}

ready() {
  local answer status
  # A database from before the move: the move is decided all the same, and without the file the old password would be valid again.
  [[ ! -e "$root_file" ]] || die "$root_file exists although $APP shows no move: the move is decided, keep that file. A backup of $APP from before the move looks like this until $APP has started. Start the service of $APP once (restart it if it runs), with a release that lists owner-handover: it completes the switch by itself. Then run this again. The way out without the house, at a terminal: $APP-owner --move-back --confirm. Nothing was changed."
  answer="$(owner_of "$APP" --move-state --ask-house)" || die "$APP cannot tell its link to the house; nothing was changed."
  [[ "$(value_of "$answer" house-link)" == paired && "$(value_of "$answer" house-answer)" == holds ]] \
    || die "The link of $APP to $HOUSE_APP does not stand; pair them first. Nothing was changed."
  status="$(import_check)"
  [[ "$status" != present ]] || die "$HOUSE_APP has an account already; this move goes into a house without one. Nothing was changed."
  [[ "$status" == none ]] || die "$HOUSE_APP cannot take a sign-in now (--owner-import --check: $status); nothing was changed."
}

# Steps 4 and 4a: what the house says about the number. Returns 1 when the house has not taken it and the app is open again, so a run
# may begin anew; a house without the account after all ends the run.
house_holds() { # <why the import failed, or empty>
  local answer status
  answer="$(house_has)"
  case "$answer" in
    received) ;;
    not-received) open_again "$HOUSE_APP has not taken the sign-in over.$1"; return 1 ;;
    *) stays_closed "$HOUSE_APP cannot tell whether it has taken the sign-in over." ;;
  esac
  # Received alone is not enough: the house may have been reset since.
  status="$(import_check)"
  [[ "$status" != none ]] || { open_again "$HOUSE_APP has no account."; exit 1; }
  [[ "$status" == present ]] || stays_closed "$HOUSE_APP cannot say that it has the account (--owner-import --check: $status)."
  say "Checked: the account is in $HOUSE_APP."
}

write_root_file() {
  change "write $root_file"
  # The service reads it and does not start when it cannot, so the rights are set and never left to the umask. Whole or not at all.
  printf '%s\n' "$number" > "$root_file.next" && chown root:root "$root_file.next" && chmod 0644 "$root_file.next" \
    && sync -- "$root_file.next" && mv -f -- "$root_file.next" "$root_file" && sync -- "/etc/$APP" \
    || stays_closed "$root_file could not be written."
}
commit() {
  local failed="$HOUSE_APP has the account and $APP takes no sign-in."
  [[ "$(tr -d '\r' < "$root_file")" == "$number" ]] \
    || die "$root_file names another handover than the running move, so nothing was switched. $failed Keep the file. $way_out"
  change "switch the sign-in of $APP to $HOUSE_APP"
  local answer
  answer="$(owner_of "$APP" --move-commit "$number")" || die "$APP did not switch. $failed Run this again. $way_out"
  [[ "$(value_of "$answer" move-commit)" == "done" ]] || die "$APP does not say that it has switched. $failed Run this again. $way_out"
  read_move
  [[ "$state" == moved ]] || die "$APP does not say that it has switched. $failed Run this again. $way_out"
}
house_backup() {
  local account
  account="$(import_check)"
  [[ "$account" == present ]] || die "$APP has moved its sign-in, but $HOUSE_APP does not say that it has the account (--owner-import --check: $account), so it was not backed up. Without the account in the house, restore the backup of $HOUSE_APP made after the move. $way_out"
  say "Checked: the account is in $HOUSE_APP."
  change "back up $HOUSE_APP, which now holds the account"
  backup_of "$HOUSE_APP" \
    || die "The move is done and stays, but the backup of $HOUSE_APP failed: until one succeeds, the account is in no backup made after the move. Solve the cause and run this again."
  echo "The owner of $APP now signs in at $HOUSE_APP."
  if release_has emergency-link "/opt/$APP/current"; then
    echo "If $HOUSE_APP cannot let the owner in: $APP-owner --emergency-link, as root at a terminal, gives a link that opens $APP once."
  fi
}

read_move
if ((CHECK)); then
  case "$state" in
    moved) echo "Moved already; a run would only back up $HOUSE_APP." ;;
    running) echo "A move is running and $APP takes no sign-in; a run would finish or undo it." ;;
    none)
      ready
      echo "Ready: $APP can hand its sign-in to $HOUSE_APP. Nothing was changed. After the move:"
      echo "- Everyone signed in to $APP is signed out once."
      echo "- The password, the authenticator code and the recovery codes then count at $HOUSE_APP, no longer in $APP."
      echo "- Passkeys stay in $APP; $HOUSE_APP gets none."
      ;;
  esac
  exit 0
fi

# A lost terminal does not stop the job.
trap '' HUP PIPE
if [[ "$state" == moved ]]; then
  house_backup
  exit 0
fi
if [[ "$state" == running ]]; then
  if [[ -e "$root_file" ]]; then
    commit
    house_backup
    exit 0
  fi
  if house_holds ""; then
    write_root_file
    commit
    house_backup
    exit 0
  fi
fi

ready
change "back up $APP and $HOUSE_APP"
backup_of "$APP" || die "The backup of $APP failed; nothing was changed."
backup_of "$HOUSE_APP" || die "The backup of $HOUSE_APP failed; nothing was changed."

change "close the sign-in of $APP and begin the move"
answer="$(owner_of "$APP" --move-begin)" || die "$APP did not begin the move (exit code $?). Run this again; it first asks where $APP stands."
number="$(value_of "$answer" handover)"
[[ "$number" =~ $number_shape ]] || die "$APP named no handover number. Run this again; it first asks where $APP stands."

change "hand the sign-in of $APP to $HOUSE_APP (handover $number)"
"/usr/local/sbin/$APP-owner" --move-export < /dev/null | "/usr/local/sbin/$HOUSE_APP-owner" --owner-import > /dev/null \
  && sides=("${PIPESTATUS[@]}") || sides=("${PIPESTATUS[@]}")
failed=""
if ((sides[0] || sides[1])); then
  # A command that lost its caller may still run: an import that ends after the app is open again would open both doors.
  stop_commands "$APP" "$HOUSE_APP" || stays_closed "A command of $APP or $HOUSE_APP could not be stopped."
  failed=" The export ended with ${sides[0]}, the import with ${sides[1]}."
fi
house_holds "$failed" || exit 1
write_root_file
commit
house_backup

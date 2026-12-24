#!/usr/bin/env bash
# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#
# Hands an app's sign-in to the house of this server (HOUSE_APP). The setting comes first: the service stops, starts again with it and
# is closed from then on. Then the house offers a code that goes through a pipe into the app, and the house is asked whether the link
# holds. Whatever fails after the setting leaves the app closed; running the command again goes on, also when only the house stored the
# link, and way-back.sh leads out. An app whose owner has a password of its own is refused and nothing changes. It never prints a code.
#
# Usage (as root): join-house.sh <app.conf>

set -euo pipefail
umask 077

# shellcheck source=lib.sh
source "$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)/lib.sh"

config="${1:?app.conf}"; shift
(($# == 0)) || die "Unknown argument $1."
require_root
load_config "$config"
require_setup
[[ -n "$HOUSE_APP" ]] || die "HOUSE_APP in the app.conf of $APP names no house; nothing was changed."
[[ -n "$HOUSE_SIGN_IN_SETTING" ]] || die "HOUSE_SIGN_IN_SETTING in the app.conf of $APP has to name its setting for the sign-in at the house; nothing was changed."
[[ -e "$CURRENT" ]] || die "$APP has no release installed; nothing was changed."
require_partner "$HOUSE_APP"
for needed in pairing way-back; do
  release_has "$needed" || die "The installed release of $APP does not list $needed in RELEASE_COMMANDS, so no command of it was run. Nothing was changed."
done
release_has pairing "/opt/$HOUSE_APP/current" \
  || die "The installed release of $HOUSE_APP does not list pairing in RELEASE_COMMANDS, so no command of it was run. Nothing was changed."
house_host="$(partner_host "$HOUSE_APP")"
grep -Fx -- "127.0.0.1 $house_host" "$CONF_DIR/hosts" > /dev/null 2>&1 \
  || die "$APP does not reach $HOUSE_APP on this server yet: run setup.sh for $APP again. Nothing was changed."

lock_apps 0 "$APP" "$HOUSE_APP" || die "Another install, backup, restore or renewal of $APP or $HOUSE_APP is running."
require_finished "$APP" "$HOUSE_APP"
stop_commands "$APP" || die "A command of $APP could not be stopped; nothing was changed."
systemctl is-active --quiet "$HOUSE_APP.service" || die "$HOUSE_APP.service does not run; start it first. Nothing was changed."

value_of() { tr -d '\r' <<< "$1" | sed -n "s/^$2=//p" | tail -1; }

# What the app says about itself, and with it the house about the link. A release that does not say all of it is refused.
setting="" owner="" link="" name="" holds=""
read_state() {
  local answer
  answer="$(owner_of "$APP" --way-back --ask-house)" || return 1
  setting="$(value_of "$answer" house-setting)" owner="$(value_of "$answer" owner)" link="$(value_of "$answer" house-link)"
  name="$(value_of "$answer" app-name)" holds="$(value_of "$answer" house-answer)"
  [[ "$setting" =~ ^(on|off)$ && "$owner" =~ ^(none|own|house)$ && "$link" =~ ^(none|paired)$ && -n "$name" && "$name" != -* \
    && "$holds" =~ ^(none|holds|ended|unreachable)$ ]] \
    || { say "The installed release of $APP does not tell all of its state (setting, owner, link, name, answer of the house); a newer one does."; return 1; }
}
refuse_own() {
  [[ "$owner" == own ]] || return 0
  say "$APP has an owner with a password of their own; $1. This command joins an app without an owner. Moving an owner's sign-in to the house is another step."
  [[ "$setting" != on ]] || say "$APP is closed by $HOUSE_SIGN_IN_SETTING, for example after a restore of a backup from before the house: $APP-way-back removes that owner and opens the setup, then this command can run."
  exit 3
}
closed() {
  say "error: $1"
  say "$APP takes no sign-in until it is joined. When the cause is solved, run $APP-join-house again; $APP-way-back leads out without the house."
  exit 1
}
say_ready() {
  local answer
  echo "$APP signs its owner in at $HOUSE_APP (https://$house_host)."
  # The dry run of the reset changes nothing; its owner line is all that is read.
  answer="$(owner_of "$HOUSE_APP" --reset-owner 2>/dev/null)" || answer=""
  [[ "$(value_of "$answer" owner)" != none ]] \
    || echo "$HOUSE_APP has no owner yet. Set it up or take it over, then run $APP-join-house once more: a house may end every link when it gets its owner, and $APP is then paired anew."
}

read_state || die "$APP cannot tell its state; nothing was changed. A database older than the release: start $APP once, then run this again."
refuse_own "nothing was changed"
if [[ "$setting" == on && "$owner" == house && "$link" == paired ]]; then
  [[ "$holds" != unreachable ]] || die "$APP is paired, but $HOUSE_APP gave no answer; nothing was changed. See journalctl -u $HOUSE_APP."
  if [[ "$holds" == holds ]]; then
    if ! systemctl is-active --quiet "$UNIT" || older_than "$APP" "$ENV_FILE"; then
      restart_app "$APP" || closed "$UNIT does not get healthy; see journalctl -u $UNIT."
    fi
    echo "Already joined; the pairing was left as it is."
    say_ready
    exit 0
  fi
  echo "$HOUSE_APP ended the earlier link of $APP; it is paired anew."
fi

# From here on a lost terminal does not stop the job.
trap '' HUP PIPE
if [[ "$setting" != on ]]; then
  change "stop $UNIT"
  systemctl stop "$UNIT"
  start_again() { systemctl start "$UNIT" || say "$UNIT does not start again; see journalctl -u $UNIT."; }
  # Asked again now that nobody can choose a password meanwhile.
  read_state || { start_again; die "$APP cannot tell its state any more; the setting was not changed."; }
  [[ "$owner" != own ]] || { start_again; refuse_own "nothing was changed"; }
  change "set $HOUSE_SIGN_IN_SETTING=true in $ENV_FILE"
  env_set "$ENV_FILE" "$HOUSE_SIGN_IN_SETTING" true || { start_again; die "$ENV_FILE could not be written; nothing was changed."; }
  read_state || closed "$APP cannot tell its state with the new setting; $UNIT stays stopped."
  [[ "$setting" == on ]] || closed "$APP does not take $HOUSE_SIGN_IN_SETTING from $ENV_FILE (set to off somewhere else?); $UNIT stays stopped."
  change "start $UNIT"
  systemctl start "$UNIT" || closed "$UNIT does not start; see journalctl -u $UNIT."
  healthy || closed "$UNIT does not get healthy; see journalctl -u $UNIT."
elif ! systemctl is-active --quiet "$UNIT" || older_than "$APP" "$ENV_FILE"; then
  restart_app "$APP" || closed "$UNIT does not get healthy; see journalctl -u $UNIT."
fi

# The code is in no argument, variable, file or log. The house replaces an earlier link of this app, also one the app never stored, and
# refuses when another app uses the address.
change "pair $APP with $HOUSE_APP"
KC_COMMAND_SECONDS="${KC_COMMAND_SECONDS:-120}"
export KC_COMMAND_SECONDS
"/usr/local/sbin/$HOUSE_APP-owner" --pair-offer "$name" --return-origin "https://$(public_host)" < /dev/null \
  | "/usr/local/sbin/$APP-owner" --link-to-house && sides=("${PIPESTATUS[@]}") || sides=("${PIPESTATUS[@]}")
((sides[0] == 0)) || closed "$HOUSE_APP offered no pairing (exit code ${sides[0]})."
((sides[1] == 0)) || closed "$APP was not paired (exit code ${sides[1]})."

read_state || closed "$APP cannot tell its state after the pairing."
[[ "$setting" == on && "$owner" == house && "$link" == paired ]] || closed "$APP does not say that it signs in at the house (setting $setting, owner $owner, link $link)."
[[ "$holds" == holds ]] || closed "$HOUSE_APP did not confirm the link (answer: $holds)."
say_ready

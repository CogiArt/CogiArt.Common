#!/usr/bin/env bash
# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#
# Hands an app's sign-in to the house of this server (HOUSE_APP). The setting comes first: the service stops, starts again with it and
# is closed from then on. Then the house offers a code that goes through a pipe into the app, and the house is asked whether the link
# holds. Whatever fails after the setting leaves the app closed; running the command again goes on, also when only the house stored the
# link, and way-back.sh leads out. It never prints a code.
#
# An app whose owner has a password of its own is refused and nothing changes, unless --replace-own-sign-in says that the house is to
# take its place. Then the house must have an account already: the app that was set up first sets the password, so without one there the
# app keeps its own. When such a run fails or is interrupted before the app belongs to the house, it takes back the link it made and
# opens the app's own door again; after a run that was killed (JOIN_MARK in lib.sh) the next one does. An app root had linked before
# stays closed once the pairing has begun, because that link is not this command's to remove; when it no longer counts, the door opens.
#
# Usage (as root): join-house.sh <app.conf> [--replace-own-sign-in]

set -euo pipefail
umask 077

# shellcheck source=lib.sh
source "$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)/lib.sh"

config="${1:?app.conf}"; shift
replace_own=0
while (($#)); do
  case "$1" in
    --replace-own-sign-in) replace_own=1 ;;
    *) die "Unknown argument $1." ;;
  esac
  shift
done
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
value_of() { tr -d '\r' <<< "$1" | sed -n "s/^$2=//p" | tail -1; }

# What the app says about itself, and with it the house about the link. A release that does not say all of it is refused.
# held: also a link whose pairing did not end. A release that does not say it is refused where that has to be known.
setting="" owner="" link="" name="" holds="" held=""
read_state() {
  local answer
  answer="$(owner_of "$APP" --way-back --ask-house)" || return 1
  setting="$(value_of "$answer" house-setting)" owner="$(value_of "$answer" owner)" link="$(value_of "$answer" house-link)"
  name="$(value_of "$answer" app-name)" holds="$(value_of "$answer" house-answer)" held="$(value_of "$answer" house-link-held)"
  [[ "$setting" =~ ^(on|off)$ && "$owner" =~ ^(none|own|house)$ && "$link" =~ ^(none|paired)$ && -n "$name" && "$name" != -* \
    && "$holds" =~ ^(none|holds|ended|unreachable)$ ]] \
    || { say "The installed release of $APP does not tell all of its state (setting, owner, link, name, answer of the house); a newer one does."; return 1; }
}
what_stays="The AI access (tokens), paired devices and connected apps of $APP stay; check them in the settings of $APP."
refuse_own() {
  [[ "$owner" == own ]] || return 0
  if ((replace_own)); then
    refuse_without_account "$1"
    return 0
  fi
  say "$APP has an owner with a password of their own; $1. This command joins an app without an owner. Moving an owner's sign-in to the house is another step."
  [[ "$setting" != on ]] || ((gives_back)) || say "$APP is closed by $HOUSE_SIGN_IN_SETTING, for example after a restore of a backup from before the house: $APP-way-back removes that owner and opens the setup, then this command can run."
  say "When $HOUSE_APP has an account and is to take the place of that password: $APP-join-house --replace-own-sign-in. Then only $HOUSE_APP signs in. The password, authenticator and recovery codes of $APP no longer count; a release that knows this removes them with the first sign-in from there. $what_stays"
  exit 3
}
# Only the plain word counts that the house has an account of its own; no answer is a no. The dry run of the reset changes nothing.
refuse_without_account() {
  local answer
  answer="$(owner_of "$HOUSE_APP" --reset-owner 2>/dev/null)" || answer=""
  case "$(value_of "$answer" owner)" in
    own) return 0 ;;
    none)
      say "$HOUSE_APP has no account yet; $1. The app that was set up first sets the password for all apps, so the password of $APP must not go now: nobody could sign in. Set up $HOUSE_APP first, then run this again."
      ! release_has owner-handover || say "Or $HOUSE_APP takes over the password of $APP: $APP-move-sign-in --check says what that needs."
      ;;
    *) say "$HOUSE_APP does not say that it has an account of its own; $1. Without one there nobody could sign in to $APP." ;;
  esac
  exit 3
}
# Set while a run may have closed the own door of an app that had one: see open_again.
gives_back=0
# What JOIN_MARK says: "own" until the pairing begins, then whether the app held a link before it.
readonly UNPAIRED="own" LINK_IS_NEW="own link-none" LINK_WAS_THERE="own link-before"
begun="$UNPAIRED"
# Set when the link from before the pairing no longer counts.
lost=0
# Whether no link of an unfinished pairing is left, so that the own door may open. A link from before is never taken away here.
no_link_left() {
  case "$begun" in
    "$UNPAIRED") return 0 ;;
    "$LINK_IS_NEW")
      owner_of "$APP" --forget-same-server && read_state && [[ "$owner" == own && "$link" == none && "$held" == no ]] && return 0
      say "The connection this run made with $HOUSE_APP could not be taken back, so the own door of $APP was not opened again."
      ;;
    *)
      if [[ "$link" == none && "$held" == no ]]; then lost=1; return 0; fi
      say "$APP had a connection with $HOUSE_APP before the pairing began. Whether it holds that one or the new one is not certain, so nothing was removed and the own door of $APP was not opened again."
      say "To keep the password of $APP instead: $APP-owner --forget-same-server, then $APP-join-house without a switch opens its own door again."
      ;;
  esac
  return 1
}
closed() {
  say "error: $1"
  ((gives_back)) || { say_closed; say_still; }
  exit 1
}
say_still() { systemctl is-active --quiet "$UNIT" || say "$UNIT is not running; when the cause is solved, the next run starts it."; }
say_closed() {
  local again="$APP-join-house"
  [[ "$owner" != own ]] || again+=" --replace-own-sign-in"
  say "$APP takes no sign-in until it is joined. When the cause is solved, run $again again; $APP-way-back leads out without the house."
}
# The end of a run that did not join an app with a password of its own. As long as the app does not say that its owner comes from the
# house, that password holds, and the door a run closed opens again. The service stands still meanwhile, so nobody signs in between
# the answer and the opening. When something of the app cannot be stopped, a pairing may still be under way: then nothing is opened.
open_again() {
  local status=$? still=1 settled=0 as_before=" as before"
  trap '' HUP INT TERM PIPE
  trap - EXIT
  set +e
  stop_commands "$APP" || { say "A command of $APP could not be stopped."; still=0; }
  systemctl stop "$UNIT" || { say "$UNIT could not be stopped."; still=0; }
  if ((!still)) || ! read_state; then
    if own_door_shut; then
      say "It is not certain whose sign-in $APP has now, so its own door was not opened again."
      owner=own
      say_closed
    else
      say "$APP was not joined; $HOUSE_SIGN_IN_SETTING was not turned on."
    fi
  elif [[ "$owner" != own ]]; then
    settled=1
    if [[ "$setting" == on && "$link" == paired && "$holds" == holds ]]; then say "$APP is joined to $HOUSE_APP; the run ended before it could say so."
    else say_closed; fi
  elif ! no_link_left; then
    say_closed
  elif own_door_shut && ! env_set "$ENV_FILE" "$HOUSE_SIGN_IN_SETTING" false; then
    say "$ENV_FILE could not be written: run $APP-join-house again, or set $HOUSE_SIGN_IN_SETTING=false there and restart $UNIT; then the password of $APP holds as before."
  else
    settled=1
    # The door is open: whatever comes now, no later run is to look for a link of this pairing.
    [[ ! -e "$JOIN_MARK" ]] || mark "$JOIN_MARK" "$UNPAIRED" || true
    ((!lost)) || as_before=""
    say "$APP was not joined and signs in with its own password$as_before. When the cause is solved, run $APP-join-house --replace-own-sign-in again."
    # A link that only lost its word of being one of this server is still there and gets an answer.
    if ((lost)); then
      if [[ "$holds" == none ]]; then say "The connection $APP had with $HOUSE_APP before the pairing is gone."
      else say "The connection $APP has with $HOUSE_APP no longer counts as one of this server, so $HOUSE_APP signs nobody in over it (answer of the house: $holds)."; fi
      say "When a connection is wanted, pair the two by hand (README.md, \"To connect an app that keeps its own sign-in\")."
    fi
    [[ "$held" != yes ]] || say "$APP holds a connection with $HOUSE_APP (answer of the house: $holds). When it is not wanted: $APP-owner --forget-same-server."
    [[ "$begun" != "$LINK_IS_NEW" ]] || say "$HOUSE_APP may still list $APP until the next run, or until you disconnect it there."
  fi
  systemctl reset-failed "$UNIT" 2>/dev/null
  # The mark goes last: until the service runs, the next run has to start it.
  if systemctl start "$UNIT" && healthy; then ((!settled)) || rm -f -- "$JOIN_MARK"
  else say "$UNIT does not get healthy; see journalctl -u $UNIT."; fi
  ((status)) || status=1
  exit "$status"
}
own_door_shut() { [[ "$(env_value "$ENV_FILE" "$HOUSE_SIGN_IN_SETTING")" =~ ^[Tt][Rr][Uu][Ee]$ ]]; }
say_ready() {
  local answer
  echo "$APP signs its owner in at $HOUSE_APP (https://$house_host)."
  # The dry run of the reset changes nothing; its owner line is all that is read.
  answer="$(owner_of "$HOUSE_APP" --reset-owner 2>/dev/null)" || answer=""
  [[ "$(value_of "$answer" owner)" != none ]] \
    || echo "$HOUSE_APP has no owner yet. Set it up or take it over, then run $APP-join-house once more: a house may end every link when it gets its owner, and $APP is then paired anew."
}

as_it_is() {
  [[ ! -e "$JOIN_MARK" ]] || echo -n " An earlier run of this command did not join it, so $UNIT may stand still."
  ! own_door_shut || echo -n " $APP is closed by $HOUSE_SIGN_IN_SETTING in $ENV_FILE and stays closed."
}
read_state || die "$APP cannot tell its state; this run changed nothing.$(as_it_is) A database older than the release: start $APP once, then run this again."
# Only with the word house-link-held is it known that no link is left before the own door opens. Without it nothing is begun, and after a
# killed run nothing is opened or removed: the app stays as that run left it until a release that says it is installed.
if [[ "$owner" == own && ! "$held" =~ ^(yes|no)$ ]] && { ((replace_own)) || [[ -e "$JOIN_MARK" ]]; }; then
  say "The installed release of $APP does not say whether it holds a connection with $HOUSE_APP (house-link-held). Nothing was changed.$(as_it_is) First install the new version of $APP ($APP-install-release), then run this command again. Was it installed before and rolled back: $APP-install-release --rollback goes to it."
  if own_door_shut; then say "$APP-way-back leads out without the new version, with a new password."
  elif ! systemctl is-active --quiet "$UNIT"; then say "Until then $APP can run with its own password: systemctl start $UNIT"; fi
  exit 3
fi
# A run that was killed stopped an app with a password of its own or closed its door: this one joins the app or opens that door again.
if [[ -e "$JOIN_MARK" ]]; then
  if [[ "$owner" == own ]]; then
    # A pairing begins only with the setting on; without it the mark says no more about a link than that a run was cut off.
    [[ "$setting" != on ]] || begun="$(cat "$JOIN_MARK")"
    gives_back=1
    trap open_again EXIT
  else
    rm -f -- "$JOIN_MARK"
  fi
fi
systemctl is-active --quiet "$HOUSE_APP.service" || die "$HOUSE_APP.service does not run; start it first. $APP was not joined.$( ((gives_back)) || systemctl is-active --quiet "$UNIT" || echo " $UNIT is not running either: systemctl start $UNIT")"
refuse_own "$APP was not joined"
if [[ "$owner" == own ]]; then
  say "$HOUSE_APP takes the place of the password of $APP: from now on only $HOUSE_APP signs in. $what_stays"
fi
# The end by a signal of a run that gives no door back: what stands now and what comes next.
say_interrupted() {
  case $? in 129 | 130 | 143) ;; *) return 0 ;; esac
  if own_door_shut; then
    say "Interrupted: $HOUSE_SIGN_IN_SETTING is on, so $APP takes no sign-in of its own, and whether it is joined is not certain. Run $APP-join-house$([[ "$owner" != own ]] || echo " --replace-own-sign-in") again; $APP-way-back leads out without the house."
    say_still
  elif systemctl is-active --quiet "$UNIT"; then say "Interrupted: $APP was not joined; $HOUSE_SIGN_IN_SETTING was not turned on."
  else say "Interrupted: $APP was not joined; $HOUSE_SIGN_IN_SETTING was not turned on, but $UNIT stands still. Run $APP-join-house again, or: systemctl start $UNIT"; fi
}
((gives_back)) || trap say_interrupted EXIT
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
had_password=0
[[ "$owner" != own ]] || had_password=1
if [[ "$setting" != on ]]; then
  if ((had_password)); then
    # Written before the service stops, so that also after a power failure it is known whose door this is.
    mark "$JOIN_MARK" "$begun" || die "$JOIN_MARK could not be written; $APP was not joined."
    gives_back=1
    trap open_again EXIT
  fi
  change "stop $UNIT"
  systemctl stop "$UNIT"
  start_again() { systemctl start "$UNIT" || say "$UNIT does not start again; see journalctl -u $UNIT."; }
  # Asked again now that nobody can choose a password meanwhile.
  read_state || { start_again; die "$APP cannot tell its state any more; the setting was not changed."; }
  if [[ "$owner" == own ]]; then
    # An owner who set up the app since the first look has not been asked about.
    ((had_password)) || { start_again; replace_own=0; }
    refuse_own "$APP was not joined"
  fi
  change "set $HOUSE_SIGN_IN_SETTING=true in $ENV_FILE"
  env_set "$ENV_FILE" "$HOUSE_SIGN_IN_SETTING" true || { start_again; die "$ENV_FILE could not be written; nothing was changed."; }
  read_state || closed "$APP cannot tell its state with the new setting."
  [[ "$setting" == on ]] || closed "$APP does not take $HOUSE_SIGN_IN_SETTING from $ENV_FILE (set to off somewhere else?)."
  change "start $UNIT"
  systemctl start "$UNIT" || closed "$UNIT does not start; see journalctl -u $UNIT."
  healthy || closed "$UNIT does not get healthy; see journalctl -u $UNIT."
elif ! systemctl is-active --quiet "$UNIT" || older_than "$APP" "$ENV_FILE"; then
  restart_app "$APP" || closed "$UNIT does not get healthy; see journalctl -u $UNIT."
fi

# The code is in no argument, variable, file or log. The house replaces an earlier link of this app, also one the app never stored, and
# refuses when another app uses the address.
change "pair $APP with $HOUSE_APP"
before_pairing="$begun"
if ((gives_back)) && [[ "$begun" == "$UNPAIRED" ]]; then
  begins="$LINK_IS_NEW"
  if [[ "$held" == yes ]]; then begins="$LINK_WAS_THERE"
  elif [[ "$holds" != none ]]; then say "This pairing takes the place of the connection $APP has with $HOUSE_APP from its settings page; when the run fails, connect it there again."; fi
  mark "$JOIN_MARK" "$begins" || closed "$JOIN_MARK could not be written, so the pairing did not begin."
  begun="$begins"
fi
KC_COMMAND_SECONDS="${KC_COMMAND_SECONDS:-120}"
export KC_COMMAND_SECONDS
"/usr/local/sbin/$HOUSE_APP-owner" --pair-offer "$name" --return-origin "https://$(public_host)" < /dev/null \
  | "/usr/local/sbin/$APP-owner" --link-to-house && sides=("${PIPESTATUS[@]}") || sides=("${PIPESTATUS[@]}")
# 5: no code came in, so the app changed nothing.
if ((gives_back && sides[1] == 5)); then
  begun="$before_pairing"
  mark "$JOIN_MARK" "$begun" || true
fi
((sides[0] == 0)) || closed "$HOUSE_APP offered no pairing (exit code ${sides[0]})."
((sides[1] == 0)) || closed "$APP was not paired (exit code ${sides[1]})."

read_state || closed "$APP cannot tell its state after the pairing."
[[ "$setting" == on && "$owner" == house && "$link" == paired ]] || closed "$APP does not say that it signs in at the house (setting $setting, owner $owner, link $link)."
[[ "$holds" == holds ]] || closed "$HOUSE_APP did not confirm the link (answer: $holds)."
trap - EXIT
rm -f -- "$JOIN_MARK"
say_ready
((!had_password)) || echo "The password, authenticator and recovery codes of $APP no longer count from now on; a release that knows this removes them with the first sign-in from $HOUSE_APP. $what_stays"

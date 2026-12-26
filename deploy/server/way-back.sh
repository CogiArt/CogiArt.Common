#!/usr/bin/env bash
# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#
# Takes an app's sign-in back from the house, also when the house is gone. The service stops, the app's --way-back removes the link,
# the owner row with its mark, every session, MCP token and paired device, then the setting that keeps the sign-in at the house is
# turned off and, on a terminal, the setup link for a new password and authenticator is shown. The row goes before the setting: either one alone
# keeps the door closed, so an end at any point opens nothing, and running the command again finishes it.
#
# Usage (as root): way-back.sh <app.conf> [--confirm]

set -euo pipefail
umask 077

# shellcheck source=lib.sh
source "$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)/lib.sh"

config="${1:?app.conf}"; shift
confirmed=0
while (($#)); do
  case "$1" in
    --confirm) confirmed=1 ;;
    *) die "Unknown argument $1." ;;
  esac
  shift
done
require_root
load_config "$config"
require_setup
lock_app 0
require_finished "$APP"
[[ -n "$HOUSE_SIGN_IN_SETTING" ]] || die "HOUSE_SIGN_IN_SETTING in the app.conf of $APP has to name its setting for the sign-in at the house; nothing was changed."
[[ -e "$CURRENT" ]] || die "$APP has no release installed; nothing was changed."
release_has way-back || die "The installed release of $APP does not list way-back in RELEASE_COMMANDS, so its command was not run (a release without it would start a second server). Nothing was changed."

owner_of "$APP" --way-back || die "$APP cannot take its sign-in back now; nothing was changed."
if ((!confirmed)); then
  [[ -t 0 ]] || die "Nothing was changed: run again with --confirm."
  read -r -p "Take the sign-in back from the house? Type yes: " reply || reply=""
  [[ "$reply" == yes ]] || die "Nothing was changed."
fi

stop_commands "$APP" || die "A command of $APP could not be stopped; nothing was changed."
# 129, 130, 143: interrupted (lib.sh).
trap 'case $? in 129 | 130 | 143) say "Interrupted: $UNIT is stopped and $APP stays closed; run $APP-way-back again to finish." ;; esac' EXIT
systemctl stop "$UNIT"
if ! owner_of "$APP" --way-back --confirm; then
  failed="The command of $APP did not succeed and the setting was not touched: $APP stays closed to a new password. Run this again"
  trap - EXIT
  { systemctl start "$UNIT" && healthy; } || die "$failed. $UNIT does not run again, see journalctl -u $UNIT."
  die "$failed; the service runs again."
fi
env_set "$ENV_FILE" "$HOUSE_SIGN_IN_SETTING" false || die "$ENV_FILE could not be written; $UNIT stays stopped. Run this again."
state="$(owner_of "$APP" --way-back)" || die "$APP cannot be asked whether its sign-in is still at the house; $UNIT stays stopped."
grep -qx 'house-setting=off' <<< "$(tr -d '\r' <<< "$state")" \
  || die "$HOUSE_SIGN_IN_SETTING is still on, set somewhere else than $ENV_FILE (unit, installation settings of $APP): turn it off there and run this again. $UNIT stays stopped."
trap - EXIT
rm -f -- "$JOIN_MARK"
# An app that leaves the house takes its window access and frame origin along.
window=""
[[ -z "$HOUSE_APP" || ! -f "$(window_record "$HOUSE_APP")" ]] || window="$(sed -n "s/^app $APP [^ ]* //p" "$(window_record "$HOUSE_APP")")"
if [[ -n "$window" ]]; then
  window_put_back "$HOUSE_APP" "$APP" "$window" && window_take_access "$APP" || die "$APP could not leave the window of $HOUSE_APP; $UNIT stays stopped. Run this again."
  note "the window of $HOUSE_APP still lists $APP: $HOUSE_APP-frame --off, then --on without it."
fi
systemctl start "$UNIT"
healthy || die "$UNIT does not get healthy; see journalctl -u $UNIT. Then: $APP-owner --setup-link"
# The link is a key to the app: it goes to a terminal only, never into a log or a file.
if [[ -t 1 ]]; then
  owner_of "$APP" --setup-link || die "The setup link could not be shown; run $APP-owner --setup-link."
else
  say "Choose the new password through the setup link; to see it, run in a terminal: $APP-owner --setup-link"
fi

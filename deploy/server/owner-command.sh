#!/usr/bin/env bash
# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#
# Says whether <app>-owner may hand a command on to the installed release: a program that is asked a switch it does not handle starts as
# a second server. Changes and starts nothing. A new command of the library or of an app needs a line in the table below.
#
# Usage: owner-command.sh <app> <command> [<argument>...] ; 0 hand it on, 2 refused

set -euo pipefail

# shellcheck source=lib.sh
source "$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)/lib.sh"

# <word of RELEASE_COMMANDS, or ->  <keys of the server's app.conf of which one is set, or ->  <commands>
# The key tells the two sides of a set apart: a release lists the word also when its program has one side only.
known_commands() {
  cat << 'TABLE'
- - --reset-owner --setup-link
pairing - --pair-offer --withdraw-pairing --link-to-house --disconnect-all-apps --forget-same-server
connections SAME_MACHINE_SWITCH|SAME_SERVER_PATHS --app-token
connections CONNECTS_TO|SAME_MACHINE_HOSTS_SETTING --app-connection
key-ring-check - --check-key-ring
way-back - --way-back
emergency-link - --emergency-link
owner-handover IS_HOUSE --owner-import --owner-handover
owner-handover HOUSE_APP --move-state --move-begin --move-export --move-commit --move-abort --move-back
TABLE
}

app="${1:?app}" asked="${2:-}"
release="/opt/$app/current"
refuse() { echo "$1 Nothing was started." >&2; exit 2; }
[[ -e "$release" ]] || refuse "$app has no release installed yet."
allowed=""
while read -r word keys commands; do
  [[ "$keys" == - ]] || grep -Eq "^($keys)=[^[:space:]]" "/etc/$app/server.conf" || continue
  for command in $commands; do
    if [[ "$word" == - ]] || release_has "$word" "$release"; then
      [[ "$command" != "$asked" ]] || exit 0
      allowed+=" $command"
    elif [[ "$command" == "$asked" ]]; then
      refuse "The installed release of $app does not list $word in RELEASE_COMMANDS, so it is not asked $command. Install a release of $app that lists it."
    fi
  done
done < <(known_commands)
refuse "Usage: $app-owner <command> [<argument>...], with one of:$allowed."

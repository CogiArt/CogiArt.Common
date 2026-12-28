#!/usr/bin/env bash
# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#
# Run by <app>-connections.timer once a day: for every app of CONNECTS_TO that is connected, ask whether the secret is due and, when
# it is, renew it through a pipe. It never issues a first secret and never connects, and does nothing while a restore of one of the two
# apps is unfinished. Asking waits until no other job of this app runs and holds no lock; renewing takes the locks of both apps and holds
# them for that only. A failure with one app does not stop the others; the run then ends as failed.
#
# Usage (as root): connections.sh <app.conf>

set -euo pipefail
umask 077

# shellcheck source=lib.sh
source "$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)/lib.sh"

config="${1:?app.conf}"
require_root
load_config "$config"
require_setup
# The timer is there before the first release.
[[ -e "$CURRENT" ]] || { echo "$APP has no release installed yet."; exit 0; }

# Called where errors do not end the script: every step is checked here.
renew_partner() { # <app>
  local partner="$1" line state status=0
  wait_free 600 "$APP" || { say "$partner: another job of $APP is running."; return 1; }
  ( require_finished "$APP" "$partner" ) || return 1
  ( require_connection_commands "$APP" ) || return 1
  line="$(owner_of "$APP" --app-connection status "$partner")" || { say "$partner: $APP cannot tell the state of the connection."; return 1; }
  state="$(state_of "$line")"
  case "$state" in
    paired) ;;
    none|own|off|refused) echo "$partner: nothing to renew (state=$state)."; return 0 ;;
    *) say "$partner: $APP gave no state of the connection."; return 1 ;;
  esac
  ( require_partner "$partner" "$(app_conf "$partner")" && require_connection_commands "$partner" ) || return 1
  owner_of "$APP" --app-connection due "$partner" || status=$?
  case "$status" in
    0) ;;
    3|6) return 0 ;;
    *) say "$partner: whether the secret is due could not be settled (exit code $status)."; return 1 ;;
  esac
  echo "$partner: renewing the secret."
  (
    lock_apps 600 "$APP" "$partner" || { say "$partner: another job of $APP or $partner is running."; exit 1; }
    # A restore may have run while this waited.
    require_finished "$APP" "$partner"
    pipe_secret "$partner" renew "" renew || { say "$partner: not renewed (exit codes $MADE and $TAKEN)."; exit 1; }
  )
}

failed=""
for entry in $CONNECTS_TO; do
  renew_partner "${entry%%=*}" || failed+=" ${entry%%=*}"
done
[[ -z "$failed" ]] || die "Connections with a problem:$failed"

#!/usr/bin/env bash
# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#
# Connects this app to another app of this server that CONNECTS_TO names (README.md): asks the app's question, and on a yes sets what
# both apps need to reach each other on this server, restarts those it changed, and the other app issues a secret that goes through a
# pipe into this app's command line. A no is kept by the other app and stays a no; only --again, and a new yes, asks past it. On a no,
# without an answer, or without a terminal and without --answer, no file changes. It never prints a secret.
#
# Usage (as root): connect.sh <app.conf> <other app> [--answer yes|no] [--again]

set -euo pipefail
umask 077

# shellcheck source=lib.sh
source "$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)/lib.sh"

config="${1:?app.conf}"; shift
partner="" answer="" again=""
while (($#)); do
  case "$1" in
    --answer)
      answer="${2:-}"
      [[ "$answer" == yes || "$answer" == no ]] || die "--answer takes yes or no."
      shift ;;
    --again) again=--again ;;
    -*) die "Unknown argument $1." ;;
    *) [[ -z "$partner" ]] || die "Unknown argument $1."; partner="$1" ;;
  esac
  shift
done
require_root
load_config "$config"
require_setup
[[ -n "$partner" ]] || die "Usage: $APP-connect <other app> [--answer yes|no] [--again]"
path="$(connect_path "$partner")" || die "CONNECTS_TO of $APP names no app of that name."

if [[ -z "$answer" && ! -t 0 ]]; then
  echo "Nothing was done: there is no terminal to ask at. Use --answer yes or --answer no."
  exit 0
fi
require_partner "$partner"
[[ -e "$CURRENT" ]] || die "$APP has no release installed yet."

# What both apps remember. A no can always be written, also when the other app's tools are switched off.
if [[ "$answer" != no ]]; then
  line="$(owner_of "$partner" --app-token status "$APP")" || die "$partner cannot tell what it issued to $APP; nothing was changed."
  issued="$(state_of "$line")"
  line="$(owner_of "$APP" --app-connection status "$partner")" || die "$APP cannot tell the state of its connection; nothing was changed."
  stored="$(state_of "$line")"
  if [[ "$stored" == own ]]; then
    say "The owner made or changed this connection in the settings of $APP; it was left alone. Delete it there to connect it here."
    exit 3
  fi
  if [[ ( "$issued" == revoked || "$stored" == refused ) && -z "$again" ]]; then
    say "The answer was no, or the connection was deleted or ended: nothing was done. To decide anew: $APP-connect $partner --again"
    exit 3
  fi
fi

if [[ -z "$answer" ]]; then
  printf '%s [yes/no] ' "${CONNECT_QUESTIONS[$partner]}" >&2
  read -r reply || reply=""
  case "${reply,,}" in
    y|yes) answer=yes ;;
    n|no) answer=no ;;
    *) echo "Nothing was done: the answer was neither yes nor no."; exit 0 ;;
  esac
fi

lock_apps 0 "$APP" "$partner" || die "Another install, backup, restore or renewal of $APP or $partner is running."

if [[ "$answer" == no ]]; then
  owner_of "$partner" --app-token deny "$APP" || die "$partner did not take the no."
  echo "Noted: no. To decide anew later: $APP-connect $partner --again"
  exit 0
fi

# What the two app.conf files have to say; nothing changes when one of them does not fit.
host="$(partner_host "$partner")"
partner_env="/etc/$partner/$partner.env"
switch="$(conf_value "/etc/$partner/server.conf" SAME_MACHINE_SWITCH)"
missing=() covered=0
for same in $(conf_value "/etc/$partner/server.conf" SAME_SERVER_PATHS); do
  [[ "$path" != "$same" && "$path" != "$same"/* ]] || covered=1
done
((covered)) || missing+=("SAME_SERVER_PATHS in the app.conf of $partner has to cover $path")
[[ "$switch" =~ ^[A-Za-z][A-Za-z0-9_]*$ ]] || missing+=("SAME_MACHINE_SWITCH in the app.conf of $partner has to name its setting that lets programs of this server in")
[[ "$PRIVATE_HOSTS" == yes ]] || missing+=("PRIVATE_HOSTS=yes is missing in the app.conf of $APP")
[[ -n "$SAME_MACHINE_HOSTS_SETTING" ]] || missing+=("SAME_MACHINE_HOSTS_SETTING in the app.conf of $APP has to name its setting for the hosts of this server")
for file in "$ENV_FILE" "$partner_env"; do
  [[ -f "$file" && ! -L "$file" && "$(stat -c %u "$file")" == 0 ]] || missing+=("$file has to be a file of root")
done
if ((${#missing[@]})); then
  say "$APP and $partner cannot be connected on this server yet. Nothing was changed. After a new app.conf run setup.sh again:"
  for step in "${missing[@]}"; do say "  - $step"; done
  exit 1
fi

# The other app first: this one asks it as soon as it runs again.
restart_changed() { # <app> <its settings file>
  if restart_app "$1"; then return 0; fi
  if mv -f -- "$2.before-connect" "$2" && restart_app "$1"; then die "$1 did not get healthy with the new setting; $2 is as before."; fi
  die "$1 does not get healthy; see journalctl -u $1. $2 is as before."
}
value="$(env_value "$partner_env" "$switch")"
if [[ "${value,,}" != true ]]; then
  change "set $switch=true in $partner_env (as before: $partner_env.before-connect)"
  env_set "$partner_env" "$switch" true || die "$partner_env could not be written; nothing was changed."
  restart_changed "$partner" "$partner_env"
fi

names="$CONF_DIR/same-server-names"
restart=0
if ! tr -d '\r' < "$names" 2>/dev/null | grep -Fx -- "$host" > /dev/null; then
  change "add $host to $names"
  # Its last line may lack its end.
  [[ ! -s "$names" || -z "$(tail -c1 "$names")" ]] || echo >> "$names"
  printf '%s\n' "$host" >> "$names"
fi
chmod 0644 "$names"
hosts_before="$(cat "$CONF_DIR/hosts" 2>/dev/null || true)"
write_private_hosts
[[ "$hosts_before" == "$(cat "$CONF_DIR/hosts")" ]] || restart=1
cp -p -- "$ENV_FILE" "$ENV_FILE.before-connect"
if ! env_list_has "$ENV_FILE" "$SAME_MACHINE_HOSTS_SETTING" "$host"; then
  setting="${SAME_MACHINE_HOSTS_SETTING}__$(env_next_number "$ENV_FILE" "$SAME_MACHINE_HOSTS_SETTING")"
  change "set $setting=$host in $ENV_FILE (as before: $ENV_FILE.before-connect)"
  env_set "$ENV_FILE" "$setting" "$host" || die "$ENV_FILE could not be written; run the command again."
  restart=1
fi
if ((restart)); then restart_changed "$APP" "$ENV_FILE"; else rm -f -- "$ENV_FILE.before-connect"; fi

# From another address than loopback the path has to stay closed. Asked with the server's own outward address.
address="https://$host$path"
own="$(ip -o route get 192.0.2.1 2>/dev/null | sed -n 's/.* src \([0-9.]*\).*/\1/p')"
code=000
[[ -z "$own" ]] || code="$(curl -sk --max-time 10 --resolve "$host:443:$own" -o /dev/null -w '%{http_code}' "$address" || true)"
case "$code" in
  403) ;;
  000) note "whether $address is closed for other computers could not be asked." ;;
  *) die "$address answers other computers with $code instead of 403; no secret was issued. Run setup.sh for $partner again." ;;
esac

# The other app answers 4 when it holds an active secret that is in use: then a renewed one is stored, which also repairs a connection
# whose secret was lost.
pipe_secret "$partner" issue "$again" pair "$address" || true
if ((MADE == 4)); then
  pipe_secret "$partner" renew "$again" pair "$address" || true
  ((MADE != 5)) || say "$partner does not renew this access, for example because what $APP may do has changed. To issue anew: $APP-connect $partner --answer no, then $APP-connect $partner --again"
fi
if ((MADE == 0 && TAKEN == 0)); then
  echo "$APP is connected to $partner."
  exit 0
fi
if ((MADE == 3 || (MADE == 0 && TAKEN == 7))); then
  say "A new yes is needed: $APP-connect $partner --again"
  exit 3
fi
if ((MADE)); then
  say "Not connected: $partner gave no secret."
  exit "$MADE"
fi
say "The connection is not ready (see above). When that is solved, run the command again."
exit "$TAKEN"

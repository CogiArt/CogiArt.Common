#!/usr/bin/env bash
# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#
# Connects this app to another app of this server that CONNECTS_TO names (README.md): asks the app's question, and on a yes sets what
# both apps need to reach each other on this server, restarts those that do not run with it yet, and the other app issues a secret that
# goes through a pipe into this app's command line. A no is kept by both apps and stays a no; only --again, and a new yes, asks past it.
# On a no, without an answer, or without a terminal and without --answer, no file changes. It never prints a secret.
# An app that these scripts did not set up can be the other app with a file /etc/<app>/frame.conf (app_conf in lib.sh).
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
partner_conf="$(app_conf "$partner")"
require_partner "$partner" "$partner_conf"
[[ -e "$CURRENT" ]] || die "$APP has no release installed yet."
require_connection_commands "$APP"
require_connection_commands "$partner"

# What both apps remember decides whether a yes may do anything. Only states known here count.
require_undecided() {
  local line issued stored
  require_finished "$APP" "$partner"
  line="$(owner_of "$partner" --app-token status "$APP")" || die "$partner cannot tell what it issued to $APP; nothing was changed."
  issued="$(state_of "$line")"
  [[ "$issued" =~ ^(none|active|expired|revoked)$ ]] || die "$partner gave no known state of what it issued to $APP; nothing was changed."
  line="$(owner_of "$APP" --app-connection status "$partner")" || die "$APP cannot tell the state of its connection; nothing was changed."
  stored="$(state_of "$line")"
  [[ "$stored" =~ ^(none|paired|off|own|refused)$ ]] || die "$APP gave no known state of its connection; nothing was changed."
  if [[ "$stored" == own ]]; then
    say "The owner made or changed this connection in the settings of $APP; it was left alone. Delete it there to connect it here."
    exit 3
  fi
  if [[ ( "$issued" == revoked || "$stored" == refused ) && -z "$again" ]]; then
    say "The answer was no, or the connection was deleted or ended: nothing was done. To decide anew: $APP-connect $partner --again"
    exit 3
  fi
}

# A no can always be written, also when the other app's tools are switched off.
[[ "$answer" == no ]] || require_undecided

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
  # 1: the running app may just have written the connection. 3: it is the owner's own and stays.
  status=1
  for _ in 1 2 3; do
    status=0
    owner_of "$APP" --app-connection separate "$partner" || status=$?
    ((status == 1)) || break
    sleep 2
  done
  ((status == 0 || status == 3)) \
    || die "$partner took the no and $APP has no access any more, but $APP still holds the useless secret. Run the command again."
  echo "Noted: no. To decide anew later: $APP-connect $partner --again"
  exit 0
fi

# Asked again now that no other job can change it.
require_undecided

# What the two app.conf files have to say; nothing changes when one of them does not fit.
host="$(partner_host "$partner")"
partner_env="/etc/$partner/$partner.env"
switch="$(conf_value "$partner_conf" SAME_MACHINE_SWITCH)"
same_paths="$(conf_value "$partner_conf" SAME_SERVER_PATHS)"
# Where the values of the other app stand, and what root does when its site does not close the path.
values="the app.conf of $partner" site_help="Run setup.sh for $partner again."
if [[ "$partner_conf" == */frame.conf ]]; then values="$partner_conf" site_help="Close it in the site of $partner."; fi
missing=() covered=0
for same in $same_paths; do
  [[ "$path" != "$same" && "$path" != "$same"/* ]] || covered=1
done
((covered)) || missing+=("SAME_SERVER_PATHS in $values has to cover $path")
[[ "$switch" =~ ^[A-Za-z][A-Za-z0-9_]*$ ]] || missing+=("SAME_MACHINE_SWITCH in $values has to name its setting that lets programs of this server in")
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
for app in "$APP" "$partner"; do
  unit="$(unit_of "$app")"
  systemctl is-active --quiet "$unit" || die "$unit does not run; start it first. Nothing was changed."
done

# For other computers the path has to stay closed, before the other app lets programs of this server in. A 403 alone may also come from
# the allowlist, so the site Caddy took over has to hold the block for exactly these paths. The site of an app that these scripts did not
# set up is not known here: it has to answer 404, which no allowlist does, and is asked once more when the app lets programs in.
address="https://$host$path" closed=403
if [[ "$partner_conf" == */frame.conf ]]; then
  closed=404
else
  site="/etc/caddy/sites/$partner.caddy"
  block="$(printf '%b' "$(closed_to_others "$same_paths")")"
  root_only "$site" && [[ "$(cat "$site")" == *"$block"* ]] \
    || die "$site does not close $path for other computers; nothing was changed. Run setup.sh for $partner again."
  [[ "$(sha256sum "$site" | cut -d' ' -f1)" == "$(cat "/etc/$partner/caddy-site.sha256" 2>/dev/null || true)" ]] \
    || die "$site is not what setup.sh had Caddy load; nothing was changed. Run setup.sh for $partner again."
fi
# Asked with the server's own outward addresses, which are not loopback.
outward=()
own="$(ip -4 -o route get 192.0.2.1 2>/dev/null | sed -n 's/.* src \([0-9.]*\).*/\1/p' || true)"
[[ -z "$own" ]] || outward+=("$own")
own="$(ip -6 -o route get 2001:db8::1 2>/dev/null | sed -n 's/.* src \([0-9a-f:]*\).*/\1/p' || true)"
[[ -z "$own" || "$own" == ::1 || "$own" == fe80:* ]] || outward+=("[$own]")
((${#outward[@]})) || die "This server has no outward address to ask with, so whether $address is closed for other computers is not known; nothing was changed."
# A caller that names a loopback address in the header itself must not count as this server.
code_at() { curl -sk --noproxy '*' --max-time 10 --resolve "$host:443:$1" -H 'X-Forwarded-For: 127.0.0.1' -o /dev/null -w '%{http_code}' "$address" || true; }
for own in "${outward[@]}"; do
  code="$(code_at "$own")"
  case "$code" in
    "$closed") ;;
    000|"") die "$address did not answer at $own, so whether it is closed for other computers is not known; nothing was changed." ;;
    *) die "$address answers other computers with $code instead of $closed; nothing was changed. $site_help" ;;
  esac
done

# From here on a lost terminal does not stop the job. A run that ends early all the same is made up by the next one: it restarts an app
# whose settings are newer than its last start.
trap '' HUP PIPE

# Copies of the files this run changes, for the way back.
saved=()
keep_copy() { cp -p -- "$1" "$1.before-connect" && saved+=("$1"); }

# restart_when_needed <app> <what stays when it fails> <file>...
restart_when_needed() {
  local app="$1" stays="$2" file
  older_than "$app" "${@:3}" || return 0
  if restart_app "$app"; then saved=(); return 0; fi
  if ((!${#saved[@]})); then
    die "$app does not get healthy; see journalctl -u $(unit_of "$app"). This run changed none of its files; a file as before an earlier run lies beside it as .before-connect.$stays"
  fi
  for file in "${saved[@]}"; do mv -f -- "$file.before-connect" "$file" || say "$file could not be put back; it is as before in $file.before-connect."; done
  if restart_app "$app"; then die "$app did not get healthy with the new setting; as before again: ${saved[*]}.$stays"; fi
  die "$app does not get healthy, also not with the files as before (${saved[*]}); see journalctl -u $(unit_of "$app").$stays"
}

# A switch this run turned on goes off again however the run ends, unless the other app issued a secret.
opened=0
switch_is_on() { local value; value="$(env_value "$partner_env" "$switch")"; [[ "${value,,}" == true ]]; }
close_again() {
  local status=$?
  trap '' HUP INT TERM PIPE
  if ((opened)) && switch_is_on; then
    change "set $switch=false in $partner_env again" || true
    if env_set "$partner_env" "$switch" false && restart_app "$partner"; then
      rm -f -- "$partner_env.before-connect" || true
    else
      say "$switch=false in $partner_env is not in effect yet; see to it at once."
    fi
  fi
  exit "$status"
}
trap close_again EXIT

# The other app first: this one asks it as soon as it runs again.
stays=""
if switch_is_on; then
  stays=" What stays: $switch=true in $partner_env, so programs of this server reach $path of $partner; without a secret they get nothing."
else
  opened=1
  change "set $switch=true in $partner_env"
  keep_copy "$partner_env"
  env_set "$partner_env" "$switch" true || die "$partner_env could not be written; nothing was changed."
fi
restart_when_needed "$partner" "" "$partner_env" "/etc/$partner/hosts"

names="$CONF_DIR/same-server-names" hosts="$CONF_DIR/hosts"
if ! tr -d '\r' < "$names" 2>/dev/null | grep -Fx -- "$host" > /dev/null; then
  change "add $host to $names"
  [[ ! -e "$names" ]] || keep_copy "$names"
  [[ ! -e "$hosts" ]] || keep_copy "$hosts"
  # Its last line may lack its end.
  [[ ! -s "$names" || -z "$(tail -c1 "$names")" ]] || echo >> "$names"
  printf '%s\n' "$host" >> "$names"
fi
chmod 0644 "$names"
write_private_hosts
if ! env_list_has "$ENV_FILE" "$SAME_MACHINE_HOSTS_SETTING" "$host"; then
  setting="${SAME_MACHINE_HOSTS_SETTING}__$(env_next_number "$ENV_FILE" "$SAME_MACHINE_HOSTS_SETTING")"
  change "set $setting=$host in $ENV_FILE"
  keep_copy "$ENV_FILE"
  env_set "$ENV_FILE" "$setting" "$host" || die "$ENV_FILE could not be written; run the command again."
fi
restart_when_needed "$APP" "$stays" "$ENV_FILE" "$hosts"
# Both run with the new settings; the copies hold secrets.
rm -f -- "$partner_env.before-connect" "$ENV_FILE.before-connect" "$names.before-connect" "$hosts.before-connect"

# The other app answers 4 when it holds an active secret that is in use: then a renewed one is stored, which also repairs a connection
# whose secret was lost.
pipe_secret "$partner" issue "$again" pair "$address" || true
if ((MADE == 4)); then
  pipe_secret "$partner" renew "$again" pair "$address" || true
  ((MADE != 5)) || say "$partner does not renew this access, for example because what $APP may do has changed. To issue anew: $APP-connect $partner --answer no, then $APP-connect $partner --again"
fi
# Now that the tools of the other app answer, a site that passes other computers on would show. Also when only the secret was made.
if [[ "$closed" == 404 ]] && ((MADE == 0)); then
  for own in "${outward[@]}"; do
    code="$(code_at "$own")"
    [[ "$code" != "$closed" ]] || continue
    owner_of "$partner" --app-token deny "$APP" || say "The access could not be ended; run at once: $partner-owner --app-token deny $APP"
    die "$address answers other computers with ${code:-nothing} instead of $closed, so the access of $APP was ended. $site_help"
  done
fi
((MADE)) || opened=0
if ((MADE == 0 && TAKEN == 0)); then
  echo "$APP is connected to $partner." || true
  exit 0
fi
if ((MADE == 7 || (MADE == 0 && TAKEN == 7))); then
  say "A new yes is needed: $APP-connect $partner --again"
  exit 3
fi
if ((MADE)); then
  say "Not connected: $partner gave no secret."
  exit "$MADE"
fi
say "The connection is not ready (see above). When that is solved, run the command again."
exit "$TAKEN"

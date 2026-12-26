#!/usr/bin/env bash
# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#
# Switches the window of the house (FRAME_SETTINGS) on and off (README.md): a second web server of the house's program on a socket of
# its own, under a host name of its own, which passes requests on to the apps over their sockets. --on gives the house's user the way
# to the socket of each named app, sets the settings of the apps and of the house, adds a site of Caddy and restarts the apps, then the
# house. What the run changed comes back when something fails. --off takes everything back, also after a half done run.
# /etc/<house>/frame records the window before anything changes: its host, its apps and the lines the settings had before.
# An app that these scripts did not set up takes part with a file /etc/<app>/frame.conf (app_conf in lib.sh).
#
# Usage (as root): frame.sh <app.conf> --on <host> <app>... [--check] | --off [--check]

set -euo pipefail
umask 077

# shellcheck source=lib.sh
source "$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)/lib.sh"

usage="Usage: <house>-frame --on <host> <app>... [--check] | --off [--check]"
config="${1:?app.conf}"; shift
on=0 off=0 words=()
for argument in "$@"; do
  case "$argument" in
    --on) on=1 ;;
    --off) off=1 ;;
    --check) CHECK=1 ;;
    -*) die "Unknown argument $argument." ;;
    *) words+=("$argument") ;;
  esac
done
if ((off)); then
  ((!on && ${#words[@]} == 0)) || die "$usage"
else
  (((on || CHECK) && ${#words[@]} > 1)) || die "$usage"
fi
require_root
load_config "$config"
require_setup
[[ -n "$FRAME_SETTINGS" ]] || die "FRAME_SETTINGS in the app.conf of $APP has to name the settings of its window; nothing was changed."

record="$(window_record "$APP")"
site="/etc/caddy/sites/$APP.window.caddy"   # sorted behind the house's site, whose snippet the allowlist imports
loaded="$CONF_DIR/caddy-window.sha256"
declare -A names=() settings=() touched=()
host="" apps=() recorded=()
[[ ! -f "$record" ]] || mapfile -t recorded < <(sed -n 's/^app \([^ ]*\) .*/\1/p' "$record")
if ((off)); then
  apps=("${recorded[@]}")
else
  host="${words[0]}" apps=("${words[@]:1}")
fi

# Every lock or none, always in the order of the app names, and no waiting, so two runs cannot block each other.
lock_all() { # <app>...
  local LC_ALL=C app lock
  install -d -m 0700 /run/kc
  for app in $(printf '%s\n' "$@" | sort -u); do
    exec {lock}>"/run/kc/$app.lock"
    flock -n "$lock" || return 1
  done
  LOCKED_APPS="$*"
}

# The settings of the house the window writes.
house_settings() { # <name of an app in the window>...
  local name
  printf "${FRAME_SETTINGS}__%s\n" Enabled Origin Socket HouseAddress HouseSocket
  for name in "$@"; do printf "${FRAME_SETTINGS}__Apps__${name}__%s\n" Address Socket; done
}

state_of_unit() { systemctl show -p ActiveState --value "$(unit_of "$1")"; }
has_access() { getfacl -cp "/run/$1" 2>/dev/null | grep "^user:$APP:" > /dev/null; } # <app>
app_healthy() ( # <app>
  APP="$1" SOCKET="/run/$1/api.sock" CONF_DIR="/etc/$1" HEALTH_PATH="$(conf_value "$(app_conf "$1")" HEALTH_PATH)"
  KC_HEALTH_ATTEMPTS=3 healthy
)
restart() { # <app>
  if ((CHECK)); then echo "would: restart $(unit_of "$1")"; return 0; fi
  systemctl reset-failed "$(unit_of "$1")" 2>/dev/null || true
  restart_app "$1"
}

reload_caddy() {
  local _
  for _ in 1 2 3 4 5; do
    ! systemctl reload caddy || return 0
    sleep 2
  done
  return 1
}

# Takes the window back in the reverse order of its way in. It goes on after a failure and then keeps the record.
take_down() {
  local failed=0 removed=0 app setting window_names=()
  if [[ -e "$site" ]] && change "remove $site"; then rm -f -- "$site" && removed=1 || failed=1; fi
  if ((removed)) || [[ -e "$loaded" ]]; then
    if ! systemctl is-active --quiet caddy; then
      ((CHECK)) || rm -f -- "$loaded"
    elif change "reload caddy"; then
      if reload_caddy; then rm -f -- "$loaded"; else failed=1; say "Caddy did not take its configuration without the window."; fi
    fi
  fi
  [[ -f "$record" ]] || return "$failed"
  mapfile -t window_names < <(sed -n 's/^app [^ ]* \([^ ]*\) .*/\1/p' "$record")
  for setting in $(house_settings "${window_names[@]}"); do window_put_back "$APP" "$APP" "$setting" || failed=1; done
  if [[ "$(state_of_unit "$APP")" != inactive ]] && { [[ "$(state_of_unit "$APP")" != active ]] || older_than "$APP" "$ENV_FILE"; }; then
    restart "$APP" || { failed=1; say "$UNIT does not get healthy; see journalctl -u $UNIT."; }
  fi
  while read -r _ app _ setting <&3; do
    [[ -f "/etc/$app/$app.env" ]] || continue
    window_put_back "$APP" "$app" "$setting" || failed=1
    window_take_access "$app" || failed=1
    [[ "$(state_of_unit "$app")" != inactive ]] || continue
    if [[ "$(state_of_unit "$app")" != active ]] || has_access "$app" || older_than "$app" "/etc/$app/$app.env"; then
      restart "$app" || { failed=1; say "$app does not get healthy; see journalctl -u $(unit_of "$app")."; }
    fi
  done 3< <(grep '^app ' "$record")
  if ((!failed && !CHECK)); then rm -f -- "$record" || failed=1; fi
  return "$failed"
}

if ((off)); then
  if [[ ! -f "$record" && ! -e "$loaded" ]]; then echo "The window of $APP is off; nothing to do."; exit 0; fi
  # Without its file the unit of such an app would be taken for another one, and the house would keep its way to the socket.
  for app in "${apps[@]}"; do
    [[ ! -f "/etc/$app/$app.env" || -f "$(app_conf "$app")" ]] \
      || die "/etc/$app holds neither server.conf nor frame.conf, so the unit of $app is not known; nothing was changed. Write its frame.conf again (README.md, \"The window of the house\"), then: $APP-frame --off"
  done
  if ((!CHECK)); then
    lock_all "$APP" "${apps[@]}" || die "Another install, backup, restore or setup of $APP or one of its apps is running; nothing was changed."
    trap '' HUP PIPE
  fi
  take_down || die "Not everything of the window could be taken back (see above). When that is solved: $APP-frame --off"
  ((CHECK)) || echo "The window of $APP is off."
  exit 0
fi

# Everything is looked at before the first change.
[[ "$host" =~ ^[a-z0-9-]+(\.[a-z0-9-]+)*\.[a-z]{2,}$ && "$host" != *.localhost ]] || die "'$host' is not a public host name."
files="$(find /etc -mindepth 2 -maxdepth 2 \( -name server.conf -o -name frame.conf \) -xtype f)"
while IFS= read -r file; do
  [[ -z "$file" || "$(cat "${file%/*}/host" 2>/dev/null || true)" != "$host" ]] || die "$host is the host name of an app; the window needs one of its own."
done <<< "$files"
listed=" "
for app in "${apps[@]}"; do
  [[ "$app" =~ ^[a-z][a-z0-9_]{1,30}$ && "$app" != "$APP" && "$listed" != *" $app "* ]] || die "'$app' is not another app, or is named twice."
  listed+="$app "
done
((CHECK)) || lock_all "$APP" "${apps[@]}" || die "Another install, backup, restore or setup of $APP or one of the apps is running; nothing was changed."
require_finished "$APP" "${apps[@]}"
if [[ -f "$record" ]]; then
  [[ "$(sed -n 's/^host //p' "$record")" == "$host" && "$(printf '%s\n' "${recorded[@]}" | sort)" == "$(printf '%s\n' "${apps[@]}" | sort)" ]] \
    || die "The window of $APP is on for other names; nothing was changed. First: $APP-frame --off"
else
  [[ ! -e "$site" ]] || die "$site exists and was not written by this command; nothing was changed."
fi
[[ -e "$CURRENT" ]] || die "$APP has no release installed; nothing was changed."
systemctl is-active --quiet "$UNIT" || die "$UNIT does not run; start it first. Nothing was changed."
KC_HEALTH_ATTEMPTS=3 healthy || die "$APP is not healthy; nothing was changed. See journalctl -u $UNIT."
systemctl is-active --quiet caddy || die "Caddy does not run; nothing was changed."
grep -F "unix//run/$APP/frame.sock" "/etc/caddy/sites/$APP.caddy" > /dev/null 2>&1 \
  || die "The site of $APP does not know the window yet; nothing was changed. Run setup.sh for $APP again."

# bytes <BODY_LIMIT>: as Caddy counts them.
bytes() {
  case "$1" in
    *KB) echo $((10#${1%KB} * 1000)) ;;
    *MB) echo $((10#${1%MB} * 1000000)) ;;
    *GB) echo $((10#${1%GB} * 1000000000)) ;;
  esac
}
limit="$BODY_LIMIT" seen=" "
for app in "${apps[@]}"; do
  conf="$(app_conf "$app")" env="/etc/$app/$app.env"
  require_partner "$app" "$conf"
  [[ "$conf" != */frame.conf || ("$(unit_of "$app")" =~ ^[a-z][a-z0-9_-]*\.service$ && "$(conf_value "$conf" HEALTH_PATH)" == /*) ]] \
    || die "$conf needs UNIT=<name of the unit without .service> and HEALTH_PATH=/<path>; nothing was changed."
  [[ "$(conf_value "$conf" HOUSE_APP)" == "$APP" ]] || die "HOUSE_APP in the app.conf of $app does not name $APP; nothing was changed."
  names[$app]="$(conf_value "$conf" FRAME_NAME)" settings[$app]="$(conf_value "$conf" FRAME_ORIGIN_SETTING)"
  sign_in="$(conf_value "$conf" HOUSE_SIGN_IN_SETTING)"
  [[ "${names[$app]}" =~ ^[A-Za-z][A-Za-z0-9]*$ ]] || die "The app.conf of $app names no FRAME_NAME; nothing was changed."
  [[ "${settings[$app]}" =~ ^[A-Za-z][A-Za-z0-9_]*$ ]] || die "The app.conf of $app names no FRAME_ORIGIN_SETTING; nothing was changed."
  [[ "$seen" != *" ${names[$app]} "* ]] || die "Two of the apps have the FRAME_NAME ${names[$app]}; nothing was changed."
  seen+="${names[$app]} "
  [[ -f "$env" && ! -L "$env" && "$(stat -c %u "$env")" == 0 ]] || die "$env has to be a file of root; nothing was changed."
  systemctl is-active --quiet "$(unit_of "$app")" || die "$(unit_of "$app") does not run; start it first. Nothing was changed."
  app_healthy "$app" || die "$app is not healthy; nothing was changed. See journalctl -u $(unit_of "$app")."
  answer="" expected=(house-setting=on owner=house house-link=paired house-answer=holds) first="$app-join-house"
  if [[ "$conf" == */frame.conf ]]; then
    # Such an app gave its sign-in to the house by move-sign-in.sh, and its owner command says so.
    expected=(state=moved house-link=paired house-answer=holds) first="move-sign-in.sh (README.md)"
    if release_has owner-handover "/opt/$app/current"; then
      answer="$(owner_of "$app" --move-state --ask-house | tr -d '\r')" || answer=""
    fi
  elif [[ "$sign_in" =~ ^[A-Za-z][A-Za-z0-9_]*$ && "$(env_value "$env" "$sign_in")" =~ ^[Tt][Rr][Uu][Ee]$ ]] \
    && release_has way-back "/opt/$app/current"; then
    answer="$(owner_of "$app" --way-back --ask-house | tr -d '\r')" || answer=""
  fi
  for line in "${expected[@]}"; do
    grep -qx "$line" <<< "$answer" || die "$app is not joined to $APP; nothing was changed. First: $first"
  done
  other="$(conf_value "$conf" BODY_LIMIT)"
  other="${other:-16MB}"
  [[ "$other" =~ ^[0-9]+(KB|MB|GB)$ ]] || die "BODY_LIMIT of $app must look like 16MB; nothing was changed."
  (($(bytes "$other") <= $(bytes "$limit"))) || limit="$other"
done

origin="https://$host"
# The same upstream and allowlist as the house's site: the vars line sends what is let through to the window's socket. The apps send
# Strict-Transport-Security themselves, the window does not, so the site does.
site_text="# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#
# The window of $APP, written by $APP-frame (changes here are replaced by the next run). The client addresses are those of
# /etc/caddy/$APP-allowlist.caddy.

$host {
	request_body {
		max_size $limit
	}

	vars kc_window yes

	header {
		-Server
		Strict-Transport-Security \"max-age=31536000; includeSubDomains\"
	}

	log {
		format filter {
			wrap json
			fields {
				request>headers>Authorization delete
				request>headers>Cookie delete
				resp_headers>Set-Cookie delete
			}
		}
	}

	import /etc/caddy/$APP-allowlist.caddy

	handle {
		respond 403 {
			close
		}
	}
}"

changed=0 done_well=0
finish() {
  local status=$?
  trap '' HUP INT TERM PIPE
  trap - EXIT
  set +e
  if ((!done_well && changed)); then
    ((status)) || status=1
    say "The window of $APP was not switched on. Taking everything back."
    if take_down; then say "Everything is taken back: the window of $APP is off."
    else say "Not everything could be taken back (see above). When that is solved: $APP-frame --off"; fi
  fi
  exit "$status"
}
if ((!CHECK)); then
  trap '' HUP PIPE
  trap finish EXIT
fi

# put <app> <setting> <value>
put() {
  local file="/etc/$1/$1.env"
  [[ "$(env_line_of "$file" "$2")" != "$2=$3" ]] || return 0
  touched[$1]=1
  change "set $2=$3 in $file" || return 0
  changed=1
  env_set "$file" "$2" "$3" || die "$file could not be written."
}

# The lines the settings have now, before the first change.
if [[ ! -f "$record" ]] && change "write $record"; then
  window_names=()
  for app in "${apps[@]}"; do window_names+=("${names[$app]}"); done
  text="host $host"
  for app in "${apps[@]}"; do
    text+=$'\n'"app $app ${names[$app]} ${settings[$app]}"
    line="$(env_line_of "/etc/$app/$app.env" "${settings[$app]}")"
    [[ -z "$line" ]] || text+=$'\n'"was $app ${settings[$app]} $line"
  done
  for setting in $(house_settings "${window_names[@]}"); do
    line="$(env_line_of "$ENV_FILE" "$setting")"
    [[ -z "$line" ]] || text+=$'\n'"was $APP $setting $line"
  done
  changed=1
  mark "$record" "$text" || die "$record could not be written."
fi

# The house's user reaches a socket as Caddy does, by an access list on its folder, which a start of the app sets.
# With an access list the mode an app gives its socket counts for the list, no longer for the group. Where Caddy gets in by the group,
# as with an app of a frame.conf, the group therefore needs its own entry for new files.
reload_units=0
for app in "${apps[@]}"; do
  drop_in="$(window_drop_in "$app")" group=""
  [[ "$(app_conf "$app")" != */frame.conf ]] || group=",d:g::rw"
  text="# Written by $APP-frame: the house reaches the socket of this app for its window.
[Service]
ExecStartPre=/usr/bin/setfacl -m u:$APP:x,d:u:$APP:rw$group /run/$app"
  if [[ "$(cat "$drop_in" 2>/dev/null || true)" != "$text" ]]; then
    touched[$app]=1 reload_units=1
    ((CHECK)) || changed=1
  elif ! has_access "$app"; then
    touched[$app]=1
  fi
  install_text "$drop_in" 0644 "$text"
  put "$app" "${settings[$app]}" "$origin"
done
((CHECK || !reload_units)) || systemctl daemon-reload

put "$APP" "${FRAME_SETTINGS}__Enabled" true
put "$APP" "${FRAME_SETTINGS}__Origin" "$origin"
put "$APP" "${FRAME_SETTINGS}__Socket" "/run/$APP/frame.sock"
put "$APP" "${FRAME_SETTINGS}__HouseAddress" "https://$(public_host)"
put "$APP" "${FRAME_SETTINGS}__HouseSocket" "$SOCKET"
for app in "${apps[@]}"; do
  put "$APP" "${FRAME_SETTINGS}__Apps__${names[$app]}__Address" "https://$(partner_host "$app")"
  put "$APP" "${FRAME_SETTINGS}__Apps__${names[$app]}__Socket" "/run/$app/api.sock"
done

previous_site="$(cat "$site" 2>/dev/null || true)"
((CHECK)) || [[ "$previous_site" == "$site_text" ]] || changed=1
install_text "$site" 0644 "$site_text"
if ((!CHECK)); then
  if ! caddy validate --config /etc/caddy/Caddyfile --adapter caddyfile > /dev/null 2>&1; then
    if [[ -n "$previous_site" ]]; then printf '%s\n' "$previous_site" > "$site"; else rm -f -- "$site"; fi
    die "Caddy refuses the configuration with the window; Caddy was not reloaded."
  fi
fi
site_sum="$(printf '%s\n' "$site_text" | sha256sum | cut -d' ' -f1)"
if [[ "$(cat "$loaded" 2>/dev/null || true)" != "$site_sum" ]] && change "reload caddy (configuration validated)"; then
  changed=1
  reload_caddy || die "Caddy did not take the configuration with the window."
  printf '%s\n' "$site_sum" > "$loaded"
fi

for app in "${apps[@]}"; do
  [[ -n "${touched[$app]:-}" ]] || older_than "$app" "/etc/$app/$app.env" "$(window_drop_in "$app")" || continue
  ((CHECK)) || changed=1
  restart "$app" || die "$app does not get healthy with the window; see journalctl -u $(unit_of "$app")."
done
if [[ -n "${touched[$APP]:-}" ]] || older_than "$APP" "$ENV_FILE"; then
  ((CHECK)) || changed=1
  since="$(date +%s)"
  if ! restart "$APP"; then
    say "What $UNIT says:"
    journalctl -u "$UNIT" --since "@$since" -o cat --no-pager | grep -i frame | tail -5 >&2 || true
    die "$UNIT does not start with the window."
  fi
fi
((!CHECK)) || exit 0
[[ -S "/run/$APP/frame.sock" ]] || die "$UNIT runs but serves no window: its installed release has none."
done_well=1
echo "The window of $APP is on: $origin, for ${apps[*]}."

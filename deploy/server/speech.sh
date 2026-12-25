#!/usr/bin/env bash
# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#
# Lets this app use the speech service (unit <speech app>-stt, 127.0.0.1:5095) that SPEECH_APP brings to this server (README.md). The app
# gets a client key of its own: the key stands in its settings file only, the service gets the SHA-256 in
# /etc/<speech app>/stt-clients/clients, under the APP of this app without underscores, and finds that file by a drop-in of its unit. Two
# apps whose names come out alike are refused. A client key lists models, transcribes and speaks; it installs nothing. The administrator's key of the service is neither read nor handed on. A key that stands in the settings
# file already is the one that counts, so another run repairs whatever does not fit it. When the app does not get healthy, its settings
# file comes back as it was. It never prints a key, and no key is in an argument of a process.
#
# Usage (as root): speech.sh <app.conf> [--remove] [--check]

set -euo pipefail
umask 077

# shellcheck source=lib.sh
source "$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)/lib.sh"

readonly ADDRESS="http://127.0.0.1:5095/"
readonly URL_SETTING="Speech__LocalSttUrl" KEY_SETTING="Speech__ApiKey"
# The first version of the service that knows client keys.
readonly OLDEST_SERVICE="1.2.0"

config="${1:?app.conf}"; shift
remove=0
for argument in "$@"; do
  case "$argument" in
    --remove) remove=1 ;;
    --check) CHECK=1 ;;
    *) die "Unknown argument $argument." ;;
  esac
done
require_root
load_config "$config"
require_setup
[[ -n "$SPEECH_APP" ]] || die "SPEECH_APP in the app.conf of $APP has to name the app that brings the speech service; nothing was changed."

service="$SPEECH_APP-stt"
folder="/etc/$SPEECH_APP/stt-clients"
clients="$folder/clients"
drop_in="/etc/systemd/system/$service.service.d/clients.conf"
env_copy="$ENV_FILE.before-speech"

service_exists() { systemctl cat "$service.service" >/dev/null 2>&1; }
if ((!remove)) && ! service_exists; then
  echo "There is no speech service on this server (unit $service); nothing was changed. $APP works without it. Install $SPEECH_APP, then run this again."
  exit 0
fi

# The key goes to curl over its standard input. The first option keeps out a curlrc of root.
service_code() { # <path> [<key>] ; 000 without an answer
  local code
  code="$({ [[ -z "${2:-}" ]] || printf 'header = "Authorization: Bearer %s"\n' "$2"; } \
    | curl -q -s --noproxy '*' --max-time 10 -o /dev/null -w '%{http_code}' -K - "$ADDRESS$1")" || true
  echo "${code:-000}"
}
# The service reads its client file again about once a second.
service_answers() { # <path> <key> <code>
  local _
  for _ in $(seq 15); do
    [[ "$(service_code "$1" "$2")" != "$3" ]] || return 0
    sleep 1
  done
  return 1
}
service_runs() {
  local _
  for _ in $(seq "${KC_HEALTH_ATTEMPTS:-60}"); do
    if systemctl is-active --quiet "$service.service" && [[ "$(service_code health)" == 200 ]]; then return 0; fi
    sleep 1
  done
  return 1
}
restart_service() {
  systemctl daemon-reload || return 1
  systemctl reset-failed "$service.service" 2>/dev/null || true
  systemctl restart "$service.service" && service_runs
}
# The client file the running service was started with: a drop-in counts only after a restart.
running_file() {
  local pid
  pid="$(systemctl show -p MainPID --value "$service.service")"
  [[ "$pid" =~ ^[1-9][0-9]*$ ]] || return 0
  { tr '\0' '\n' < "/proc/$pid/environ" | sed -n 's/^Stt__ClientKeyFile=//p'; } 2>/dev/null || true
}
# Only the administrator's key gets past the service's guard on a path that is no route: 404 for it, 401 for every other.
is_admin_key() {
  case "$(service_code v1/no-such-route "$1")" in
    404) return 0 ;;
    401) return 1 ;;
    *) die "$service does not say whether the key in $ENV_FILE is the one of its administrator; nothing was changed." ;;
  esac
}

hash_of() { printf '%s' "$1" | sha256sum | cut -d' ' -f1; }

# The rules of the service for its client file, under which one bad line shuts out every client: "ok <name> <hash>" or "broken <line>".
read_clients() { # <file>
  [[ -f "$1" ]] || return 0
  tr -d '\r' < "$1" | awk '
    { gsub(/^[ \t]+|[ \t]+$/, "") }
    /^#/ || /^$/ { next }
    NF != 2 || $1 !~ /^[a-z][a-z0-9]+$/ || length($1) > 32 || length($2) != 64 || $2 ~ /[^0-9A-Fa-f]/ { print "broken", NR; next }
    names[$1]++ || hashes[tolower($2)]++ { print "broken", NR; next }
    { print "ok", $1, tolower($2) }'
}

# The whole file for the lines of the other apps and the hash of this one, always in the same order.
clients_text() { # <hash of this app, or empty>
  printf '%s\n' "# Written by <app>-speech: one line for each app that may use this service, its name and the SHA-256 of its key."
  { [[ -z "$others" ]] || printf '%s\n' "$others"; [[ -z "$1" ]] || printf '%s %s\n' "$SPEECH_CLIENT" "$1"; } | LC_ALL=C sort
}

clients_as() { # <text> ; whether file, owner and mode are like that already
  [[ -f "$clients" && "$(cat "$clients")" == "$1" && "$(stat -c '%U:%G %a' "$clients")" == "root:$service 640" ]] \
    && [[ "$(stat -c '%U:%G %a' "$folder")" == "root:$service 750" ]]
}

# Checked by the rules of the service before it takes the place of the present file, in one move.
write_clients() { # <text>
  local next
  install -d -o root -g "$service" -m 0750 "$folder" || return 1
  next="$(mktemp "$clients.next-XXXXXX")" || return 1
  if printf '%s\n' "$1" > "$next" && [[ "$(cat "$next")" == "$1" ]] && ! read_clients "$next" | grep '^broken' >/dev/null \
    && chown "root:$service" "$next" && chmod 0640 "$next" && sync -- "$next" && mv -f -- "$next" "$clients"; then
    sync -- "$folder" || true
    return 0
  fi
  rm -f -- "$next"
  return 1
}

# The other apps set up on this server that have the same name at the service, whether they use it or not: one may have used it before.
same_client() {
  local files file app
  files="$(find /etc -mindepth 2 -maxdepth 2 -name server.conf -xtype f)" || return 1
  while IFS= read -r file; do
    [[ -n "$file" ]] || continue
    app="$(conf_value "$file" APP)" || return 1
    # A copy in another folder sets up nothing.
    [[ "$file" == "/etc/$app/server.conf" && "$app" != "$APP" && "$(speech_client_of "$app")" == "$SPEECH_CLIENT" ]] || continue
    echo "$app"
  done <<< "$files"
}

[[ -e "$CURRENT" ]] || die "$APP has no release installed yet; nothing was changed."
if ((!CHECK)); then
  lock_apps 0 "$APP" "$SPEECH_APP" || die "Another install, backup, restore or setup of $APP or $SPEECH_APP is running; nothing was changed."
  # No command of an app is started here, so an interrupted run has none to stop.
  LOCKED_APPS=""
fi
require_finished "$APP" "$SPEECH_APP"

[[ -f "$ENV_FILE" && ! -L "$ENV_FILE" && "$(stat -c %u "$ENV_FILE")" == 0 ]] || die "$ENV_FILE has to be a file of root; nothing was changed."
for thing in "/etc/$SPEECH_APP" "$folder" "$clients"; do
  [[ ! -e "$thing" && ! -L "$thing" ]] || root_only "$thing" || die "$thing has to belong to root alone and be no link; nothing was changed."
done
# Not even by chance a name root's shell exports.
unset key
address="$(env_value "$ENV_FILE" "$URL_SETTING")"
key="$(env_value "$ENV_FILE" "$KEY_SETTING")"
own_service=0
[[ -n "$address" && "${address%/}" != "${ADDRESS%/}" ]] || own_service=1

found="$(read_clients "$clients")"
others="$(sed -n 's/^ok //p' <<< "$found" | grep -v "^$SPEECH_CLIENT " || true)"
line_before="$(sed -n "s/^ok $SPEECH_CLIENT //p" <<< "$found")"
broken="$(sed -n 's/^broken //p' <<< "$found" | tr '\n' ' ')"
[[ -z "$broken" ]] || note "$clients has lines the service cannot read ($broken), so it lets no app in. They are left out now; an app that has no speech afterwards needs <app>-speech again."

twin="$(same_client)" || die "The apps of this server could not be looked through; nothing was changed."
twin="${twin//$'\n'/, }"
if [[ -n "$twin" ]]; then
  ((remove)) || die "$service would know $APP and $twin by the same name, $SPEECH_CLIENT; nothing was changed. One of them needs another APP."
  # The line may be the one of the other app: only the hash of the key in this app's own settings makes it this app's.
  if [[ -n "$line_before" ]] && [[ -z "$key" || "$(hash_of "$key")" != "$line_before" ]]; then
    note "the line $SPEECH_CLIENT in $clients is not of the key $APP has; it may be the one of $twin and stays."
    others+="${others:+$'\n'}$SPEECH_CLIENT $line_before"
  fi
fi

env_changed=0 restarted=0 done_well=0 new_key=0 clients_changed=0 copy_needed=0 service_touched=0

# A copy for the way back. It holds secrets and goes at the end of every run.
keep_env() {
  ((!env_changed)) || return 0
  # Without a whole copy there is no way back.
  { cp -p -- "$ENV_FILE" "$env_copy" && sync -- "$env_copy" && cmp -s -- "$ENV_FILE" "$env_copy"; } || die "$ENV_FILE could not be copied; nothing was changed in it."
  env_changed=1
}

# Without the drop-in, as before the first app; when that is not what keeps the service down, it goes back, as other apps need it.
start_without_file() {
  rm -f -- "$drop_in"
  if restart_service; then say "$service runs again as before, without $drop_in."; return; fi
  install_text "$drop_in" 0644 "$drop_in_text"
  systemctl daemon-reload || true
  say "$service does not start, also not without the client file; see journalctl -u $service."
}

go_back() {
  local as_before=1
  ((!service_touched)) || service_runs || start_without_file
  if ((env_changed)); then
    mv -f -- "$env_copy" "$ENV_FILE" || { as_before=0 copy_needed=1; say "$ENV_FILE could not be put back; it is as before in $env_copy. Put it back by hand: the next run removes that copy."; }
  fi
  # A new key is gone with the settings file, so its hash goes too. The hash of a key that was there before stays.
  if ((clients_changed && new_key && as_before)); then
    write_clients "$(clients_text "$line_before")" || say "$clients could not be put back; it holds the hash of a key nobody has."
  fi
  if ((!restarted)); then say "The settings of $APP are as before."; return; fi
  if ((env_changed)); then
    if restart_app "$APP"; then say "$APP runs again with its settings as before."
    else say "$APP does not get healthy with its settings as before either; see journalctl -u $UNIT."; fi
    return
  fi
  # The address came from a run that was cut off: the app goes on without speech, unless that is not what keeps it down.
  env_set "$ENV_FILE" "$URL_SETTING" "" || { say "$ENV_FILE could not be written."; return; }
  if restart_app "$APP"; then say "$APP runs again, without the speech service."
  else
    env_set "$ENV_FILE" "$URL_SETTING" "$ADDRESS" || true
    say "$APP does not get healthy without the speech service either; see journalctl -u $UNIT."
  fi
}

finish() {
  local status=$?
  trap '' HUP INT TERM PIPE
  trap - EXIT
  set +e
  if ((!done_well)); then
    ((status)) || status=1
    go_back
    ((copy_needed)) || clean_up
  fi
  exit "$status"
}

# What a run that was killed left beside the files; nobody else writes there while the locks are held.
clean_up() {
  find "$CONF_DIR" -maxdepth 1 -type f \( -name "$APP.env.next-*" -o -name "$APP.env.before-speech" \) -delete
  [[ ! -d "$folder" ]] || find "$folder" -maxdepth 1 -type f -name 'clients.next-*' -delete
}

begin() {
  ((!CHECK)) || return 0
  clean_up
  trap '' HUP PIPE
  trap finish EXIT
}

# The app runs with its settings file as it is now, or this ends as a failure.
run_with_settings() {
  if ((CHECK)); then
    [[ "$1" == 0 ]] || echo "would: restart $UNIT"
    return 0
  fi
  ((env_changed)) || older_than "$APP" "$ENV_FILE" || return 0
  restarted=1
  restart_app "$APP"
}

if ((remove)); then
  runs=0 was_healthy=0
  ! systemctl is-active --quiet "$UNIT" || runs=1
  ((!runs)) || ! KC_HEALTH_ATTEMPTS=3 healthy || was_healthy=1
  begin
  settings=0
  if ((!own_service)); then
    note "$URL_SETTING in $ENV_FILE names another service; it and $KEY_SETTING are left as they are."
  elif [[ -n "$address$key" ]] && settings=1 && change "take the speech service and its key out of $ENV_FILE"; then
    keep_env
    env_set "$ENV_FILE" "$URL_SETTING" "" && env_drop "$ENV_FILE" "$KEY_SETTING" || die "$ENV_FILE could not be written."
  fi
  # An app that was down before does not keep its access for that.
  if ((runs)) && ! run_with_settings "$settings"; then
    ((!was_healthy)) || die "$APP does not get healthy without the speech service; its access was not ended."
    say "$APP does not get healthy, as before this run; see journalctl -u $UNIT."
  fi
  # Key and hash go together: no way back from here on.
  trap '' INT TERM
  if [[ -e "$clients" ]]; then
    wanted="$(clients_text "")"
    if ! clients_as "$wanted" && change "take $APP out of $clients"; then
      write_clients "$wanted" || die "$clients could not be written; the access of $APP was not ended."
    fi
  fi
  ((!CHECK)) || exit 0
  done_well=1
  clean_up
  if ((own_service)) && [[ "$key" =~ ^[A-Za-z0-9._~+/=-]+$ ]] && systemctl is-active --quiet "$service.service"; then
    service_answers v1/models "$key" 401 || die "The settings are changed, but $service still takes the key $APP had; see journalctl -u $service."
  fi
  echo "$APP does not use the speech service of $SPEECH_APP any more."
  exit 0
fi

((own_service)) || die "$URL_SETTING in $ENV_FILE names another service; nothing was changed. Empty it there to use the one of $SPEECH_APP."
[[ -d "/etc/$SPEECH_APP" ]] || die "/etc/$SPEECH_APP is missing; nothing was changed."
getent group "$service" >/dev/null || die "There is no group $service; nothing was changed."
version="$(sed -n 's/\r$//; s/^stt \([0-9]\{1,\}\.[0-9]\{1,\}\.[0-9]\{1,\}\)$/\1/p' "/opt/$SPEECH_APP/current/RELEASE" 2>/dev/null | tail -1 || true)"
[[ -n "$version" ]] || die "The installed release of $SPEECH_APP does not say which speech service it has; nothing was changed."
[[ "$(printf '%s\n%s\n' "$OLDEST_SERVICE" "$version" | sort -V | sed -n 1p)" == "$OLDEST_SERVICE" ]] \
  || die "The speech service of $SPEECH_APP is version $version and knows no client keys; nothing was changed. It takes $OLDEST_SERVICE or later: update $SPEECH_APP first."
KC_HEALTH_ATTEMPTS=3 service_runs \
  || die "$service does not run or does not answer; nothing was changed. See journalctl -u $service.$([[ ! -e "$drop_in" ]] || echo " It is started with $drop_in; without that file (systemctl daemon-reload, then a restart) no other app uses it.")"
# A service without a key of its administrator is open to all: a client file would shut out the app that brings it.
[[ "$(service_code v1/models)" == 401 && "$(service_code v1/models none)" == 401 ]] \
  || die "$service does not refuse a request without a key; nothing was changed. It needs its own key first (Stt__ApiKey)."
file_in_use="$(running_file)"
[[ -z "$file_in_use" || "$file_in_use" == "$clients" ]] || die "$service uses another client file ($file_in_use); nothing was changed."
systemctl is-active --quiet "$UNIT" || die "$UNIT does not run; start it first. Nothing was changed."
KC_HEALTH_ATTEMPTS=3 healthy || die "$APP is not healthy; nothing was changed. See journalctl -u $UNIT. If an earlier run of this command was cut off: $APP-speech --remove"

begin
# A key the service would take for more or for another app is not one of this app's own.
usable=1
if [[ -z "$key" ]]; then usable=0
elif [[ ! "$key" =~ ^[A-Za-z0-9._~+/=-]{32,}$ ]]; then usable=0; note "the key in $ENV_FILE is not usable; $APP gets a new one."
elif is_admin_key "$key"; then usable=0; note "$ENV_FILE held the administrator's key of $service; $APP gets a key of its own."
elif grep -F -- " $(hash_of "$key")" <<< "$others" >/dev/null; then usable=0; note "the key in $ENV_FILE is the one of another app; $APP gets a key of its own."
fi

settings=0
if ((!usable)) && settings=1 && change "write a new key for the speech service into $ENV_FILE"; then
  key="$(openssl rand -hex 32)"
  [[ "$key" =~ ^[0-9a-f]{64}$ ]] || die "No key could be made."
  new_key=1
  keep_env
  env_set "$ENV_FILE" "$KEY_SETTING" "$key" || die "$ENV_FILE could not be written."
  usable=1
fi

if ((usable)); then wanted="$(clients_text "$(hash_of "$key")")"; else wanted=""; fi
if ! clients_as "$wanted" && change "write the hash of the key of $APP into $clients"; then
  clients_changed=1
  write_clients "$wanted" || die "$clients could not be written."
fi

drop_in_text="# Written by <app>-speech: the apps of this server that may use this service.
[Service]
Environment=Stt__ClientKeyFile=$clients"
install_text "$drop_in" 0644 "$drop_in_text"
if [[ "$(running_file)" != "$clients" ]] && change "restart $service, which ends a dictation that runs there now"; then
  service_touched=1
  if ! restart_service; then
    say "$service does not start with the client file; trying without it."
    start_without_file
    service_touched=0
    die "$APP was not connected; see journalctl -u $service."
  fi
  service_touched=0
fi

if ((!CHECK)); then
  service_answers v1/models "$key" 200 || die "$service does not take the key of $APP; see journalctl -u $service."
  [[ "$(service_code v1/models none)" == 401 && "$(service_code v1/no-such-route "$key")" == 401 ]] \
    || die "$service does not keep to the limits of a client key."
fi

if [[ -z "$address" ]] && settings=1 && change "set $URL_SETTING=$ADDRESS in $ENV_FILE"; then
  keep_env
  env_set "$ENV_FILE" "$URL_SETTING" "$ADDRESS" || die "$ENV_FILE could not be written."
fi
run_with_settings "$settings" || die "$APP does not get healthy with the speech service."
((!CHECK)) || exit 0
done_well=1
clean_up
echo "$APP uses the speech service of $SPEECH_APP. Speech models are installed in $SPEECH_APP only."

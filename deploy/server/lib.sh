#!/usr/bin/env bash
# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#
# Shared by the server scripts of deploy/server (README.md): reads an app's configuration file, announces every change before it
# happens (and only announces it with --check), and holds the lock, database, space and health steps the scripts share. Whatever
# reads or writes an app's data (dump, restore, queries in its database) runs as the app's user, never as the database superuser:
# a dump carries the app's own code, which a superuser session would run with every right on every database.
# Nothing here prints a secret. Sourced, never run.
# The values set here are used by the scripts that source this file.
# shellcheck disable=SC2034

# No pathname expansion: lists from the configuration stay what they say.
set -f

CHECK=0
FRESH_DB="" KEPT_DB=""
APP="" EXEC="" SERVICE_ARGS="" ENTRY="" HEALTH_PATH="" BODY_LIMIT="" MEMORY_MAX="" APT_PACKAGES="" BLOCKED_PATHS="" SAME_SERVER_PATHS="" BACKUP_EXCLUDE=""
ENV_EXAMPLE="" KEYRING_CERTIFICATE="" RETENTION_DAYS="" PRIVATE_HOSTS="" DB_CONNECTION_LIMIT="" CONNECTS_TO="" SAME_MACHINE_HOSTS_SETTING="" SAME_MACHINE_SWITCH="" HOUSE_APP="" IS_HOUSE="" RELEASE_COMMANDS="" HOUSE_SIGN_IN_SETTING="" DB_EXTENSIONS="" SPEECH_APP="" SPEECH_CLIENT="" FRAME_SETTINGS="" FRAME_ORIGIN_SETTING="" FRAME_NAME=""
CLOSED_MARK="" JOIN_MARK="" REPEAT_MARK="" PENDING_MARK="" STILL_CLOSED="" STILL_TO_REPEAT="" OPEN_PARTS="" LATER_PARTS=""
# The PostgreSQL extensions DB_EXTENSIONS may name: a fixed list, because only the superuser can create them.
# Before a name is added here, read its install and update scripts: they run as the superuser in a database the app has written to.
readonly KNOWN_EXTENSIONS="vector"
# The question of <app>-connect for each app of CONNECTS_TO, from the lines CONNECT_QUESTION_<app>=...
declare -gA CONNECT_QUESTIONS=()
MADE=0 TAKEN=0

die() { echo "error: $*" >&2; exit 1; }

# Each command of an app runs in a unit of its own name (kc-command-<app>-...), which goes on when the script that started it ends.
# So a run stops the commands of the apps it holds locked before it undoes, switches or starts anything, and at once when it is
# interrupted; systemctl stop waits until they have ended. The EXIT trap of a script runs after that.
LOCKED_APPS=""
stop_commands() { # <app>...
  local app
  for app in "$@"; do systemctl stop "kc-command-$app-*.service" || return 1; done
}
interrupted() { # <exit code>
  trap '' HUP INT TERM PIPE
  stop_commands $LOCKED_APPS || echo "A command of $LOCKED_APPS could not be stopped." >&2 || true
  exit "$1"
}
# INT and TERM alone: a script that has begun to ignore a lost terminal keeps ignoring it.
watch_interrupt() {
  trap 'interrupted 130' INT
  trap 'interrupted 143' TERM
}
trap 'interrupted 129' HUP
watch_interrupt
note() { echo "note: $*" || true; }
# say: a message on the way back; an output that is gone must not stop it.
say() { echo "$*" >&2 || true; }

# change "<what>": announces a change; false with --check, so the caller skips it.
change() {
  if ((CHECK)); then echo "would: $1"; return 1; fi
  echo "change: $1" || true
}

# install_text <target> <mode> <text>: writes a file of this app only when it differs.
install_text() {
  if [[ -f "$1" ]] && [[ "$(cat "$1")" == "$3" ]]; then return 0; fi
  change "write $1" || return 0
  install -d -m 0755 "$(dirname "$1")"
  # Written beside and renamed: a script that runs meanwhile keeps the one it began with.
  printf '%s\n' "$3" > "$1.next"
  chmod "$2" "$1.next"
  mv -f -- "$1.next" "$1"
}

# The hosts file of the unit alone (PRIVATE_HOSTS): the names listed in same-server-names resolve to loopback for this app and for
# nobody else.
write_private_hosts() {
  local names="$CONF_DIR/same-server-names" name own="" content
  while IFS= read -r name || [[ -n "$name" ]]; do
    name="${name%$'\r'}"
    [[ -z "$name" || "$name" == \#* ]] && continue
    [[ "$name" =~ ^[a-z0-9-]+(\.[a-z0-9-]+)*\.[a-z]{2,}$ ]] || die "$names: '$name' is not a public host name."
    own+="$name "
  done < <(cat "$names" 2>/dev/null || true)
  # A line of the server's own file that names one of them would win over ours.
  # Only the listed names leave a line of the server's file; its other names keep resolving.
  content="$(awk -v own="$own" 'BEGIN { split(own, list, " "); for (i in list) mine[list[i]] = 1 }
    /^[[:space:]]*(#|$)/ { print; next }
    { body = $0; sub(/#.*/, "", body); count = split(body, field); line = field[1]; kept = 0; dropped = 0
      for (i = 2; i <= count; i++) if (tolower(field[i]) in mine) dropped = 1; else { line = line " " field[i]; kept = 1 }
      if (!dropped) print; else if (kept) print line }' /etc/hosts)"
  for name in $own; do content+=$'\n'"127.0.0.1 $name"; done
  install_text "$CONF_DIR/hosts" 0644 "$content"
}

require_root() { [[ $EUID -eq 0 ]] || die "Run as root."; }

# The name an app has at the speech service of another app.
speech_client_of() { echo "${1//_/}"; } # <app>

# The file is read, never executed: KEY=value lines with a known key and a value without quotes or shell characters.
load_config() {
  local file="$1" line key value
  [[ -f "$file" ]] || die "No configuration file $file."
  while IFS= read -r line || [[ -n "$line" ]]; do
    line="${line%$'\r'}"
    [[ -z "$line" || "$line" == \#* ]] && continue
    # A question is text for people: it may hold any printable character. It is only ever printed.
    if [[ "$line" =~ ^CONNECT_QUESTION_([a-z][a-z0-9]{1,11})=(.*)$ ]]; then
      [[ -n "${BASH_REMATCH[2]}" && "${BASH_REMATCH[2]}" != *[[:cntrl:]]* ]] || die "Unreadable line in $file: ${line%%=*}"
      CONNECT_QUESTIONS["${BASH_REMATCH[1]}"]="${BASH_REMATCH[2]}"
      continue
    fi
    [[ "$line" =~ ^([A-Z_]+)=([A-Za-z0-9\ ._/:=@+*-]*)$ ]] || die "Unreadable line in $file: ${line%%=*}"
    key="${BASH_REMATCH[1]}" value="${BASH_REMATCH[2]}"
    case "$key" in
      APP|EXEC|SERVICE_ARGS|ENTRY|HEALTH_PATH|BODY_LIMIT|MEMORY_MAX|APT_PACKAGES|BLOCKED_PATHS|SAME_SERVER_PATHS|BACKUP_EXCLUDE|ENV_EXAMPLE|KEYRING_CERTIFICATE|RETENTION_DAYS|PRIVATE_HOSTS|DB_CONNECTION_LIMIT|CONNECTS_TO|SAME_MACHINE_HOSTS_SETTING|SAME_MACHINE_SWITCH|HOUSE_APP|IS_HOUSE|RELEASE_COMMANDS|HOUSE_SIGN_IN_SETTING|DB_EXTENSIONS|SPEECH_APP|FRAME_SETTINGS|FRAME_ORIGIN_SETTING|FRAME_NAME)
        printf -v "$key" '%s' "$value" ;;
      *) die "Unknown key $key in $file." ;;
    esac
  done < "$file"

  [[ "$APP" =~ ^[a-z][a-z0-9_]{1,30}$ ]] || die "APP must be a short lower-case name."
  case "$APP" in
    auditus|distill|atrium|cogiart|postgres|root|backup|caddy|template0|template1) die "APP must not be $APP." ;;
  esac
  local package
  for package in $APT_PACKAGES; do
    [[ "$package" =~ ^[a-z0-9][a-z0-9.+-]*$ && "$package" != *- ]] || die "APT_PACKAGES: '$package' is not a package name."
  done
  local extension
  [[ "$DB_EXTENSIONS" != *[^a-z0-9_\ ]* ]] || die "DB_EXTENSIONS holds names from this list: $KNOWN_EXTENSIONS."
  for extension in $DB_EXTENSIONS; do
    [[ " $KNOWN_EXTENSIONS " == *" $extension "* ]] || die "DB_EXTENSIONS: '$extension' is none of: $KNOWN_EXTENSIONS."
  done
  [[ -n "$EXEC" && -n "$ENTRY" && "$HEALTH_PATH" == /* && -n "$ENV_EXAMPLE" ]] || die "EXEC, ENTRY, HEALTH_PATH and ENV_EXAMPLE are required."
  BODY_LIMIT="${BODY_LIMIT:-16MB}" MEMORY_MAX="${MEMORY_MAX:-1G}" RETENTION_DAYS="${RETENTION_DAYS:-14}"
  [[ "$BODY_LIMIT" =~ ^[0-9]+(KB|MB|GB)$ ]] || die "BODY_LIMIT must look like 16MB."
  [[ "$MEMORY_MAX" =~ ^[0-9]+[KMGT]$ ]] || die "MEMORY_MAX must look like 1G."
  [[ "$RETENTION_DAYS" =~ ^[1-9][0-9]*$ ]] || die "RETENTION_DAYS must be a whole number >= 1."

  local path
  for path in $SAME_SERVER_PATHS; do
    [[ "$path" =~ ^/[A-Za-z0-9._-]+(/[A-Za-z0-9._-]+)*$ ]] || die "SAME_SERVER_PATHS: '$path' is not a path such as /mcp."
    [[ " ${BLOCKED_PATHS,,} " != *" ${path,,} "* ]] || die "'$path' is in BLOCKED_PATHS and in SAME_SERVER_PATHS."
  done
  [[ -z "$DB_CONNECTION_LIMIT" || "$DB_CONNECTION_LIMIT" =~ ^[1-9][0-9]{0,3}$ ]] || die "DB_CONNECTION_LIMIT must be a whole number >= 1."
  [[ -z "$PRIVATE_HOSTS" || "$PRIVATE_HOSTS" == yes ]] || die "PRIVATE_HOSTS must be yes or left out."
  [[ -z "$IS_HOUSE" || "$IS_HOUSE" == yes ]] || die "IS_HOUSE must be yes or left out."
  if [[ -n "$HOUSE_APP" ]]; then
    [[ "$HOUSE_APP" =~ ^[a-z][a-z0-9_]{1,30}$ && "$HOUSE_APP" != "$APP" ]] || die "HOUSE_APP must be the APP of another app of this server."
    [[ "$PRIVATE_HOSTS" == yes ]] || die "HOUSE_APP needs PRIVATE_HOSTS=yes: the app reaches its house on this server only."
  fi
  if [[ -n "$SPEECH_APP" ]]; then
    [[ "$SPEECH_APP" =~ ^[a-z][a-z0-9_]{1,30}$ && "$SPEECH_APP" != "$APP" ]] || die "SPEECH_APP must be the APP of another app of this server."
    # The speech service takes no underscore in a name: it knows this app by its APP without them.
    SPEECH_CLIENT="$(speech_client_of "$APP")"
    [[ "$SPEECH_CLIENT" =~ ^[a-z][a-z0-9]+$ ]] || die "With SPEECH_APP, APP without its underscores must be a lower-case letter, then letters or digits."
  fi
  [[ -z "$FRAME_SETTINGS" || "$IS_HOUSE" == yes ]] || die "FRAME_SETTINGS needs IS_HOUSE=yes: only the house has a window."
  [[ "$FRAME_NAME" =~ ^([A-Za-z][A-Za-z0-9]*)?$ ]] || die "FRAME_NAME must be a name of letters and digits."
  for key in SAME_MACHINE_HOSTS_SETTING SAME_MACHINE_SWITCH HOUSE_SIGN_IN_SETTING FRAME_SETTINGS FRAME_ORIGIN_SETTING; do
    [[ "${!key}" =~ ^([A-Za-z][A-Za-z0-9_]*)?$ ]] || die "$key must be the name of a setting such as Notes__Mcp__AllowFromSameMachine."
  done
  # The names of CONNECTS_TO become parts of paths and unit names, and each app knows the other by its APP: an app's partner key
  # is a lower-case letter, then up to 11 letters or digits.
  local entry partner listed=" "
  for entry in $CONNECTS_TO; do
    [[ "$entry" =~ ^([a-z][a-z0-9]{1,11})=/[A-Za-z0-9._-]+(/[A-Za-z0-9._-]+)*$ ]] \
      || die "CONNECTS_TO: '$entry' is not <app>=<path> such as notes=/mcp."
    partner="${BASH_REMATCH[1]}"
    [[ "$partner" != "$APP" && "$listed" != *" $partner "* ]] || die "CONNECTS_TO: '$partner' is this app or listed twice."
    [[ -n "${CONNECT_QUESTIONS[$partner]:-}" ]] || die "CONNECTS_TO: the line CONNECT_QUESTION_$partner=... is missing."
    listed+="$partner "
  done
  for partner in "${!CONNECT_QUESTIONS[@]}"; do
    [[ "$listed" == *" $partner "* ]] || die "CONNECT_QUESTION_$partner: CONNECTS_TO does not name $partner."
  done
  [[ -z "$CONNECTS_TO" || "$APP" =~ ^[a-z][a-z0-9]{1,11}$ ]] \
    || die "With CONNECTS_TO, APP must be a lower-case letter, then up to 11 letters or digits."
  EXEC="${EXEC//@APP@/$APP}"
  SERVICE_ARGS="${SERVICE_ARGS//@APP@/$APP}"
  BASE="/opt/$APP" RELEASES="/opt/$APP/releases" CURRENT="/opt/$APP/current" DATA="/var/lib/$APP" CONF_DIR="/etc/$APP"
  BACKUPS="/var/backups/kc/$APP" SOCKET="/run/$APP/api.sock" ENV_FILE="/etc/$APP/$APP.env"
  LIB_DIR="/usr/local/lib/kc-server/$APP" PROXY_GROUP="$APP-proxy" UNIT="$APP.service"
  CLOSED_MARK="$CONF_DIR/restore-unfinished" JOIN_MARK="$CONF_DIR/own-door-closed" REPEAT_MARK="$CONF_DIR/connections-to-end"
  PENDING_MARK="$CONF_DIR/not-ended"
  STILL_CLOSED="$UNIT stays stopped, also after a reboot: a restore is unfinished, and an access to or from another app that was ended since the backup may be back. When the cause above is solved: $APP-restore --finish"
  STILL_TO_REPEAT="Not every access of $APP to and from other apps is ended yet; until then it cannot be connected. When the cause above is solved: $APP-restore --finish"
}

# setup_sum <app.conf> <folder of the server scripts>: one value over everything a run of setup.sh puts on the server.
setup_sum() {
  cat -- "$1" "$2/lib.sh" "$2/setup.sh" "$2/install-release.sh" "$2/backup.sh" "$2/restore.sh" "$2/connect.sh" "$2/connections.sh" \
    "$2/way-back.sh" "$2/join-house.sh" "$2/move-sign-in.sh" "$2/run-command.sh" "$2/owner-command.sh" "$2/speech.sh" "$2/frame.sh" \
    "$2"/templates/Caddyfile.base "$2"/templates/allowlist.caddy "$2"/templates/site.caddy \
    "$2"/templates/api.service "$2"/templates/backup.service "$2"/templates/backup.timer \
    "$2"/templates/connections.service "$2"/templates/connections.timer | sha256sum | cut -d' ' -f1
}

stamp() { date -u +%Y%m%dT%H%M%SZ; }

# The marker setup leaves before it creates anything: without it, nothing of this name is ours.
is_set_up() { [[ -f "$CONF_DIR/server.conf" ]] && grep -E "^APP=$APP"$'\r?$' "$CONF_DIR/server.conf" >/dev/null; }
require_setup() { is_set_up || die "$APP is not set up by these scripts; run setup.sh first."; }

# One job per app at a time: install, backup, restore. A backup started by an install runs under its lock.
lock_app() { # <seconds to wait>
  [[ "${KC_LOCK_HELD:-}" != "$APP" ]] || return 0
  # A folder of root's own: an app that could open the lock file could hold the lock.
  install -d -m 0700 /run/kc
  exec 9>"/run/kc/$APP.lock"
  flock -w "$1" 9 || die "Another install, backup or restore of $APP is running."
  export KC_LOCK_HELD="$APP"
  LOCKED_APPS="$APP"
}

# The locks of two apps, for a job that writes into both. Always taken in the order of the app names, and neither is held while
# waiting for the other, so two apps cannot block each other. Held until the calling (sub)shell ends.
lock_apps() { # <seconds to wait> <app> <app>
  local LC_ALL=C first="$2" second="$3" until_second=$((SECONDS + $1)) first_lock second_lock
  if [[ "$3" < "$2" ]]; then first="$3" second="$2"; fi
  install -d -m 0700 /run/kc
  while true; do
    exec {first_lock}>"/run/kc/$first.lock" {second_lock}>"/run/kc/$second.lock"
    if flock -n "$first_lock" && flock -n "$second_lock"; then LOCKED_APPS="$first $second"; return 0; fi
    exec {first_lock}>&- {second_lock}>&-
    ((SECONDS < until_second)) || return 1
    sleep 5
  done
}

# Waits until no job holds the lock of an app, and takes none.
wait_free() { # <seconds to wait> <app>
  install -d -m 0700 /run/kc
  flock -w "$1" "/run/kc/$2.lock" true
}

# After a restore. Two marks in /etc/<app>, written by root as a whole:
#   restore-unfinished    the unit does not start while it lies there. It names what is to do: issued (what the app issued to other
#                         apps), stored (what it holds from them), disconnect (every app paired with it, a house), forget (that root
#                         attested its own link to the house), mixed (database and files may not belong together), release
#                         (a way back of a release did not end: database and installed release may not fit together).
#   connections-to-end    the database was older than the connections and had no place for the owner's no: the same commands run again
#                         after the first start, and nothing is connected or renewed before.
mark() { # <file> <what is to do>
  printf '%s\n' "$2" > "$1.next" && chmod 0600 "$1.next" && mv -f -- "$1.next" "$1" && sync -- "$1" "$CONF_DIR"
}

# Whether a release has a set of commands: named in RELEASE_COMMANDS of ITS deploy/app.conf, not in the server's copy, which a rollback
# leaves as it is. Without a release folder, the installed one. A release without a command does not refuse the switch: it migrates the
# database and starts as a server. Known: pairing, connections, key-ring-check,
# way-back, emergency-link, owner-handover, owner-mark.
release_has() { # <command set> [<release folder>]
  local conf="${2:-$CURRENT}/deploy/app.conf"
  [[ -f "$conf" ]] && [[ " $(conf_value "$conf" RELEASE_COMMANDS) " == *" $1 "* ]]
}

# A command of a release that is not installed, run as the app's own command line is: same user, settings and hosts file.
command_of_release() { # <release folder> <switch> [<argument>...]
  local -a host_binds=()
  [[ "$PRIVATE_HOSTS" != yes ]] || host_binds=(-p "BindReadOnlyPaths=$CONF_DIR/hosts:/etc/hosts")
  # shellcheck disable=SC2086
  systemd-run --wait --pipe --collect -q --unit="kc-command-$APP-$BASHPID-$RANDOM" -p "User=$APP" -p "Group=$PROXY_GROUP" -p "SupplementaryGroups=$APP" \
    -p Type=oneshot -p "TimeoutStartSec=${KC_COMMAND_SECONDS:-120}" -p TimeoutStopSec=10 -p Environment=Logging__LogLevel__Default=Warning "${host_binds[@]}" \
    -p "EnvironmentFile=$ENV_FILE" -p "WorkingDirectory=$1/api" /bin/bash "$LIB_DIR/run-command.sh" ${EXEC//"$CURRENT"/"$1"} "${@:2}" < /dev/null
}

# Before a command of the access between apps runs in an app's installed release. A release installed before the entry may have the
# commands; a newer release of it says so.
require_connection_commands() { # <app>
  release_has connections "/opt/$1/current" \
    || die "The installed release of $1 does not list connections in RELEASE_COMMANDS of its deploy/app.conf, so no command of it was run (a release without it would start a second server). Nothing was changed. Install a release of $1 that lists it, then run this again."
}

# What the installed release could not end stays on record until a release with the commands ran it (take_pending).
remember_pending() { # <part>
  local parts
  parts="$(cat "$PENDING_MARK" 2>/dev/null || true)"
  [[ " $parts " == *" $1 "* ]] || mark "$PENDING_MARK" "$parts $1"
}

# A pairing command of the installed release. An app that has not that side of the pairing answers 9, which is no failure;
# 2 stays a wrong call. A release
# without the commands has nothing that could end the pairing: the part stays on record and the app goes on. KC_COMMAND_SECONDS bounds
# the command as every other one, and a command that does not end keeps the service stopped.
pairing_of_release() { # <switch> <part>
  local status=0
  if release_has pairing; then
    owner_of "$APP" "$1" || status=$?
    ((status != 9)) || status=0
    return "$status"
  fi
  remember_pending "$2" || return 1
  note "NOT ENDED: the installed release of $APP lists no pairing commands, so $1 was not run. If apps are paired here, disconnect them on the house's web page. The next release that lists the commands runs it by itself ($PENDING_MARK records it); then pair anew."
}

# The same for the access between apps. A release may have these commands and not say so yet; only root knows that, so root is told how.
connection_of_release() { # <switch> <verb> <part>
  if release_has connections; then
    owner_of "$APP" "$1" "$2"
    return $?
  fi
  remember_pending "$3" || return 1
  note "NOT ENDED: the installed release of $APP does not list the commands of the access between apps, so $1 $2 was not run; an access ended since the backup may be back. If this release has them ($APP was connected with it by <app>-connect), add the word connections to RELEASE_COMMANDS in /opt/$APP/current/deploy/app.conf and run now: $APP-owner $1 $2, delete the word $3 from $PENDING_MARK and connect anew. If not, never add it (the command would start a second server): install a release whose deploy/app.conf lists connections in RELEASE_COMMANDS, then run it."
}

# Ends the named access. OPEN_PARTS is what failed, LATER_PARTS what the app wants to be asked again after its first start (exit code 8).
end_connections() { # <issued, stored, disconnect, forget>
  local part status
  OPEN_PARTS="" LATER_PARTS=""
  for part in $1; do
    status=0
    case "$part" in
      issued) connection_of_release --app-token revoke-all issued || status=$? ;;
      stored) connection_of_release --app-connection separate-all stored || status=$? ;;
      disconnect) pairing_of_release --disconnect-all-apps disconnect || status=$? ;;
      forget) pairing_of_release --forget-same-server forget || status=$? ;;
      *) status=1 ;;
    esac
    case "$status" in
      0) ;;
      8) LATER_PARTS+=" $part" ;;
      *) OPEN_PARTS+=" $part"; say "Failed for $APP: $part (exit code $status)." ;;
    esac
  done
}

# Parts on record that the installed release can end now keep the service closed until they are ended.
take_pending() {
  local part key take="" keep=""
  [[ -e "$PENDING_MARK" ]] || return 0
  for part in $(cat "$PENDING_MARK"); do
    case "$part" in
      issued | stored) key=connections ;;
      *) key=pairing ;;
    esac
    if release_has "$key"; then take+=" $part"; else keep+=" $part"; fi
  done
  [[ -n "$take" ]] || return 0
  mark "$CLOSED_MARK" "$(cat "$CLOSED_MARK" 2>/dev/null || true)$take" || return 1
  if [[ -n "$keep" ]]; then mark "$PENDING_MARK" "$keep"; else rm -f -- "$PENDING_MARK"; fi
}

# Before the service starts: true when nothing keeps it closed any more.
settle_restore() {
  local parts
  take_pending || return 1
  [[ -e "$CLOSED_MARK" ]] || return 0
  parts="$(cat "$CLOSED_MARK")" || return 1
  if [[ " $parts " == *" mixed "* ]]; then
    say "Database and files of $APP may not belong together; $APP-restore --finish says what to look at."
    return 1
  fi
  if [[ " $parts " == *" release "* ]]; then
    say "Database and installed release of $APP may not fit together; $APP-restore --finish says what to look at."
    return 1
  fi
  end_connections "$parts"
  if [[ -n "$LATER_PARTS" ]]; then
    mark "$REPEAT_MARK" "$(cat "$REPEAT_MARK" 2>/dev/null || true)$LATER_PARTS" || return 1
  fi
  if [[ -n "$OPEN_PARTS" ]]; then
    mark "$CLOSED_MARK" "$OPEN_PARTS" || true
    return 1
  fi
  rm -f -- "$CLOSED_MARK"
}

# After the service started and migrated its database.
repeat_ending() {
  [[ -e "$REPEAT_MARK" ]] || return 0
  end_connections "$(cat "$REPEAT_MARK")"
  if [[ -n "$OPEN_PARTS$LATER_PARTS" ]]; then
    mark "$REPEAT_MARK" "$OPEN_PARTS$LATER_PARTS" || true
    return 1
  fi
  rm -f -- "$REPEAT_MARK"
}

require_finished() { # <app>...
  local app
  for app in "$@"; do
    [[ ! -e "/etc/$app/restore-unfinished" && ! -e "/etc/$app/connections-to-end" ]] \
      || die "A restore of $app is unfinished; nothing was done. First: $app-restore --finish"
    # The mark of an app with restore scripts of its own.
    [[ ! -e "/etc/$app/restore-pending" ]] \
      || die "A restore of $app is unfinished (/etc/$app/restore-pending); nothing was done. Finish that restore first."
  done
}

# Connections between apps of this server (CONNECTS_TO). The other app's name is checked by load_config before it comes here.
# Root's own and writable by nobody else, no link.
root_only() { [[ -e "$1" && ! -L "$1" && "$(stat -c %u "$1")" == 0 && -z "$(find "$1" -maxdepth 0 -perm /022)" ]]; }

# One value of another app's configuration, without its other keys: that app may be set up by a newer version of these scripts.
conf_value() { sed -n "s/\r\$//; s/^$2=//p" "$1" | tail -1; }

# connect_path <app>: the path CONNECTS_TO names for it.
connect_path() {
  local entry
  for entry in $CONNECTS_TO; do
    [[ "${entry%%=*}" != "$1" ]] || { echo "${entry#*=}"; return 0; }
  done
  return 1
}

# Where the values of an app stand: what its setup left, or /etc/<app>/frame.conf, which root writes for an app that these scripts did not
# set up (README.md, "The window of the house" and "Connections between apps").
app_conf() { # <app>
  if [[ ! -e "/etc/$1/server.conf" && -e "/etc/$1/frame.conf" ]]; then echo "/etc/$1/frame.conf"; else echo "/etc/$1/server.conf"; fi
}

# The unit of an app has its name, unless its frame.conf names another one.
unit_of() { # <app>
  local unit=""
  [[ "$(app_conf "$1")" != */frame.conf ]] || unit="$(conf_value "$(app_conf "$1")" UNIT)"
  echo "${unit:-$1}.service"
}

require_partner() { # <app> [<its configuration file>]
  local file="${2:-/etc/$1/server.conf}"
  root_only "/etc/$1" && root_only "$file" && grep -E "^APP=$1"$'\r?$' "$file" >/dev/null || die "$1 is not set up by these scripts on this server."
  [[ -x "/usr/local/sbin/$1-owner" && -e "/opt/$1/current" ]] || die "$1 has no release installed yet."
}

# The host name setup wrote for another app: one name, in a file only root writes.
partner_host() { # <app>
  local file="/etc/$1/host" lines=()
  root_only "/etc/$1" && root_only "$file" && [[ -f "$file" ]] || die "$file is missing, or does not belong to root alone."
  mapfile -t lines < "$file"
  [[ ${#lines[@]} == 1 && "${lines[0]}" =~ ^[a-z0-9-]+(\.[a-z0-9-]+)*\.[a-z]{2,}$ ]] || die "$file does not hold exactly one host name."
  echo "${lines[0]}"
}

# A command of an app's own command line that takes no input. One that hangs is ended after two minutes.
owner_of() { KC_COMMAND_SECONDS="${KC_COMMAND_SECONDS:-120}" "/usr/local/sbin/$1-owner" "${@:2}" < /dev/null; }

# The state of the line a status command prints, beside which the app may log.
state_of() { sed -n 's/^state=\([a-z]*\).*/\1/p' <<< "$1"; }

# env_value <file> <name>: the value of a setting; its last line counts and the name has no case, as for the app.
env_value() {
  local found
  found="$(tr -d '\r' < "$1" | grep -Ei -- "^$2=" | tail -1 || true)"
  found="${found#*=}"; found="${found%\"}"
  echo "${found#\"}"
}

# env_list_has <file> <name> <value>: whether a line <name>__<number> holds the value.
env_list_has() { tr -d '\r"' < "$1" | grep -Eix -- "$2__[0-9]+=${3//./\\.}" > /dev/null; }

# The number after the highest one of a list setting.
env_next_number() { # <file> <name>
  local last
  last="$(tr -d '\r' < "$1" | grep -Eio -- "^$2__[0-9]+=" | grep -Eo '[0-9]+=$' | tr -d '=' | sort -n | tail -1 || true)"
  if [[ -z "$last" ]]; then echo 0; else echo $((10#$last + 1)); fi
}

# env_set <file> <name> <value>: replaces the lines of the setting, or adds one. The whole file changes place at once, with owner and
# mode as before.
env_set() {
  local file="$1" next
  next="$(mktemp "$file.next-XXXXXX")"
  # grep answers 1 when no other line is left; anything else, as a full disk, keeps the file as it is.
  { { grep -Eiv -- "^$2=" "$file" || [[ $? == 1 ]]; } && printf '%s=%s\n' "$2" "$3"; } > "$next" && sync -- "$next" \
    && chown --reference="$file" "$next" && chmod --reference="$file" "$next" && mv -f -- "$next" "$file" \
    || { rm -f -- "$next"; return 1; }
}

# env_drop <file> <name>: takes the lines of the setting out, in the same way.
env_drop() {
  local file="$1" next
  next="$(mktemp "$file.next-XXXXXX")"
  { grep -Eiv -- "^$2=" "$file" || [[ $? == 1 ]]; } > "$next" && sync -- "$next" \
    && chown --reference="$file" "$next" && chmod --reference="$file" "$next" && mv -f -- "$next" "$file" \
    || { rm -f -- "$next"; return 1; }
}

# The window of a house (frame.sh). Its record /etc/<house>/frame names the window's host, its apps (app, name in the window, setting
# for the frame origin) and the lines the settings had before.
window_record() { echo "/etc/$1/frame"; } # <house>
window_drop_in() { echo "/etc/systemd/system/$(unit_of "$1").d/window.conf"; } # <app>
env_line_of() { tr -d '\r' < "$1" | grep -i -- "^$2=" | tail -1 || true; } # <file> <name>

# window_put_back <house> <app> <setting>: the setting of the app stands as before the window again.
window_put_back() {
  local file="/etc/$2/$2.env" before
  before="$(sed -n "s/^was $2 $3 //p" "$(window_record "$1")")"
  [[ "$(env_line_of "$file" "$3")" != "$before" ]] || return 0
  change "take $3 back in $file" || return 0
  env_drop "$file" "$3" && { [[ -z "$before" ]] || printf '%s\n' "$before" >> "$file"; }
}

# Takes the house's way to the socket of an app out of its unit; the next start of the app has it no more.
window_take_access() { # <app>
  local drop_in
  drop_in="$(window_drop_in "$1")"
  [[ -e "$drop_in" ]] || return 0
  change "remove $drop_in" || return 0
  rm -f -- "$drop_in" || return 1
  rmdir -- "${drop_in%/*}" 2>/dev/null || true
  systemctl daemon-reload
}

# older_than <app> <file>...: whether one of the files changed after the service of the app was last started. When that cannot be told,
# it counts as changed.
older_than() {
  local since file changed
  since="$(TZ=UTC systemctl show --timestamp=us -p InactiveExitTimestamp --value "$(unit_of "$1")" 2>/dev/null)" || return 0
  [[ -n "$since" ]] || return 0
  for file in "${@:2}"; do
    [[ -e "$file" ]] || continue
    changed="$(find "$file" -newerct "$since")" || return 0
    [[ -z "$changed" ]] || return 0
  done
  return 1
}

# restart_app <app>: restarts it and waits until it is healthy again. Also for the other app of a connection.
restart_app() (
  local APP="$1" UNIT SOCKET="/run/$1/api.sock" CONF_DIR="/etc/$1" HEALTH_PATH
  UNIT="$(unit_of "$1")"
  HEALTH_PATH="$(conf_value "$(app_conf "$1")" HEALTH_PATH)"
  change "restart $UNIT"
  systemctl restart "$UNIT" && healthy
)

# pipe_secret <other app> <issue|renew> <--again or empty> <pair|renew> [address]: the other app's command makes the secret and this
# app's command takes it, joined by one pipe and nothing else, so it is in no argument, variable, file or log. Sets MADE and TAKEN to
# the two exit codes and succeeds only when both are 0.
pipe_secret() {
  local sides made=(--app-token "$2" "$APP") taken=(--app-connection "$4" "$1")
  [[ -z "$3" || "$2" != issue ]] || made+=("$3")
  [[ "$4" != pair ]] || taken+=("$5")
  [[ -z "$3" || "$4" != pair ]] || taken+=("$3")
  local -x KC_COMMAND_SECONDS="${KC_COMMAND_SECONDS:-120}"
  "/usr/local/sbin/$1-owner" "${made[@]}" < /dev/null | "/usr/local/sbin/$APP-owner" "${taken[@]}" \
    && sides=("${PIPESTATUS[@]}") || sides=("${PIPESTATUS[@]}")
  MADE=${sides[0]} TAKEN=${sides[1]}
  ((MADE == 0 && TAKEN == 0))
}

# The rule in an app's site that closes its SAME_SERVER_PATHS for every other computer, with \t and \n written out: setup puts it into the
# site, connect looks for it there.
closed_to_others() { # <paths, separated by spaces>
  local path paths=""
  for path in $1; do paths+=" $path $path/*"; done
  [[ -z "$paths" ]] || printf '%s' "\t@elsewhere {\n\t\tpath$paths\n\t\tnot remote_ip 127.0.0.0/8 ::1\n\t}\n\thandle @elsewhere {\n\t\trespond 403\n\t}"
}

# Administration (create, rename, drop, catalogue) as the database superuser, in the maintenance database. The one exception is
# extension_sql.
pg() { (cd / && runuser -u postgres -- env PGOPTIONS='-c search_path=pg_catalog' psql -X -v ON_ERROR_STOP=1 -tAq -d postgres "$@"); }
# Everything that touches data runs as the app's user (peer sign-in over the local socket).
# With an empty environment: nothing of root's shell reaches a process that runs as the app's user.
as_app() { (cd / && runuser -u "$APP" -- env -i PATH=/usr/local/sbin:/usr/local/bin:/usr/sbin:/usr/bin:/sbin:/bin "$@"); }
app_sql() { as_app psql -h /var/run/postgresql -X -v ON_ERROR_STOP=1 -tAq -d "$1" -c "$2"; }
dump_database() { as_app pg_dump -h /var/run/postgresql --format=custom --no-owner --no-privileges --dbname="$APP"; }

# The superuser in a database of the app, for its extensions only: it creates and updates them and looks them up in the catalogue, with
# the catalogue as the only search path. The app's role cannot do it and gets no right for it.
extension_sql() { (cd / && runuser -u postgres -- env PGOPTIONS='-c search_path=pg_catalog' psql -X -v ON_ERROR_STOP=1 -tAq -d "$1" -c "$2"); }

# The package of the distribution that brings an extension for the PostgreSQL that runs here.
extension_package() { # <extension>
  local major
  major=$(($(pg -c 'SHOW server_version_num') / 10000))
  case "$1" in
    vector) echo "postgresql-$major-pgvector" ;;
  esac
}

extension_available() { [[ "$(pg -c "SELECT 1 FROM pg_available_extensions WHERE name = '$1'")" == 1 ]]; }

create_extensions() { # <database>
  local extension
  for extension in $DB_EXTENSIONS; do
    extension_available "$extension" \
      || { say "This PostgreSQL has no extension $extension. Name its package in APT_PACKAGES ($(extension_package "$extension")) and run setup again."; return 1; }
    extension_sql "$1" "CREATE EXTENSION IF NOT EXISTS \"$extension\" SCHEMA public" || return 1
  done
}

# Loads a dump as the app's role. The extensions of DB_EXTENSIONS are in the database already, and their entries (creation and comment)
# belong to the superuser, so they are left out.
restore_dump() { # <database> <dump>
  local load=(pg_restore -h /var/run/postgresql --no-owner --no-privileges --exit-on-error --dbname="$1")
  local entry='^[0-9]+; [0-9]+ [0-9]+ (EXTENSION|COMMENT) - (EXTENSION )?' contents extension list status=0
  contents="$(as_app pg_restore --list < "$2")" || return 1
  for extension in $KNOWN_EXTENSIONS; do
    if [[ " $DB_EXTENSIONS " != *" $extension "* ]] && grep -E "$entry$extension *\$" <<< "$contents" >/dev/null; then
      say "The dump needs the extension $extension, but DB_EXTENSIONS of $APP does not name it. Add it to app.conf and run setup again."
      return 1
    fi
  done
  if [[ -z "$DB_EXTENSIONS" ]]; then
    # With its value: in an EXIT trap (going back) bash before 5.3 makes a bare return give the status from before the trap.
    as_app "${load[@]}" < "$2"
    return $?
  fi
  # Readable by the app's role, writable by root alone. It holds names of tables, no data.
  list="$(mktemp /tmp/kc-contents-XXXXXX)" || return 1
  grep -Ev "$entry(${DB_EXTENSIONS// /|}) *\$" <<< "$contents" > "$list" && chgrp "$APP" "$list" && chmod 0640 "$list" \
    && as_app "${load[@]}" --use-list="$list" < "$2" || status=1
  rm -f -- "$list"
  return "$status"
}

# A unit file changed without a reload leaves systemd with the old unit, which may not know the mark that keeps a service closed.
current_unit() {
  [[ "$(systemctl show -p NeedDaemonReload --value "$UNIT" 2>/dev/null)" != yes ]] || systemctl daemon-reload
}

database_exists() { [[ "$(pg -c "SELECT 1 FROM pg_database WHERE datname = '$1'")" == 1 ]]; }

drop_database() { pg -c "DROP DATABASE IF EXISTS \"$1\""; }

# A new, empty database of this app that only its own role can connect to, with the extensions it asks for.
create_database() {
  pg -c "CREATE DATABASE \"$1\" OWNER \"$APP\" ENCODING 'UTF8' TEMPLATE template0" || return 1
  pg -c "REVOKE CONNECT ON DATABASE \"$1\" FROM PUBLIC" || { drop_database "$1"; return 1; }
  create_extensions "$1" || { drop_database "$1"; return 1; }
}

# The steps below check every command themselves: they also run while errors no longer end the script.

# prepare_database <dump>: restores into a new database (FRESH_DB) while the present one stays in use; drops it when it fails.
prepare_database() {
  FRESH_DB="${APP}_new_$(date -u +%Y%m%d%H%M%S)"
  create_database "$FRESH_DB" || { FRESH_DB=""; return 1; }
  restore_dump "$FRESH_DB" "$1" || { drop_database "$FRESH_DB"; FRESH_DB=""; return 1; }
}

# swap_database <label>: the new database takes the app's name, the present one becomes <app>_<label>_<time>; both or neither.
swap_database() {
  KEPT_DB="${APP}_$1_$(date -u +%Y%m%d%H%M%S)"
  pg -c "SELECT pg_terminate_backend(pid) FROM pg_stat_activity WHERE datname = '$APP'" >/dev/null || return 1
  pg -c "BEGIN; ALTER DATABASE \"$APP\" RENAME TO \"$KEPT_DB\"; ALTER DATABASE \"$FRESH_DB\" RENAME TO \"$APP\"; COMMIT;" && return 0
  # The answer may be lost after the server committed: what is there decides, and no answer counts as not done.
  database_exists "$KEPT_DB"
}

unswap_database() {
  pg -c "BEGIN; ALTER DATABASE \"$APP\" RENAME TO \"$FRESH_DB\"; ALTER DATABASE \"$KEPT_DB\" RENAME TO \"$APP\"; COMMIT;" && return 0
  database_exists "$FRESH_DB"
}

free_kb() { df -Pk "$1" | awk 'NR==2{print $4}'; }

# Room for the dump, the second database and the encrypted copies, asked before anything is stopped.
# Backup files to be restored are counted too; unpacked and loaded they are several times their size.
require_space() { # [backup file...]
  local database data file backup=0 reserve="${KC_SPACE_RESERVE_KB:-102400}"
  database=$(($(pg -c "SELECT pg_database_size('$APP')") / 1024))
  # du fails on a file the running app deletes meanwhile; its total is still printed.
  data="$(du -sk "$DATA" 2>/dev/null | cut -f1 || true)"
  [[ "$data" =~ ^[0-9]+$ ]] || die "The size of $DATA cannot be read."
  for file in "$@"; do backup=$((backup + $(stat -c %s "$file") / 1024)); done
  (($(free_kb "$BACKUPS") > 3 * database + 2 * data + 2 * backup + reserve)) || die "Not enough free space for $BACKUPS."
  (($(free_kb "$(pg -c 'SHOW data_directory')") > 2 * database + 5 * backup + reserve)) || die "Not enough free space for PostgreSQL."
  (($(free_kb "$(dirname "$DATA")") > 5 * backup + reserve)) || die "Not enough free space beside $DATA."
}

report_leftovers() {
  local kept dumps
  kept="$(pg -c "SELECT string_agg(datname, ' ' ORDER BY datname) FROM pg_database WHERE datname ~ '^${APP}_(failed|before|verify|new)_[0-9]{14}$'")"
  [[ -z "$kept" ]] || note "databases left from earlier runs (delete by hand when not needed): $kept"
  dumps="$(find "$BACKUPS" -maxdepth 1 -type d \( -name '.rollback-*' -o -name '.restore-*' \))"
  [[ -z "$dumps" ]] || note "folders with unencrypted dumps left behind: ${dumps//$'\n'/ }"
}

public_host() { cat "$CONF_DIR/host"; }

# Asks the health route over the socket, as the proxy's user when there is one, so a socket the proxy cannot open fails too.
healthy() {
  local host attempts="${KC_HEALTH_ATTEMPTS:-60}" as=()
  host="$(public_host)"
  if id caddy >/dev/null 2>&1; then as=(runuser -u caddy --); fi
  for _ in $(seq "$attempts"); do
    if "${as[@]}" curl -fs -o /dev/null --max-time 3 --unix-socket "$SOCKET" -H "X-Forwarded-Proto: https" "http://$host$HEALTH_PATH"; then
      return 0
    fi
    sleep 2
  done
  return 1
}

switch_release() {
  ln -sfn "$1" "$CURRENT.next"
  mv -T "$CURRENT.next" "$CURRENT"
}

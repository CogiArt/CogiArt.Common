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
ENV_EXAMPLE="" KEYRING_CERTIFICATE="" RETENTION_DAYS="" PRIVATE_HOSTS="" DB_CONNECTION_LIMIT=""

die() { echo "error: $*" >&2; exit 1; }
note() { echo "note: $*" || true; }
# say: a message on the way back; an output that is gone must not stop it.
say() { echo "$*" >&2 || true; }

# change "<what>": announces a change; false with --check, so the caller skips it.
change() {
  if ((CHECK)); then echo "would: $1"; return 1; fi
  echo "change: $1" || true
}

require_root() { [[ $EUID -eq 0 ]] || die "Run as root."; }

# The file is read, never executed: KEY=value lines with a known key and a value without quotes or shell characters.
load_config() {
  local file="$1" line key value
  [[ -f "$file" ]] || die "No configuration file $file."
  while IFS= read -r line || [[ -n "$line" ]]; do
    line="${line%$'\r'}"
    [[ -z "$line" || "$line" == \#* ]] && continue
    [[ "$line" =~ ^([A-Z_]+)=([A-Za-z0-9\ ._/:=@+*-]*)$ ]] || die "Unreadable line in $file: ${line%%=*}"
    key="${BASH_REMATCH[1]}" value="${BASH_REMATCH[2]}"
    case "$key" in
      APP|EXEC|SERVICE_ARGS|ENTRY|HEALTH_PATH|BODY_LIMIT|MEMORY_MAX|APT_PACKAGES|BLOCKED_PATHS|SAME_SERVER_PATHS|BACKUP_EXCLUDE|ENV_EXAMPLE|KEYRING_CERTIFICATE|RETENTION_DAYS|PRIVATE_HOSTS|DB_CONNECTION_LIMIT)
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
  EXEC="${EXEC//@APP@/$APP}"
  SERVICE_ARGS="${SERVICE_ARGS//@APP@/$APP}"
  BASE="/opt/$APP" RELEASES="/opt/$APP/releases" CURRENT="/opt/$APP/current" DATA="/var/lib/$APP" CONF_DIR="/etc/$APP"
  BACKUPS="/var/backups/kc/$APP" SOCKET="/run/$APP/api.sock" ENV_FILE="/etc/$APP/$APP.env"
  LIB_DIR="/usr/local/lib/kc-server/$APP" PROXY_GROUP="$APP-proxy" UNIT="$APP.service"
}

# setup_sum <app.conf> <folder of the server scripts>: one value over everything a run of setup.sh puts on the server.
setup_sum() {
  cat -- "$1" "$2/lib.sh" "$2/setup.sh" "$2/install-release.sh" "$2/backup.sh" "$2/restore.sh" \
    "$2"/templates/Caddyfile.base "$2"/templates/allowlist.caddy "$2"/templates/site.caddy \
    "$2"/templates/api.service "$2"/templates/backup.service "$2"/templates/backup.timer | sha256sum | cut -d' ' -f1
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
}

# Administration (create, rename, drop, catalogue) as the database superuser, always in the maintenance database.
pg() { (cd / && runuser -u postgres -- env PGOPTIONS='-c search_path=pg_catalog' psql -X -v ON_ERROR_STOP=1 -tAq -d postgres "$@"); }
# Everything that touches data runs as the app's user (peer sign-in over the local socket).
# With an empty environment: nothing of root's shell reaches a process that runs as the app's user.
as_app() { (cd / && runuser -u "$APP" -- env -i PATH=/usr/local/sbin:/usr/local/bin:/usr/sbin:/usr/bin:/sbin:/bin "$@"); }
app_sql() { as_app psql -h /var/run/postgresql -X -v ON_ERROR_STOP=1 -tAq -d "$1" -c "$2"; }
dump_database() { as_app pg_dump -h /var/run/postgresql --format=custom --no-owner --no-privileges --dbname="$APP"; }
restore_dump() { as_app pg_restore -h /var/run/postgresql --no-owner --no-privileges --exit-on-error --dbname="$1" < "$2"; }

database_exists() { [[ "$(pg -c "SELECT 1 FROM pg_database WHERE datname = '$1'")" == 1 ]]; }

drop_database() { pg -c "DROP DATABASE IF EXISTS \"$1\""; }

# A new, empty database of this app that only its own role can connect to.
create_database() {
  pg -c "CREATE DATABASE \"$1\" OWNER \"$APP\" ENCODING 'UTF8' TEMPLATE template0" || return 1
  pg -c "REVOKE CONNECT ON DATABASE \"$1\" FROM PUBLIC" || { drop_database "$1"; return 1; }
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
  pg -c "BEGIN; ALTER DATABASE \"$APP\" RENAME TO \"$KEPT_DB\"; ALTER DATABASE \"$FRESH_DB\" RENAME TO \"$APP\"; COMMIT;"
}

unswap_database() {
  pg -c "BEGIN; ALTER DATABASE \"$APP\" RENAME TO \"$FRESH_DB\"; ALTER DATABASE \"$KEPT_DB\" RENAME TO \"$APP\"; COMMIT;"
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

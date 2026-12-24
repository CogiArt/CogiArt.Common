#!/usr/bin/env bash
# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#
# Shared by the server scripts of deploy/server (README.md): reads an app's configuration file, announces every change before it
# happens (and only announces it with --check), and holds the database and health steps that the install and the restore share.
# Nothing here prints a secret. Sourced, never run.
# The values set here are used by the scripts that source this file.
# shellcheck disable=SC2034

CHECK=0
APP="" EXEC="" SERVICE_ARGS="" ENTRY="" HEALTH_PATH="" BODY_LIMIT="" MEMORY_MAX="" APT_PACKAGES="" BLOCKED_PATHS="" BACKUP_EXCLUDE=""
ENV_EXAMPLE="" KEYRING_CERTIFICATE="" RETENTION_DAYS=""

die() { echo "error: $*" >&2; exit 1; }
note() { echo "note: $*"; }

# change "<what>": announces a change; false with --check, so the caller skips it.
change() {
  if ((CHECK)); then echo "would: $1"; return 1; fi
  echo "change: $1"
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
      APP|EXEC|SERVICE_ARGS|ENTRY|HEALTH_PATH|BODY_LIMIT|MEMORY_MAX|APT_PACKAGES|BLOCKED_PATHS|BACKUP_EXCLUDE|ENV_EXAMPLE|KEYRING_CERTIFICATE|RETENTION_DAYS)
        printf -v "$key" '%s' "$value" ;;
      *) die "Unknown key $key in $file." ;;
    esac
  done < "$file"

  [[ "$APP" =~ ^[a-z][a-z0-9_]{1,30}$ ]] || die "APP must be a short lower-case name."
  case "$APP" in root|postgres|caddy|template0|template1) die "APP must not be $APP." ;; esac
  [[ -n "$EXEC" && -n "$ENTRY" && "$HEALTH_PATH" == /* && -n "$ENV_EXAMPLE" ]] || die "EXEC, ENTRY, HEALTH_PATH and ENV_EXAMPLE are required."
  BODY_LIMIT="${BODY_LIMIT:-16MB}" MEMORY_MAX="${MEMORY_MAX:-1G}" RETENTION_DAYS="${RETENTION_DAYS:-14}"
  [[ "$BODY_LIMIT" =~ ^[0-9]+(KB|MB|GB)$ ]] || die "BODY_LIMIT must look like 16MB."
  [[ "$RETENTION_DAYS" =~ ^[1-9][0-9]*$ ]] || die "RETENTION_DAYS must be a whole number >= 1."

  EXEC="${EXEC//@APP@/$APP}"
  BASE="/opt/$APP" RELEASES="/opt/$APP/releases" CURRENT="/opt/$APP/current" DATA="/var/lib/$APP" CONF_DIR="/etc/$APP"
  BACKUPS="/var/backups/kc/$APP" SOCKET="/run/$APP/api.sock" ENV_FILE="/etc/$APP/$APP.env"
  LIB_DIR="/usr/local/lib/kc-server/$APP" PROXY_GROUP="$APP-proxy" UNIT="$APP.service"
}

stamp() { date -u +%Y%m%dT%H%M%SZ; }

pg() { (cd / && runuser -u postgres -- psql -X -v ON_ERROR_STOP=1 -tAq "$@"); }

database_exists() { [[ "$(pg -c "SELECT 1 FROM pg_database WHERE datname = '$1'")" == 1 ]]; }

# A new, empty database of this app that only its own role can connect to.
create_database() {
  pg -c "CREATE DATABASE \"$1\" OWNER \"$APP\" ENCODING 'UTF8' TEMPLATE template0"
  pg -c "REVOKE CONNECT ON DATABASE \"$1\" FROM PUBLIC"
}

restore_dump() { (cd / && runuser -u postgres -- pg_restore --no-owner --no-privileges --role="$APP" --exit-on-error --dbname="$1") < "$2"; }

# replace_database <dump> <label>: restores into a NEW database and swaps the names; the replaced one is kept as <app>_<label>_<time>.
replace_database() {
  local dump="$1" label="$2" now fresh kept
  now="$(date -u +%Y%m%d%H%M%S)"
  fresh="${APP}_new_$now" kept="${APP}_${label}_$now"
  change "restore into the new database $fresh, keep the present one as $kept" || return 0
  create_database "$fresh"
  restore_dump "$fresh" "$dump"
  pg -c "SELECT pg_terminate_backend(pid) FROM pg_stat_activity WHERE datname = '$APP'" >/dev/null
  pg -c "ALTER DATABASE \"$APP\" RENAME TO \"$kept\""
  pg -c "ALTER DATABASE \"$fresh\" RENAME TO \"$APP\""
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

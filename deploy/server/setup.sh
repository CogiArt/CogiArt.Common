#!/usr/bin/env bash
# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#
# Prepares a Debian/Ubuntu server for one app (README.md). Repeatable: every step looks first and announces what it changes; with
# --check nothing is changed. It adds what belongs to this app (packages, user, groups, folders, database role and database,
# settings, certificate, backup key, units, scripts, its own Caddy site) and never touches another app, another database, Docker,
# a firewall or an existing Caddyfile. It stops before the first change when something of the app's name (user, group, database,
# unit, site, folder, command) exists and was not created by it: /etc/<app>/server.conf is its mark, written first. It never prints a secret and never overwrites a settings file, key or allowlist.
#
# Usage (as root): setup.sh <app.conf> <public-host> [--check]

set -euo pipefail
umask 022

here="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
readonly here
# shellcheck source=lib.sh
source "$here/lib.sh"

config="" host=""
for argument in "$@"; do
  case "$argument" in
    --check) CHECK=1 ;;
    *) if [[ -z "$config" ]]; then config="$argument"; elif [[ -z "$host" ]]; then host="$argument"; else die "Unknown argument $argument."; fi ;;
  esac
done
[[ -n "$config" && -n "$host" ]] || die "Usage: setup.sh <app.conf> <public-host> [--check]"
require_root
load_config "$config"
# The apps' own rule for their public address (KcPublicOriginRule): a name of at least two labels, never below .localhost.
[[ "$host" =~ ^[a-z0-9-]+(\.[a-z0-9-]+)*\.[a-z]{2,}$ && "$host" != *.localhost ]] || die "'$host' is not a public host name."
config_dir="$(cd "$(dirname "$config")" && pwd)"
((CHECK)) || lock_app 0
caddyfile=/etc/caddy/Caddyfile
site="/etc/caddy/sites/$APP.caddy"
allowlist="/etc/caddy/$APP-allowlist.caddy"

render() {
  local blocked="" paths="" path
  for path in $BLOCKED_PATHS; do paths+=" $path $path/*"; done
  [[ -z "$paths" ]] || blocked="\t@blocked path$paths\n\thandle @blocked {\n\t\trespond 403\n\t}"
  # SAME_SERVER_PATHS answer programs of this server only: everybody else gets 403, also from an allowed address, and this server
  # itself needs no place in the allowlist for them. remote_ip is the address of the connection.
  local same=""
  paths=""
  for path in $SAME_SERVER_PATHS; do paths+=" $path $path/*"; done
  if [[ -n "$paths" ]]; then
    blocked+="${blocked:+\n}$(closed_to_others "$SAME_SERVER_PATHS")"
    same="\t@same_server {\n\t\tpath$paths\n\t\tremote_ip 127.0.0.0/8 ::1\n\t}\n\thandle @same_server {\n\t\timport ${APP}_upstream\n\t}\n"
  fi
  # What the site of the window lets through goes to the window's socket (frame.sh). Paths closed above stay closed there.
  [[ -z "$FRAME_SETTINGS" ]] || blocked+="${blocked:+\n}\t@window vars kc_window yes\n\thandle @window {\n\t\treverse_proxy unix//run/$APP/frame.sock {\n\t\t\theader_up X-Forwarded-For {remote_host}\n\t\t\theader_up -Forwarded\n\t\t}\n\t}"
  # The daily look may wait 600 seconds twice for each app, beside its commands.
  local private="" entry limit=600
  for entry in $CONNECTS_TO; do limit=$((limit + 2000)); done
  [[ "$PRIVATE_HOSTS" != yes ]] || private="BindReadOnlyPaths=$CONF_DIR/hosts:/etc/hosts"
  sed -e "s|@HOSTS@|$private|" -e "s|@BLOCKED@|$blocked|" -e "s|@SAME_SERVER@|$same|" -e "s|@EXEC@|$EXEC|g" -e "s|@SERVICE_ARGS@|${SERVICE_ARGS:+ $SERVICE_ARGS}|g" -e "s|@APP@|$APP|g" -e "s|@HOST@|$host|g" \
    -e "s|@BODY_LIMIT@|$BODY_LIMIT|g" -e "s|@MEMORY_MAX@|$MEMORY_MAX|g" -e "s|@CONNECTIONS_LIMIT@|$limit|g" "$1"
}

folder() {
  if [[ -d "$1" && "$(stat -c '%U:%G %a' "$1")" == "$2:$3 $4" ]]; then return 0; fi
  change "folder $1 ($2:$3 $4)" || return 0
  install -d -o "$2" -g "$3" -m "$4" "$1"
}

[[ -f "$config_dir/$ENV_EXAMPLE" ]] || die "The settings example $config_dir/$ENV_EXAMPLE is missing."

refuse() { die "$1 exists and was not created by these scripts; nothing was changed. Choose another APP or remove it by hand."; }

refuse_foreign() {
  local thing command unit
  for thing in "$CONF_DIR" "$BASE" "$DATA" "$site" "$allowlist"; do [[ ! -e "$thing" ]] || refuse "$thing"; done
  for command in install-release backup restore owner connect speech frame; do
    [[ ! -e "/usr/local/sbin/$APP-$command" ]] || refuse "/usr/local/sbin/$APP-$command"
  done
  ! id "$APP" >/dev/null 2>&1 || refuse "the user $APP"
  for thing in "$APP" "$PROXY_GROUP"; do ! getent group "$thing" >/dev/null || refuse "the group $thing"; done
  for unit in "$UNIT" "$APP-backup.service" "$APP-backup.timer" "$APP-connections.service" "$APP-connections.timer"; do
    ! systemctl cat "$unit" >/dev/null 2>&1 || refuse "the unit $unit"
  done
  if command -v pg_lsclusters >/dev/null && [[ -n "$(pg_lsclusters -h)" ]]; then
    pg -c 'SELECT 1' >/dev/null 2>&1 || die "Start PostgreSQL first: its databases and roles must be looked at before anything changes."
    ! database_exists "$APP" || refuse "the database $APP"
    [[ "$(pg -c "SELECT 1 FROM pg_roles WHERE rolname = '$APP'")" != 1 ]] || refuse "the database role $APP"
  fi
}

is_set_up || refuse_foreign
# The unit's own hosts file only counts when files are asked before every other source.
[[ "$PRIVATE_HOSTS" != yes ]] || grep -Eq '^hosts:[[:space:]]+files([[:space:]]|$)' /etc/nsswitch.conf \
  || die "PRIVATE_HOSTS needs a line 'hosts: files ...' in /etc/nsswitch.conf."
install_scripts() {
  local script
  for script in lib.sh install-release.sh backup.sh restore.sh connect.sh connections.sh way-back.sh join-house.sh move-sign-in.sh run-command.sh owner-command.sh speech.sh frame.sh; do
    install_text "$LIB_DIR/$script" 0755 "$(cat "$here/$script")"
  done
}
old_partners="" old_speech=""
if is_set_up; then
  # First the scripts: the ones as before may not know a new key of app.conf, and a timer may run them at any moment.
  install_scripts
  old_partners="$(conf_value "$CONF_DIR/server.conf" CONNECTS_TO)"
  old_speech="$(conf_value "$CONF_DIR/server.conf" SPEECH_APP)"
fi
install_text "$CONF_DIR/server.conf" 0644 "$(cat "$config")"
for entry in $old_partners; do
  [[ " $CONNECTS_TO " != *" ${entry%%=*}="* ]] || continue
  note "CONNECTS_TO names ${entry%%=*} no longer: a connection that exists goes on until its secret ends. To end it now: ${entry%%=*}-owner --app-token deny $APP; $APP-owner --app-connection separate ${entry%%=*}"
done

[[ -z "$old_speech" || "$old_speech" == "$SPEECH_APP" ]] \
  || note "SPEECH_APP names $old_speech no longer: if $APP uses its speech service, that goes on. To end it, name $old_speech again, run setup and $APP-speech --remove."

echo "== Packages"
missing=()
command -v curl >/dev/null || missing+=(curl)
command -v openssl >/dev/null || missing+=(openssl)
command -v age >/dev/null || missing+=(age)
command -v pg_lsclusters >/dev/null || missing+=(postgresql)
command -v caddy >/dev/null || missing+=(caddy)
command -v setfacl >/dev/null || missing+=(acl)
if [[ "$EXEC" == */dotnet\ * ]] && ! dotnet --list-runtimes 2>/dev/null | grep '^Microsoft.AspNetCore.App 10\.' >/dev/null; then
  missing+=(aspnetcore-runtime-10.0)
fi
for package in $APT_PACKAGES; do
  dpkg-query -W -f='${Status}' "$package" 2>/dev/null | grep 'ok installed' >/dev/null || missing+=("$package")
done

# Written before the proxy is installed, so the package keeps it; an existing Caddyfile is never changed.
if [[ ! -e "$caddyfile" ]] && change "write the base $caddyfile (it imports /etc/caddy/sites/*.caddy)"; then
  install -d -m 0755 /etc/caddy /etc/caddy/sites
  install -m 0644 "$here/templates/Caddyfile.base" "$caddyfile"
fi

if ((${#missing[@]})) && change "install packages: ${missing[*]}"; then
  apt-get update -qq
  for package in "${missing[@]}"; do
    # apt reads a trailing + as "install": only a package of exactly that name may carry one.
    [[ "$package" != *+ ]] || apt-cache pkgnames | grep -Fx -- "$package" >/dev/null || die "APT_PACKAGES: no package '$package'."
  done
  DEBIAN_FRONTEND=noninteractive NEEDRESTART_MODE=l apt-get install -y -qq --no-install-recommends --no-remove \
    -o Dpkg::Options::=--force-confold -- "${missing[@]}" >/dev/null
fi
# The unit of every app gives this user the way to its socket; without it no app would start.
((CHECK)) || id caddy >/dev/null 2>&1 || die "There is no user caddy. Install Caddy from a package that creates it, then run setup again."

echo "== Users and folders"
if ! id "$APP" >/dev/null 2>&1 && change "system user $APP"; then
  useradd --system --user-group --home-dir "$DATA" --shell /usr/sbin/nologin "$APP"
fi
if ! getent group "$PROXY_GROUP" >/dev/null && change "system group $PROXY_GROUP"; then
  groupadd --system "$PROXY_GROUP"
fi
folder "$BASE" root root 755
folder "$RELEASES" root root 755
folder "$CONF_DIR" root root 755
folder "$BACKUPS" root root 700
folder "$DATA" "$APP" "$APP" 700

# The extensions of DB_EXTENSIONS in the database that exists: create what is missing, bring an older one to the installed version.
set_up_extensions() {
  local extension present update
  for extension in $KNOWN_EXTENSIONS; do
    present="$(extension_sql "$APP" "SELECT extversion FROM pg_extension WHERE extname = '$extension'")"
    if [[ " $DB_EXTENSIONS " != *" $extension "* ]]; then
      [[ -z "$present" ]] || note "the database $APP has the extension $extension, but DB_EXTENSIONS does not name it: its backups fail until it does."
      continue
    fi
    if [[ -z "$present" ]]; then
      change "extension $extension in the database $APP" || continue
      create_extensions "$APP" || die "The extension $extension was not created."
      ! systemctl is-active --quiet "$UNIT" || note "$UNIT may see the extension $extension only after: systemctl restart $UNIT"
      continue
    fi
    update="$(extension_sql "$APP" "SELECT a.default_version FROM pg_available_extensions a JOIN pg_extension_update_paths(a.name) p
      ON p.source = '$present' AND p.target = a.default_version AND p.path IS NOT NULL WHERE a.name = '$extension' AND a.default_version <> '$present'")"
    if [[ -n "$update" ]] && change "extension $extension in the database $APP from $present to $update"; then
      extension_sql "$APP" "ALTER EXTENSION \"$extension\" UPDATE"
    fi
  done
}

echo "== PostgreSQL"
if command -v pg_lsclusters >/dev/null; then
  if ! pg -c 'SELECT 1' >/dev/null 2>&1 && change "start and enable postgresql"; then
    systemctl enable --now postgresql >/dev/null 2>&1
    for _ in $(seq 30); do pg -c 'SELECT 1' >/dev/null 2>&1 && break; sleep 1; done
  fi
  if pg -c 'SELECT 1' >/dev/null 2>&1; then
    if [[ "$(pg -c "SELECT 1 FROM pg_roles WHERE rolname = '$APP'")" != 1 ]] && change "database role $APP (peer sign-in, no password)"; then
      pg -c "CREATE ROLE \"$APP\" LOGIN NOSUPERUSER NOCREATEDB NOCREATEROLE"
    fi
    if ! database_exists "$APP"; then
      if change "database $APP${DB_EXTENSIONS:+ with the extension $DB_EXTENSIONS}, connect only for its own role"; then create_database "$APP"; fi
    elif [[ "$(pg -c "SELECT has_database_privilege('public', '$APP', 'CONNECT')")" == t ]] \
      && change "take the CONNECT right of everybody away from the database $APP"; then
      pg -c "REVOKE CONNECT ON DATABASE \"$APP\" FROM PUBLIC"
    fi
    ! database_exists "$APP" || set_up_extensions
    if [[ "$(pg -c "SELECT 1 FROM pg_roles WHERE rolname = '$APP'")" == 1 ]]; then
      [[ "$(pg -c "SELECT rolsuper OR rolcreatedb OR rolcreaterole FROM pg_roles WHERE rolname = '$APP'")" == f ]] \
        || note "the role $APP has more rights than it needs (not changed)."
      others="$(pg -c "SELECT string_agg(datname, ' ') FROM pg_database WHERE datallowconn AND datname <> '$APP' AND has_database_privilege('$APP', datname, 'CONNECT')")"
      [[ -z "$others" ]] || note "the role $APP can also connect to: $others (rights of other databases are not changed)."
    fi
    if [[ -n "$DB_CONNECTION_LIMIT" && "$(pg -c "SELECT rolconnlimit FROM pg_roles WHERE rolname = '$APP'")" != "$DB_CONNECTION_LIMIT" ]] \
      && change "at most $DB_CONNECTION_LIMIT connections for the database role $APP"; then
      pg -c "ALTER ROLE \"$APP\" CONNECTION LIMIT $DB_CONNECTION_LIMIT"
    fi
    [[ -z "$(pg -c 'SHOW listen_addresses')" ]] || note "PostgreSQL also listens on TCP (not changed)."
  fi
else
  echo "would: database role and database $APP${DB_EXTENSIONS:+ with the extension $DB_EXTENSIONS}"
fi

echo "== Settings, certificate, backup key"
if [[ ! -f "$ENV_FILE" ]] && change "write $ENV_FILE from $ENV_EXAMPLE (check it before the first release)"; then
  # Written beside and renamed, so a half written settings file never counts as the settings.
  ( umask 077; sed -e "s|<public-host>|$host|g" "$config_dir/$ENV_EXAMPLE" > "$ENV_FILE.new" )
  chown "root:$APP" "$ENV_FILE.new"
  chmod 0640 "$ENV_FILE.new"
  mv -f "$ENV_FILE.new" "$ENV_FILE"
fi
certificate="$CONF_DIR/keyring-certificate.pfx"
if [[ "$KEYRING_CERTIFICATE" == yes && ! -e "$certificate" ]] && change "create the key ring certificate $certificate"; then
  ! grep -q '^Security__KeyRingCertificatePassword=' "$ENV_FILE" || die "$ENV_FILE names a certificate password already."
  work="$(mktemp -d)"; trap 'rm -rf "$work"' EXIT
  password="$(openssl rand -hex 32)"
  openssl req -x509 -newkey rsa:4096 -sha256 -nodes -days 7300 -subj "/CN=$APP key ring" \
    -keyout "$work/key.pem" -out "$work/cert.pem" 2>/dev/null
  PASSWORD="$password" openssl pkcs12 -export -inkey "$work/key.pem" -in "$work/cert.pem" -out "$work/keyring.pfx" \
    -passout env:PASSWORD -certpbe AES-256-CBC -keypbe AES-256-CBC -macalg sha256
  install -o root -g "$APP" -m 0640 "$work/keyring.pfx" "$certificate"
  printf '\nSecurity__KeyRingCertificatePath=%s\nSecurity__KeyRingCertificatePassword=%s\n' "$certificate" "$password" >> "$ENV_FILE"
  unset password
  note "keep a copy of $certificate and its password (in $ENV_FILE) outside this server."
fi
if [[ ! -s "$CONF_DIR/backup-recipient.txt" ]] && change "create the backup key pair"; then
  identity="/root/$APP-backup-identity.txt"
  [[ ! -e "$identity" ]] || die "$identity exists already; move it away first."
  ( umask 077; age-keygen -o "$identity" 2>/dev/null )
  age-keygen -y "$identity" > "$CONF_DIR/backup-recipient.txt"
  chmod 0644 "$CONF_DIR/backup-recipient.txt"
  note "move the private backup key $identity into your password manager, then remove it: shred -u $identity"
fi
if [[ -n "$DB_CONNECTION_LIMIT" && -f "$ENV_FILE" ]] && ! grep -qi '^ConnectionStrings__.*Maximum Pool Size=' "$ENV_FILE"; then
  note "DB_CONNECTION_LIMIT is $DB_CONNECTION_LIMIT, but $ENV_FILE sets no 'Maximum Pool Size' in the connection string: under load the app meets refused connections. Keep the pool below the limit; backups use the same role."
fi
old_host="$(cat "$CONF_DIR/host" 2>/dev/null || true)"
install_text "$CONF_DIR/host" 0644 "$host"
[[ -z "$old_host" || "$old_host" == "$host" ]] \
  || note "the host name was $old_host: $ENV_FILE may still name it; change it there and restart $UNIT."

if [[ "$PRIVATE_HOSTS" == yes ]]; then
  names="$CONF_DIR/same-server-names"
  if [[ ! -f "$names" ]] && change "write the empty list $names"; then
    printf '# Public names of apps on this server that %s calls, one per line. Run setup again after a change.\n' "$APP" > "$names"
  fi
  if [[ -n "$HOUSE_APP" ]]; then
    house_host="$(cat "/etc/$HOUSE_APP/host" 2>/dev/null || true)"
    if [[ -z "$house_host" ]]; then
      note "$HOUSE_APP, the house of $APP, is not set up yet: set it up, then run setup again, or the pairing is refused"
    else
      earlier_house="$(cat "$CONF_DIR/house-host" 2>/dev/null || true)"
      if [[ -n "$earlier_house" && "$earlier_house" != "$house_host" ]] && grep -qxF "$earlier_house" "$names" 2>/dev/null \
        && change "replace the house's earlier name $earlier_house in $names"; then
        sed -i "/^${earlier_house//./\\.}\$/d" "$names"
        note "the house was $earlier_house and is $house_host now: the earlier name left $names; pair $APP anew"
      fi
      install_text "$CONF_DIR/house-host" 0644 "$house_host"
      if ! grep -qxF "$house_host" "$names" 2>/dev/null && change "add the house $house_host to $names"; then
        [[ -z "$(tail -c1 "$names")" ]] || echo >> "$names"
        printf '%s\n' "$house_host" >> "$names"
      fi
      covered=0
      for path in $(conf_value "/etc/$HOUSE_APP/server.conf" SAME_SERVER_PATHS); do
        [[ "/api/app-link/exchange" != "$path" && "/api/app-link/exchange" != "$path"/* ]] || covered=1
      done
      ((covered)) || note "SAME_SERVER_PATHS of $HOUSE_APP does not let this server reach its link routes (README.md, Pairing)"
    fi
  fi
  hosts_before="$(cat "$CONF_DIR/hosts" 2>/dev/null || true)"
  write_private_hosts
  if [[ -n "$hosts_before" && "$hosts_before" != "$(cat "$CONF_DIR/hosts")" ]] && systemctl is-active --quiet "$UNIT"; then
    note "$CONF_DIR/hosts changed and $UNIT still sees the old one: systemctl restart $UNIT"
  fi
fi
[[ ! -e "$PENDING_MARK" ]] \
  || note "NOT ENDED since a restore:$(cat "$PENDING_MARK") ($PENDING_MARK). A release with the commands ends it by itself."

echo "== Scripts and units"
install_scripts
for command in install-release backup restore way-back; do
  install_text "/usr/local/sbin/$APP-$command" 0755 "#!/bin/sh
exec bash $LIB_DIR/$command.sh $CONF_DIR/server.conf \"\$@\""
done
if [[ -n "$HOUSE_APP" && -n "$HOUSE_SIGN_IN_SETTING" ]]; then
  install_text "/usr/local/sbin/$APP-join-house" 0755 "#!/bin/sh
exec bash $LIB_DIR/join-house.sh $CONF_DIR/server.conf \"\$@\""
fi
if [[ -n "$HOUSE_APP" ]]; then
  install_text "/usr/local/sbin/$APP-move-sign-in" 0755 "#!/bin/sh
exec bash $LIB_DIR/move-sign-in.sh $CONF_DIR/server.conf \"\$@\""
fi
if [[ -n "$SPEECH_APP" ]]; then
  install_text "/usr/local/sbin/$APP-speech" 0755 "#!/bin/sh
exec bash $LIB_DIR/speech.sh $CONF_DIR/server.conf \"\$@\""
fi
if [[ -n "$FRAME_SETTINGS" ]]; then
  install_text "/usr/local/sbin/$APP-frame" 0755 "#!/bin/sh
exec bash $LIB_DIR/frame.sh $CONF_DIR/server.conf \"\$@\""
fi
owner_hosts=""
[[ "$PRIVATE_HOSTS" != yes ]] || owner_hosts="-p BindReadOnlyPaths=$CONF_DIR/hosts:/etc/hosts"
install_text "/usr/local/sbin/$APP-owner" 0755 "#!/bin/sh
# The app's own command line with the settings and the user of its service.
# Only warnings of the app's log beside the answer of the command. A command that does not end is stopped after KC_COMMAND_SECONDS: an
# app version that does not know the command may start as a service instead. So only commands its release has are handed on.
bash $LIB_DIR/owner-command.sh $APP \"\$@\" < /dev/null || exit
exec systemd-run --wait --pipe --collect -q --unit=\"kc-command-$APP-\$\$\" -p User=$APP -p Group=$PROXY_GROUP -p SupplementaryGroups=$APP \\
  -p Type=oneshot -p TimeoutStartSec=\"\${KC_COMMAND_SECONDS:-900}\" -p TimeoutStopSec=10 \\
  -p Environment=Logging__LogLevel__Default=Warning $owner_hosts \\
  -p EnvironmentFile=$ENV_FILE -p WorkingDirectory=$CURRENT/api /bin/bash $LIB_DIR/run-command.sh $EXEC \"\$@\""
unit_before="$(cat "/etc/systemd/system/$UNIT" 2>/dev/null || true)"
install_text "/etc/systemd/system/$UNIT" 0644 "$(render "$here/templates/api.service")"
install_text "/etc/systemd/system/$APP-backup.service" 0644 "$(render "$here/templates/backup.service")"
install_text "/etc/systemd/system/$APP-backup.timer" 0644 "$(render "$here/templates/backup.timer")"
if [[ -n "$CONNECTS_TO" ]]; then
  install_text "/usr/local/sbin/$APP-connect" 0755 "#!/bin/sh
exec bash $LIB_DIR/connect.sh $CONF_DIR/server.conf \"\$@\""
  install_text "/etc/systemd/system/$APP-connections.service" 0644 "$(render "$here/templates/connections.service")"
  install_text "/etc/systemd/system/$APP-connections.timer" 0644 "$(render "$here/templates/connections.timer")"
fi
if ((!CHECK)); then
  systemctl daemon-reload
fi
if ! systemctl is-enabled --quiet "$UNIT" 2>/dev/null && change "enable $UNIT (started by the first release)"; then
  systemctl enable "$UNIT" >/dev/null 2>&1
fi
if ! systemctl is-active --quiet "$APP-backup.timer" && change "enable the nightly backup timer"; then
  systemctl enable --now "$APP-backup.timer" >/dev/null 2>&1
fi
if [[ -n "$CONNECTS_TO" ]] && ! systemctl is-active --quiet "$APP-connections.timer" && change "enable the daily connections timer"; then
  systemctl enable --now "$APP-connections.timer" >/dev/null 2>&1
fi

if [[ -n "$unit_before" && "$unit_before" != "$(cat "/etc/systemd/system/$UNIT")" ]] && systemctl is-active --quiet "$UNIT"; then
  note "$UNIT changed and still runs as before: systemctl restart $UNIT"
fi

echo "== Caddy"
if [[ ! -f "$allowlist" ]] && change "write the empty allowlist $allowlist (every client gets 403)"; then
  install -d -m 0755 /etc/caddy
  render "$here/templates/allowlist.caddy" > "$allowlist"
  chmod 0644 "$allowlist"
fi
if [[ -f "$allowlist" ]] && grep -v '^[[:space:]]*#' "$allowlist" | grep -w client_ip >/dev/null; then
  die "$allowlist uses client_ip, which believes forwarded headers; use remote_ip."
fi
previous_site="$(cat "$site" 2>/dev/null || true)"
install_text "$site" 0644 "$(render "$here/templates/site.caddy")"
if [[ -f "$caddyfile" ]] && ! grep -E '^[[:space:]]*import[[:space:]]+(/etc/caddy/)?sites/\*(\.caddy)?[[:space:]]*$' "$caddyfile" >/dev/null; then
  note "$caddyfile does not import the sites folder (not changed). Add this line to serve $APP: import /etc/caddy/sites/*.caddy"
fi
if ((!CHECK)) && command -v caddy >/dev/null; then
  # The site goes back to what Caddy runs, so that a later restart does not load what was refused.
  restore_site() {
    if [[ -n "$previous_site" ]]; then printf '%s\n' "$previous_site" > "$site"; else rm -f "$site"; fi
  }
  # not_taken <what happened>: puts the site file back and says who listens on the web ports.
  not_taken() {
    restore_site
    say "Who listens on the web ports:"
    ss -ltnp '( sport = :80 or sport = :443 )' >&2 || true
    die "$1; the site file is as before. See journalctl -u caddy, then run setup again."
  }
  if ! caddy validate --config "$caddyfile" --adapter caddyfile >/dev/null 2>&1; then
    restore_site
    die "Caddy refuses the configuration with the new site; the site is as before and Caddy was not reloaded."
  fi
  # What Caddy last took over is recorded, so a reload that failed is made up by the next run.
  loaded="$CONF_DIR/caddy-site.sha256"
  site_sum="$(sha256sum "$site" | cut -d' ' -f1)"
  # Never a restart: it would interrupt every site of this server.
  if ! systemctl is-active --quiet caddy; then
    if change "start and enable caddy"; then
      systemctl enable --now caddy >/dev/null 2>&1 || not_taken "Caddy did not start: none of its sites is served"
      printf '%s\n' "$site_sum" > "$loaded"
    fi
  elif [[ "$(cat "$loaded" 2>/dev/null || true)" != "$site_sum" ]] && change "reload caddy (configuration validated)"; then
    # Caddy that was started a moment ago may not take a reload yet.
    reloaded=0
    for _ in 1 2 3 4 5; do
      if systemctl reload caddy; then reloaded=1; break; fi
      sleep 2
    done
    ((reloaded)) || not_taken "Caddy did not take the new configuration and runs as before"
    printf '%s\n' "$site_sum" > "$loaded"
  fi
fi

echo "Done. Next: $APP-install-release <archive.tar.gz> <sha256 from the build run>"
for entry in $CONNECTS_TO; do
  echo "To connect $APP with ${entry%%=*}, once both have a release: $APP-connect ${entry%%=*}"
done

[[ -z "$HOUSE_APP" || -z "$HOUSE_SIGN_IN_SETTING" ]] \
  || echo "To sign in to $APP at $HOUSE_APP, once both have a release: $APP-join-house"

[[ -z "$SPEECH_APP" ]] || echo "To use the speech service of $SPEECH_APP, once both have a release: $APP-speech"

# What install-release compares a new release with.
install_text "$CONF_DIR/setup.sum" 0644 "$(setup_sum "$config" "$here")"

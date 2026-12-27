#!/usr/bin/env bash
# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#
# Dry run of the server scripts on a throwaway Ubuntu machine (CI): two stand-in apps side by side; check mode, setup twice,
# install, the proxy rules, separation, upgrade, a broken release with rollback, backup, retention, restore and the connection of one
# app to the other and the move of an app's
# sign-in to its house, and the client keys of a speech service (a stand-in, speech.py). It creates users,
# databases and services and removes nothing: never run it on a real server.
#
# Usage (as root): run.sh

set -euo pipefail

[[ $EUID -eq 0 && "${CI:-}" == true ]] || { echo "Only as root on a CI machine (CI=true)." >&2; exit 1; }
here="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
readonly here
readonly scripts="$here/.."
out="$(mktemp -d)"
readonly out
export KC_HEALTH_ATTEMPTS=10

step() { echo; echo "######## $*"; }
fail() { echo "FAILED: $*" >&2; journalctl -u kcalpha -u caddy --no-pager | tail -60 >&2; exit 1; }
sql() { (cd / && runuser -u postgres -- psql -X -v ON_ERROR_STOP=1 -tAq -d "$1" -c "$2"); }
web() { curl -sk --max-time 10 --resolve "$1.local:443:127.0.0.1" -o "$out/body" -w '%{http_code}' "${@:3}" "https://$1.local$2"; }
expect() { [[ "$1" == "$2" ]] || fail "$3: expected '$2', got '$1'"; }
# The dump a backup names in its output. Never "the newest one there": another backup may lie beside it.
written() { sed -n 's/^Backup written: \(.*\.dump\.age\) and .*/\1/p' "$1"; }
# The timers of an app stay on, as setup looks for that, but do not come due during this run, whatever the time of day. Every run of
# setup would start a stopped timer again.
timers_rest() { # <app>
  local timer
  for timer in "$1-backup.timer" "$1-connections.timer"; do
    [[ -e "/etc/systemd/system/$timer" ]] || continue
    mkdir -p "/etc/systemd/system/$timer.d"
    printf '[Timer]\nOnCalendar=\nOnCalendar=2099-01-01\n' > "/etc/systemd/system/$timer.d/rest.conf"
    systemctl daemon-reload
    systemctl restart "$timer"
    [[ "$(systemctl show -p NextElapseUSecRealtime --value "$timer")" == *2099-01-01* ]] || fail "$timer comes due during this run"
  done
}

release() { # <app> <version> <migration> [BROKEN] ; RELEASE_TIME sets the time the archive carries
  local folder="$out/releases/$1-$2"
  mkdir -p "$folder/api"
  cp "$here/app.py" "$folder/api/"
  printf '%s\n' "$3" > "$folder/api/migrate.sql"
  # The release itself says which of root's commands it has.
  mkdir -p "$folder/deploy"
  printf 'RELEASE_COMMANDS=%s\n' "${RELEASE_WORDS:-pairing connections key-ring-check way-back emergency-link owner-handover owner-mark}" > "$folder/deploy/app.conf"
  [[ -z "${4:-}" ]] || touch "$folder/api/BROKEN"
  [[ -z "${RELEASE_TIME:-}" ]] || touch -d "$RELEASE_TIME" "$folder"
  tar -C "$out/releases" -czf "$out/$1-$2.tar.gz" "$1-$2"
  sha256sum "$out/$1-$2.tar.gz" | cut -d' ' -f1 > "$out/$1-$2.sum"
}

v1="CREATE TABLE IF NOT EXISTS note(text text);"
v2="$v1 CREATE TABLE IF NOT EXISTS tag(name text);"
for app in kcalpha kcbeta; do release "$app" v1 "$v1"; done
release kcalpha v2 "$v2"
release kcalpha v3 "$v2 DELETE FROM note; CREATE TABLE broken(x int);" BROKEN
release kcalpha v4 "$v2"
release kcalpha v5 "$v2"
RELEASE_TIME=2001-01-01 release kcalpha v6 "$v2"
release kcbeta v2 "$v2"
release kcbeta v0 "$v1" BROKEN
release kcalpha v7 "$v2"
release kcalpha v11 "$v2"
release kcalpha v12 "$v2"
for version in v8 v9 v10 v13; do release kcalpha "$version" "$v2" BROKEN; done

# ship <app> <version> [more]: installs with the checksum as the build run would report it.
ship() { "$1-install-release" "$out/$1-$2.tar.gz" "$(cat "$out/$1-$2.sum")" "${@:3}"; }
# Some runners have an egress proxy of their own on 127.0.0.2:443; the dry run's Caddy then takes its own addresses only.
# One of them is the runner's own, for the requests from an address that is not loopback.
own="$(ip -4 -o addr show scope global | awk 'NR == 1 { sub("/.*", "", $4); print $4 }')"
if [[ -n "$(ss -Hltn src 127.0.0.2:443)" ]]; then
  mkdir -p /etc/caddy/sites
  sed 's|^{$|{\n\tdefault_bind 127.0.0.1 [::1] '"$own"'|' "$scripts/templates/Caddyfile.base" > /etc/caddy/Caddyfile
fi
# The runner's PostgreSQL is installed but stopped; setup asks for it to run before it looks for foreign databases.
systemctl start postgresql

step "check mode changes nothing"
bash "$scripts/setup.sh" "$here/kcalpha.conf" kcalpha.local --check | tee "$out/check.log"
grep -q '^would: ' "$out/check.log" || fail "check mode announced nothing"
! grep -q '^change: ' "$out/check.log" || fail "check mode changed something"
! id kcalpha >/dev/null 2>&1 || fail "check mode created the user"
[[ ! -e /etc/kcalpha && ! -e /opt/kcalpha && ! -e /etc/caddy/sites/kcalpha.caddy ]] || fail "check mode created files"

step "setup, and again"
bash "$scripts/setup.sh" "$here/kcalpha.conf" kcalpha.local 2>&1 | tee "$out/setup.log" || fail "setup"
timers_rest kcalpha
bash "$scripts/setup.sh" "$here/kcalpha.conf" kcalpha.local 2>&1 | tee "$out/again.log"
! grep -q '^change: ' "$out/again.log" || fail "the second setup changed something"
password="$(sed -n 's/^Security__KeyRingCertificatePassword=//p' /etc/kcalpha/kcalpha.env)"
[[ -n "$password" ]] || fail "no certificate password"
! grep -qF "$password" "$out"/*.log || fail "a password was printed"
! grep -q 'AGE-SECRET-KEY' "$out"/*.log || fail "a private key was printed"

step "first release"
# A first installation has no key yet.
printf 'Test__Ring=empty\n' >> /etc/kcalpha/kcalpha.env
ship kcalpha v1
sed -i '/^Test__Ring=/d' /etc/kcalpha/kcalpha.env
expect "$(stat -c '%U %a' /opt/kcalpha/current/api/app.py | cut -d' ' -f1)" root "owner of the release"
expect "$(stat -c '%a %G' /run/kcalpha/api.sock)" "660 kcalpha-proxy" "socket"
sql kcalpha "INSERT INTO note VALUES ('alpha data')"

step "proxy: closed, then open for one address"
allow() {
  printf '@%s_owner remote_ip 127.0.0.1/32\nhandle @%s_owner {\n\timport %s_upstream\n}\n' "$1" "$1" "$1" > "/etc/caddy/$1-allowlist.caddy"
  caddy validate --config /etc/caddy/Caddyfile --adapter caddyfile >/dev/null && systemctl reload caddy
}
sleep 3
expect "$(web kcalpha /health)" 403 "empty allowlist"
allow kcalpha
expect "$(web kcalpha /health -H 'Authorization: Bearer MARKER-AUTH-93c1' -H 'Cookie: s=MARKER-COOKIE-93c1')" 200 "allowed address"
expect "$(cat "$out/body")" Healthy "health body"
expect "$(web kcalpha /headers -D "$out/headers" -H 'X-Forwarded-For: 198.51.100.7' -H 'Forwarded: for=198.51.100.7')" 200 "forwarded headers"
expect "$(cat "$out/body")" "127.0.0.1|None" "the forwarded address the app sees"
! grep -qi '^server:' "$out/headers" || fail "the Server header reached the client"
expect "$(web kcalpha /mcp)" 403 "blocked path"
expect "$(web kcalpha /MCP/x)" 403 "blocked path in capitals"

step "the app never reads another path than the proxy"
refused() { # <what> <path> [curl arguments]
  local code
  code="$(web kcalpha "$2" --path-as-is "${@:3}")"
  [[ "$code" == 403 || "$code" == 404 ]] || fail "$1: status $code, body $(head -c 200 "$out/body")"
}
for path in /a/../mcp '/a%2Fb/../mcp' '/x/%2e%2e/mcp' '/a%2F..%2Fmcp' //mcp /./health; do refused "$path" "$path"; done
# The guard reads the path decoded once, so dots encoded twice are refused as well; a backslash is no separator on Linux; ";x" is part of the name.
refused "dot segments behind an encoded slash, encoded twice" '/a%252Fb/../mcp'
refused "dot segments encoded twice" '/%252e%252e/mcp'
for path in '/a%5C..%5Cmcp' '/mcp;x'; do
  expect "$(web kcalpha "$path" --path-as-is)" 200 "$path"
  expect "$(cat "$out/body")" "reached $path" "$path reaches the app as sent"
done
# Caddy writes a bare backslash as %5C when it forwards it: still no separator.
expect "$(web kcalpha '/a\..\mcp' --path-as-is)" 200 "a bare backslash"
expect "$(cat "$out/body")" 'reached /a%5C..%5Cmcp' "a bare backslash reaches the app encoded"
! runuser -u caddy -- ls /run/kcalpha >/dev/null 2>&1 || fail "the proxy's user lists the socket folder"
refused "an absolute request target" /health --request-target "https://kcalpha.local/mcp"
expect "$(web kcalpha '/a%2Fb/..name' --path-as-is)" 200 "a path with dots inside a name"
head -c 2000000 /dev/zero > "$out/big"
expect "$(web kcalpha /upload --data-binary "@$out/big")" 413 "body limit"
sleep 2
journalctl -u caddy --no-pager > "$out/caddy.log"
grep -q 'kcalpha.local' "$out/caddy.log" || fail "nothing was logged"
! grep -q 'MARKER-' "$out/caddy.log" || fail "a sign-in header or cookie reached the log"

step "a second app joins while the first is served: reload only, the first stays reachable"
caddy_pid="$(systemctl show -p MainPID --value caddy)"
: > "$out/alive"
( while [[ ! -e "$out/stop" ]]; do web_status="$(curl -sk --max-time 10 --resolve kcalpha.local:443:127.0.0.1 -o /dev/null -w '%{http_code}' https://kcalpha.local/health || true)"; echo "$web_status" >> "$out/alive"; sleep 0.1; done ) &
watcher=$!
caddyfile_before="$(sha256sum /etc/caddy/Caddyfile)"
alpha_site="$(sha256sum /etc/caddy/sites/kcalpha.caddy)"
bash "$scripts/setup.sh" "$here/kcbeta.conf" kcbeta.local 2>&1 | tee "$out/setup-beta.log"
timers_rest kcbeta
expect "$(sha256sum /etc/caddy/Caddyfile)" "$caddyfile_before" "the second app changed the Caddyfile"
expect "$(sha256sum /etc/caddy/sites/kcalpha.caddy)" "$alpha_site" "the second app changed the first one's site"
! ship kcbeta v0 || fail "a broken first release was accepted"
[[ ! -e /opt/kcbeta/current && ! -e /opt/kcbeta/releases/kcbeta-v0 ]] || fail "a broken first release stayed"
! systemctl is-active --quiet kcbeta.service || fail "the service runs without a release"
ship kcbeta v1
sql kcbeta "INSERT INTO note VALUES ('beta data')"
expect "$(web kcbeta /health)" 403 "the second app starts closed"
# The second app keeps /local for programs of this server: open for loopback before any allowlist, closed for every other address.
[[ -n "$own" ]] || fail "the machine has no address beside loopback"
from_outside() { curl -sk --max-time 10 --resolve "kcbeta.local:443:$own" -o "$out/body" -w '%{http_code}' "https://kcbeta.local$1"; }
expect "$(web kcbeta /local)" 200 "a same-server path for this server"
expect "$(cat "$out/body")" "reached /local" "a same-server path reaches the app"
expect "$(from_outside /local)" 403 "a same-server path from another address"
printf '@kcbeta_owner remote_ip %s/32\nhandle @kcbeta_owner {\n\timport kcbeta_upstream\n}\n' "$own" > /etc/caddy/kcbeta-allowlist.caddy
caddy validate --config /etc/caddy/Caddyfile --adapter caddyfile >/dev/null && systemctl reload caddy
sleep 1
expect "$(from_outside /health)" 200 "an allowed address that is not this server"
for path in /local /LOCAL/x //local '/a%2Fb/../local'; do
  code="$(from_outside "$path")"
  [[ "$code" == 403 || "$code" == 404 ]] || fail "a same-server path from an allowed outside address ($path): $code"
done
expect "$(web kcbeta /health)" 403 "this server gets the other paths only when it is allowed"
allow kcbeta
sleep 1
expect "$(web kcbeta /health)" 200 "the second app answers"
touch "$out/stop"
wait "$watcher"
[[ "$(wc -l < "$out/alive")" -gt 20 ]] || fail "the first app was hardly asked"
expect "$(grep -vc '^200$' "$out/alive" || true)" 0 "failed requests to the first app"
expect "$(systemctl show -p MainPID --value caddy)" "$caddy_pid" "Caddy was not restarted"
! id -nG caddy | tr ' ' '\n' | grep -qx kcbeta-proxy || fail "the proxy's user was put into the app's group"

step "a hosts file of the unit alone, and the role's connection limit"
# A line with a listed name and another one: only the listed name leaves it.
# A comment glued to the name is no part of it.
printf '127.0.1.1 dns.google kcbox\n127.0.1.2 dns.google#note\n' >> /etc/hosts
hosts_before="$(sha256sum /etc/hosts)"
grep -q 'Maximum Pool Size' "$out/setup-beta.log" || fail "no warning about the pool beside the connection limit"
printf 'ConnectionStrings__Default=Host=/var/run/postgresql;Maximum Pool Size=5\n' >> /etc/kcbeta/kcbeta.env
beta_hosts() { nsenter -t "$(systemctl show -p MainPID --value kcbeta)" -m -- grep -c '^127\.0\.0\.1 other\.local$' /etc/hosts || true; }
expect "$(beta_hosts)" 0 "a name before it is listed"
printf '# names\nother.local\ndns.google\n' >> /etc/kcbeta/same-server-names
bash "$scripts/setup.sh" "$here/kcbeta.conf" kcbeta.local > "$out/names.log" 2>&1 || fail "setup with a name"
grep -q 'systemctl restart kcbeta' "$out/names.log" || fail "setup did not ask for a restart"
systemctl restart kcbeta
for _ in $(seq 30); do [[ "$(web kcbeta /health)" == 200 ]] && break; sleep 1; done
expect "$(web kcbeta /health)" 200 "the app with its own hosts file answers"
expect "$(beta_hosts)" 1 "the unit resolves the listed name to loopback"
in_beta() { nsenter -t "$(systemctl show -p MainPID --value kcbeta)" -m -- "$@"; }
# A real public name with IPv4 and IPv6 addresses: inside the unit nothing but loopback comes back.
expect "$(in_beta getent ahosts dns.google | awk '{ print $1 }' | sort -u)" 127.0.0.1 "every address of a listed public name"
expect "$(in_beta getent hosts kcbox | awk '{ print $1 }')" 127.0.1.1 "the other name of a line with a listed one"
expect "$(kcbeta-owner --reset-owner --resolve dns.google)" 127.0.0.1 "the owner command resolves like the unit"
! grep -q 'Maximum Pool Size' "$out/names.log" || fail "the pool warning stays with a pool set"
expect "$(sha256sum /etc/hosts)" "$hosts_before" "the server's own hosts file"
printf 'not a name\n' >> /etc/kcbeta/same-server-names
! bash "$scripts/setup.sh" "$here/kcbeta.conf" kcbeta.local > "$out/badname.log" 2>&1 || fail "a broken name was accepted"
sed -i '/^not a name$/d' /etc/kcbeta/same-server-names
expect "$(sql postgres "SELECT rolconnlimit FROM pg_roles WHERE rolname = 'kcbeta'")" 7 "the connection limit of the role"
expect "$(sql postgres "SELECT rolconnlimit FROM pg_roles WHERE rolname = 'kcalpha'")" -1 "no limit where none is asked for"

sed -i -e '/^127\.0\.1\.1 dns\.google kcbox$/d' -e '/^127\.0\.1\.2 dns\.google#note$/d' /etc/hosts

step "install-release reminds of a changed app.conf or server scripts"
mkdir -p "$out/deployed/deploy/server/templates"
cp "$here/kcbeta.conf" "$out/deployed/deploy/app.conf"
cp "$scripts"/*.sh "$out/deployed/deploy/server/"
cp "$scripts"/templates/* "$out/deployed/deploy/server/templates/"
expect "$(. "$scripts/lib.sh"; setup_sum "$out/deployed/deploy/app.conf" "$out/deployed/deploy/server")" "$(cat /etc/kcbeta/setup.sum)" \
  "the sum of an unchanged release"
echo '# changed' >> "$out/deployed/deploy/app.conf"
[[ "$(. "$scripts/lib.sh"; setup_sum "$out/deployed/deploy/app.conf" "$out/deployed/deploy/server")" != "$(cat /etc/kcbeta/setup.sum)" ]] \
  || fail "a changed app.conf keeps the sum"

step "a path moves from blocked to same-server by another run of setup, as an installed app is upgraded"
mkdir "$out/moved"
cp "$here/test.env.example" "$out/moved/"
sed -e 's|^BLOCKED_PATHS=.*|BLOCKED_PATHS=/mcp /local|' -e 's|^SAME_SERVER_PATHS=.*|SAME_SERVER_PATHS=|' "$here/kcbeta.conf" > "$out/moved/app.conf"
bash "$scripts/setup.sh" "$out/moved/app.conf" kcbeta.local > "$out/moved.log" 2>&1 || fail "setup with the path blocked"
expect "$(web kcbeta /local)" 403 "the path while it is blocked"
bash "$scripts/setup.sh" "$here/kcbeta.conf" kcbeta.local > "$out/moved-back.log" 2>&1 || fail "setup with the path for this server"
expect "$(web kcbeta /local)" 200 "the path after the move"

step "separation"
! runuser -u kcalpha -- psql -X -d kcbeta -c 'SELECT 1' >/dev/null 2>&1 || fail "one app opens the other's database"
! runuser -u kcalpha -- curl -fs --unix-socket /run/kcbeta/api.sock http://x/health >/dev/null 2>&1 || fail "one app opens the other's socket"
! runuser -u kcalpha -- cat /etc/kcbeta/kcbeta.env >/dev/null 2>&1 || fail "one app reads the other's settings"

step "check mode of install and backup changes nothing"
files_before="$(ls -A /var/backups/kc/kcbeta /opt/kcbeta/releases)"
ship kcbeta v2 --check
kcbeta-backup nightly --check
expect "$(ls -A /var/backups/kc/kcbeta /opt/kcbeta/releases)" "$files_before" "check mode wrote files"

step "upgrade keeps the data"
ship kcalpha v2 2>&1 | tee "$out/upgrade.log"
! grep -q '_verify_' "$out/upgrade.log" || fail "a trial database was reported as left behind"
! grep -q 'unencrypted dumps' "$out/upgrade.log" || fail "the dump folder of the running install was reported as left behind"
expect "$(sql kcalpha "SELECT string_agg(text, ',') FROM note")" "alpha data" "data after upgrade"
expect "$(sql kcalpha "SELECT to_regclass('tag') IS NOT NULL")" t "migration"
ls /var/backups/kc/kcalpha/kcalpha-pre-deploy-*.dump.age >/dev/null || fail "no backup before the upgrade"

step "a broken release goes back, database included"
! ship kcalpha v3 || fail "the broken release was accepted"
expect "$(readlink -f /opt/kcalpha/current)" /opt/kcalpha/releases/kcalpha-v2 "current release"
[[ ! -e /opt/kcalpha/releases/kcalpha-v3 ]] || fail "the broken release stayed"
expect "$(sql kcalpha "SELECT string_agg(text, ',') FROM note")" "alpha data" "data after rollback"
expect "$(sql kcalpha "SELECT to_regclass('broken') IS NULL")" t "schema after rollback"
expect "$(sql postgres "SELECT count(*) FROM pg_database WHERE datname LIKE 'kcalpha\_failed\_%'")" 1 "the migrated database is kept"
expect "$(web kcalpha /health)" 200 "health after rollback"
! ls -d /var/backups/kc/kcalpha/.rollback-* >/dev/null 2>&1 || fail "a plain dump stayed"
! runuser -u kcbeta -- psql -X -d kcalpha -c 'SELECT 1' >/dev/null 2>&1 || fail "the restored database is open to another app"

step "a wrong checksum is refused"
printf 'x' >> "$out/kcalpha-v4.tar.gz"
! ship kcalpha v4 || fail "a damaged archive was accepted"
[[ ! -e /opt/kcalpha/releases/kcalpha-v4 ]] || fail "a damaged archive was unpacked"

! kcalpha-install-release "$out/kcalpha-v12.tar.gz" || fail "an archive was accepted without its expected checksum"

step "backup, retention, restore"
echo "a document" > /var/lib/kcalpha/document.txt
chown kcalpha:kcalpha /var/lib/kcalpha/document.txt
old=/var/backups/kc/kcalpha/kcalpha-nightly-20000101T000000Z.dump.age
touch -d '30 days ago' "$old" /var/backups/kc/kcalpha/not-ours.txt
sleep 1
kcalpha-backup nightly 2>&1 | tee "$out/backup.log"
[[ ! -e "$old" ]] || fail "an old backup stayed"
[[ -e /var/backups/kc/kcalpha/not-ours.txt ]] || fail "a foreign file was deleted"
dump="$(written "$out/backup.log")"
sql kcalpha "DELETE FROM note"
rm /var/lib/kcalpha/document.txt
kcalpha-restore "$dump" --identity /root/kcalpha-backup-identity.txt --files
expect "$(sql kcalpha "SELECT string_agg(text, ',') FROM note")" "alpha data" "restored data"
expect "$(cat /var/lib/kcalpha/document.txt)" "a document" "restored file"
expect "$(sql postgres "SELECT count(*) FROM pg_database WHERE datname LIKE 'kcalpha\_before\_%'")" 1 "the replaced database is kept"
expect "$(sql postgres "SELECT count(*) FROM pg_database WHERE datname LIKE '%\_verify\_%' OR datname LIKE '%\_new\_%'")" 0 "no leftover database"

step "manual rollback and the other app"
kcalpha-install-release --rollback
expect "$(readlink -f /opt/kcalpha/current)" /opt/kcalpha/releases/kcalpha-v1 "rollback"
expect "$(sql kcbeta "SELECT string_agg(text, ',') FROM note")" "beta data" "the other app's data"
expect "$(sql postgres "SELECT count(*) FROM pg_database WHERE datname LIKE 'kcbeta%'")" 1 "the other app's databases"
expect "$(readlink -f /opt/kcbeta/current)" /opt/kcbeta/releases/kcbeta-v1 "the other app's release"
expect "$(kcalpha-owner --reset-owner --whoami)" kcalpha "the user of the owner command"

step "the owner command hands on only what it knows and the installed release lists; anything else starts nothing"
units() { journalctl --sync; journalctl --no-pager | grep -c 'Starting kc-command-kcalpha-' || true; }
refused_command() { # <words of the answer> [<argument>...]
  local status=0 before
  before="$(units)"
  kcalpha-owner "${@:2}" > "$out/word.out" 2> "$out/word.err" || status=$?
  expect "$status" 2 "the exit code of '${*:2}'"
  grep -q -- "$1" "$out/word.err" || { cat "$out/word.err" >&2; fail "'${*:2}': refused for another reason"; }
  [[ ! -s "$out/word.out" ]] || fail "'${*:2}': the refusal is on the standard output"
  expect "$(units)" "$before" "commands started for '${*:2}'"
}
before="$(units)"
kcalpha-owner --reset-owner > /dev/null || fail "a command every release has"
(($(units) > before)) || fail "a command leaves no trace in the journal: the cases below prove nothing"
refused_command '^Usage: kcalpha-owner .*--reset-owner .*--app-token .*--owner-import'
refused_command '^Usage: ' --connections
refused_command '^Usage: ' --reset-owner=
# The house lists owner-handover and connections too, and its program has the other side of neither.
refused_command '^Usage: ' --move-state
refused_command '^Usage: ' --app-connection status kcbeta
refused_command '^Usage: ' --urls=http://127.0.0.1:5999 --reset-owner
release_conf="$(readlink -f /opt/kcalpha/current)/deploy/app.conf"
cp "$release_conf" "$out/app.conf.aside"
printf 'RELEASE_COMMANDS=pairing\n' > "$release_conf"
refused_command 'does not list connections in RELEASE_COMMANDS' --app-token status kcbeta
refused_command 'does not list owner-handover in RELEASE_COMMANDS' --owner-import --check
refused_command '^Usage: ' --connections
! grep -q -- '--app-token' "$out/word.err" || fail "the usage names a command the release does not have"
rm "$release_conf"
kcalpha-owner --reset-owner > /dev/null || fail "a command every release has, without the entry"
cp "$out/app.conf.aside" "$release_conf"

issued() { kcalpha-owner --app-token status kcbeta | sed -n 's/^state=//p'; }
stored() { sql kcbeta "SELECT coalesce(string_agg(md5(secret), ''), 'none') FROM app_connection"; }
ends_soon() { sql kcbeta "UPDATE app_connection SET expires = now() + interval '10 days'"; }
# What the timer starts; reset-failed also forgets how often it was started.
run_timer() { systemctl reset-failed kcbeta-connections.service 2>/dev/null || true; systemctl start kcbeta-connections.service; }
connect() { kcbeta-connect kcalpha "$@" > "$out/connect.log" 2>&1; }
renewals() { journalctl -u kcbeta-connections --no-pager | grep -c 'kcalpha: renewing the secret' || true; }

step "pairing by root: the code goes from one process to the other through a pipe"
grep -qx 'kcalpha.local' /etc/kcbeta/same-server-names || fail "setup did not list the house"
grep -qx '127.0.0.1 kcalpha.local' /etc/kcbeta/hosts || fail "the hosts file does not hold the house"
paired_apps() { sql kcalpha "SELECT count(*) FROM app_link WHERE NOT revoked"; }
attested() { sql kcbeta "SELECT attested FROM house_link"; }
pair() { kcalpha-owner --pair-offer kcbeta --return-origin https://kcbeta.local | kcbeta-owner --link-to-house; }
pair > "$out/pair.log" 2>&1 || { cat "$out/pair.log" >&2; fail "not paired"; }
expect "$(paired_apps)" 1 "the house's link"
expect "$(attested)" t "the app's link"
! grep -q 'kcsecret-' "$out/pair.log" || fail "the code was printed"
! kcalpha-owner --pair-offer kcbeta --return-origin https://kcbeta.local > "$out/offer.log" 2>&1 || fail "a code outside a pipe"
status=0; kcbeta-owner --link-to-house < /dev/null > "$out/no-code.log" 2>&1 || status=$?
expect "$status" 5 "no code"

step "a connection to another app: nothing without an answer, and a no stays a no"
grep -q 'kcbeta-connect kcalpha' "$out/setup-beta.log" || fail "setup does not name the connect command"
systemctl is-active --quiet kcbeta-connections.timer || fail "the connections timer does not run"
[[ ! -e /usr/local/sbin/kcalpha-connect ]] || fail "an app without CONNECTS_TO got the command"
# The restore above wrote a no for every app this one could issue to, also for one that was never connected.
expect "$(issued)" revoked "an app that was never connected, after a restore"
sql kcalpha "DELETE FROM app_token"
connect < /dev/null || fail "without a terminal the command failed"
expect "$(issued)" none "without a terminal and an answer"
run_timer || fail "the timer without a connection"
expect "$(issued)" none "the timer never issues"
settings() { cat /etc/kcalpha/kcalpha.env /etc/kcbeta/kcbeta.env /etc/kcbeta/same-server-names /etc/kcbeta/hosts | sha256sum; }
untouched="$(settings)"
connect --answer no || fail "the no was not taken"
expect "$(issued)" revoked "after the no"
status=0; connect --answer yes || status=$?
expect "$status" 3 "a yes after a no, without --again"
expect "$(issued)" revoked "the no stays"
expect "$(stored)" none "nothing stored after a no"

expect "$(settings)" "$untouched" "a no changes no file"

step "an app.conf that does not fit is named, and nothing is changed"
grep -v '^SAME_MACHINE_HOSTS_SETTING' "$here/kcbeta.conf" > "$out/moved/app.conf"
bash "$scripts/setup.sh" "$out/moved/app.conf" kcbeta.local > "$out/no-setting.log" 2>&1 || fail "setup without the name of the setting"
! connect --answer yes --again || fail "connected without the name of the setting"
grep -q 'SAME_MACHINE_HOSTS_SETTING' "$out/connect.log" || fail "the message does not name the missing key"
expect "$(issued)" revoked "nothing was issued"
expect "$(settings)" "$untouched" "a refused run changes no file"
bash "$scripts/setup.sh" "$here/kcbeta.conf" kcbeta.local > "$out/setting-again.log" 2>&1 || fail "setup with the name of the setting"

step "a yes sets both apps up, keeps the settings files' owner and mode, and connects"
printf 'Alpha__Mcp__AllowFromSameMachine=false\n' >> /etc/kcalpha/kcalpha.env
printf 'Beta__Hosting__SameMachineHosts__3="other.local"' >> /etc/kcbeta/kcbeta.env
rights="$(stat -c '%U:%G %a' /etc/kcalpha/kcalpha.env /etc/kcbeta/kcbeta.env)"

connect --answer yes --again || { cat "$out/connect.log" >&2; fail "not connected"; }
expect "$(issued)" active "issued"
[[ "$(stored)" != none ]] || fail "no secret was stored"
! grep -q 'kcsecret-' "$out/connect.log" || fail "the secret was printed"
expect "$(grep -i AllowFromSameMachine /etc/kcalpha/kcalpha.env)" Alpha__Mcp__AllowFromSameMachine=true "the switch of the other app"
grep -qx 'Beta__Hosting__SameMachineHosts__4=kcalpha.local' /etc/kcbeta/kcbeta.env || fail "the host does not stand under the next number"
grep -q 'SameMachineHosts__3="other.local"' /etc/kcbeta/kcbeta.env || fail "an earlier host was lost"
grep -qx '127.0.0.1 kcalpha.local' /etc/kcbeta/hosts || fail "the hosts file of the unit does not hold the other app"
expect "$(stat -c '%U:%G %a' /etc/kcalpha/kcalpha.env /etc/kcbeta/kcbeta.env)" "$rights" "owner and mode of the settings files"
[[ -z "$(find /etc/kcalpha /etc/kcbeta -name '*.next-*')" ]] || fail "a half written settings file is left"
own_address="$(ip -o route get 192.0.2.1 | sed -n 's/.* src \([0-9.]*\).*/\1/p')"
expect "$(curl -sk --max-time 10 --resolve "kcalpha.local:443:$own_address" -o /dev/null -w '%{http_code}' https://kcalpha.local/connect)" 403 "the path from another address"
connected="$(settings)"
started="$(systemctl show -p ActiveEnterTimestampMonotonic --value kcalpha kcbeta)"
before="$(stored)"
connect --answer yes || { cat "$out/connect.log" >&2; fail "connecting again"; }
expect "$(settings)" "$connected" "connecting again changes no file"
expect "$(systemctl show -p ActiveEnterTimestampMonotonic --value kcalpha kcbeta)" "$started" "connecting again restarts nothing"
[[ "$(stored)" != "$before" ]] || fail "connecting again stored no new secret"

step "the timer renews a secret that ends soon, and only then"
before="$(stored)"
run_timer || fail "the timer"
expect "$(stored)" "$before" "a secret that is not due"
ends_soon
run_timer || fail "the timer with a due secret"
[[ "$(stored)" != "$before" ]] || fail "the secret was not renewed"

step "one app's failure does not stop the others, and the unit ends as failed"
{ grep -v '^CONNECT' "$here/kcbeta.conf"
  echo 'CONNECTS_TO=kcgone=/connect kcalpha=/connect'
  echo 'CONNECT_QUESTION_kcgone=Connect?'
  grep '^CONNECT_QUESTION_' "$here/kcbeta.conf"; } > "$out/moved/app.conf"
bash "$scripts/setup.sh" "$out/moved/app.conf" kcbeta.local > "$out/two.log" 2>&1 || fail "setup with two partners"
ends_soon
before="$(stored)"
! run_timer || fail "a run with a failing app ended well"
[[ "$(stored)" != "$before" ]] || fail "the other app's secret was not renewed"
bash "$scripts/setup.sh" "$here/kcbeta.conf" kcbeta.local > "$out/one.log" 2>&1 || fail "setup with one partner again"
grep -q 'CONNECTS_TO names kcgone no longer' "$out/one.log" || fail "setup does not say what a removed app leaves"
! grep -q 'names kcalpha no longer' "$out/one.log" || fail "setup calls a listed app removed"

step "the other app is stopped during a renewal; the renewal waits for a held lock"
ends_soon
before="$(stored)"
count="$(renewals)"
flock -o /run/kc/kcalpha.lock sleep 120 > /dev/null 2>&1 &
holder=$!
sleep 1
systemctl reset-failed kcbeta-connections.service 2>/dev/null || true
systemctl start --no-block kcbeta-connections.service
for _ in $(seq 60); do (($(renewals) > count)) && break; sleep 1; done
(($(renewals) > count)) || fail "the timer did not come to the renewal"
sleep 2
expect "$(stored)" "$before" "a renewal beside another job"
systemctl stop kcalpha
kill "$holder"
wait "$holder" || true
for _ in $(seq 90); do [[ "$(systemctl show -p ActiveState --value kcbeta-connections.service)" != activating ]] && break; sleep 1; done
expect "$(systemctl show -p ActiveState --value kcbeta-connections.service)" failed "a renewal the app could not be asked about"
[[ "$(stored)" != "$before" ]] || fail "the renewed secret was not kept"
systemctl start kcalpha
for _ in $(seq 30); do [[ "$(web kcalpha /health)" == 200 ]] && break; sleep 1; done
run_timer || fail "the run after the other app is back"

step "the timer runs while backups run"
ends_soon
before="$(stored)"
kcalpha-backup nightly > "$out/beside-alpha.log" 2>&1 &
job=$!
kcbeta-backup nightly > "$out/beside-beta.log" 2>&1 &
other=$!
run_timer || fail "the timer beside backups"
wait "$job" || fail "the backup of the other app beside the timer"
wait "$other" || fail "the backup beside the timer"
[[ "$(stored)" != "$before" ]] || fail "the secret was not renewed beside backups"

step "a restore of the connected app ends its connection, and connecting anew needs a new yes"
sleep 1
sql kcbeta "INSERT INTO app_owner VALUES ('own')"
kcbeta-backup nightly > "$out/before-restore-beta.log" 2>&1 || fail "the backup of the connected app"
beta_dump="$(written "$out/before-restore-beta.log")"
kcbeta-restore "$beta_dump" --identity /root/kcbeta-backup-identity.txt > "$out/restore-beta.log" 2>&1 || { cat "$out/restore-beta.log" >&2; fail "the restore of the connected app"; }
expect "$(stored)" none "no secret after the restore"
expect "$(attested)" f "the restored link counts no more as one of this server"
grep -q 'kcbeta-join-house' "$out/restore-beta.log" || fail "the restore does not name the command that pairs anew"
grep -q 'it counts again' "$out/restore-beta.log" || fail "the restore does not say that the password of the backup counts"
grep -q 'kcbeta-join-house --replace-own-sign-in' "$out/restore-beta.log" || fail "the restore does not name the way of an app with a password of its own"
sql kcbeta "DELETE FROM app_owner"
pair > "$out/pair-again.log" 2>&1 || { cat "$out/pair-again.log" >&2; fail "not paired again"; }
run_timer || fail "the timer after the restore"
expect "$(stored)" none "the timer does not connect"
status=0; connect --answer yes || status=$?
expect "$status" 3 "a yes after a restore, without --again"
connect --answer yes --again || { cat "$out/connect.log" >&2; fail "not connected after the restore of the connected app"; }

step "a restore revokes what this app issued, and connecting anew needs a new yes"
sleep 1
kcalpha-backup nightly > "$out/before-restore.log" 2>&1 || fail "the backup before the restore"
latest="$(written "$out/before-restore.log")"
kcalpha-restore "$latest" --identity /root/kcalpha-backup-identity.txt --database-only > "$out/restore-connected.log" 2>&1 || fail "the restore"
grep -q 'connect kcalpha --again' "$out/restore-connected.log" || fail "the restore does not name the connect command"
expect "$(issued)" revoked "after the restore"
expect "$(paired_apps)" 0 "no app is paired with a restored house"
! run_timer || fail "the timer renewed a revoked access"
expect "$(issued)" revoked "the timer does not issue anew"
connect --answer yes --again || { cat "$out/connect.log" >&2; fail "not connected after the restore"; }
expect "$(issued)" active "connected anew"
run_timer || fail "the timer after connecting anew"

env_line() { printf '%s\n' "$2" >> "/etc/$1/$1.env"; }
env_drop() { sed -i "/^$2/d" "/etc/$1/$1.env"; }
starts() { systemctl show -p ActiveEnterTimestampMonotonic --value "$1"; }
# The database alone unless the call asks for the files: the two switches exclude each other.
restore_alpha() {
  local -a alone=(--database-only)
  [[ " $* " != *" --files "* ]] || alone=()
  kcalpha-restore "$latest" --identity /root/kcalpha-backup-identity.txt "${alone[@]}" "$@" > "$out/closed.log" 2>&1
}
finish_alpha() { kcalpha-restore --finish "$@" > "$out/finish.log" 2>&1; }
stays_closed() { # <what>
  [[ -e /etc/kcalpha/restore-unfinished ]] || fail "$1: no mark"
  systemctl start kcalpha 2>/dev/null || true
  sleep 1
  ! systemctl is-active --quiet kcalpha || fail "$1: the service starts"
}
no_marks() { [[ ! -e /etc/kcalpha/restore-unfinished && ! -e /etc/kcalpha/connections-to-end ]] || fail "$1: a mark is left"; }
connected_again() { connect --answer yes --again || { cat "$out/connect.log" >&2; fail "$1"; }; }

step "a restore that cannot end the access keeps the app closed until it is finished"
env_line kcalpha Test__Fail=revoke-all
! restore_alpha || fail "the restore was reported as done"
grep -q 'Failed for kcalpha: issued' "$out/closed.log" || fail "the restore failed for another reason than issued"
stays_closed "after a failed revocation"
grep -q 'kcalpha-restore --finish' "$out/closed.log" || fail "the message does not say how to go on"
! connect --answer yes --again || fail "connected to an app with an unfinished restore"
! run_timer || fail "the timer ran beside an unfinished restore"
! kcalpha-install-release --rollback > "$out/closed-rollback.log" 2>&1 || fail "a rollback opened the app"
stays_closed "after a rollback"
! finish_alpha || fail "finished although the revocation failed"
grep -q 'Failed for kcalpha: issued' "$out/finish.log" || fail "the restore failed for another reason than issued"
stays_closed "after a failed finish"
env_drop kcalpha Test__Fail
finish_alpha || { cat "$out/finish.log" >&2; fail "the restore was not finished"; }
grep -q 'has to be made anew' "$out/finish.log" || fail "--finish does not say that connections and pairings are made anew"
expect "$(web kcalpha /health)" 200 "the app after the finish"
expect "$(issued)" revoked "the access after the finish"
no_marks "after the finish"

step "a restore that cannot end a pairing keeps the app closed, the house and the paired app"
env_line kcalpha Test__Fail=disconnect-all-apps
! restore_alpha || fail "the restore was reported as done"
grep -q 'Failed for kcalpha: disconnect' "$out/closed.log" || fail "the restore failed for another reason than disconnect"
stays_closed "after a failed disconnect"
env_drop kcalpha Test__Fail
finish_alpha || { cat "$out/finish.log" >&2; fail "the restore of the house was not finished"; }
no_marks "after the finish of the house"

step "a pairing command that never ends is stopped, and the app stays closed"
env_line kcalpha Test__Hang=disconnect-all-apps
! KC_COMMAND_SECONDS=5 restore_alpha || fail "the restore was reported as done"
grep -q 'Failed for kcalpha: disconnect' "$out/closed.log" || fail "the restore failed for another reason than disconnect"
stays_closed "after a hanging disconnect"
env_drop kcalpha Test__Hang
finish_alpha || { cat "$out/finish.log" >&2; fail "the restore was not finished after the hanging disconnect"; }

step "a restore of an app with a key ring needs the files or the word that the database alone is meant"
! kcalpha-restore "$latest" --identity /root/kcalpha-backup-identity.txt > "$out/no-files.log" 2>&1 || fail "the database alone was restored unasked"
grep -q -- '--database-only' "$out/no-files.log" || fail "the refusal does not name the way"

step "the way back takes the sign-in from the house, and only a release that lists it is asked"
env_line kcalpha House__SignIn=true
env_line kcalpha Test__Fail=way-back
! kcalpha-way-back --confirm > "$out/way-back.log" 2>&1 || fail "a failed way back was reported as done"
grep -q 'the setting was not touched' "$out/way-back.log" || fail "the way back failed for another reason"
expect "$(web kcalpha /health)" 200 "health after the failed way back"
env_drop kcalpha Test__Fail
env_line kcalpha Test__Fail=way-back-late
! kcalpha-way-back --confirm > "$out/way-back.log" 2>&1 || fail "a way back that ended early was reported as done"
[[ -e /var/lib/kcalpha/way-back-ran ]] || fail "the command did not get to the row"
grep -qi '^House__SignIn=true' /etc/kcalpha/kcalpha.env || fail "the setting was turned off although the command did not succeed"
env_drop kcalpha Test__Fail
rm -f /var/lib/kcalpha/way-back-ran
kcalpha-way-back --confirm > "$out/way-back.log" 2>&1 || { cat "$out/way-back.log" >&2; fail "the way back"; }
[[ -e /var/lib/kcalpha/way-back-ran ]] || fail "the command did not run"
! grep -q 'setup.invalid' "$out/way-back.log" || fail "the setup link went into a file"
grep -q 'kcalpha-owner --setup-link' "$out/way-back.log" || fail "root is not told how to see the setup link"
grep -qi '^House__SignIn=false' /etc/kcalpha/kcalpha.env || fail "the setting stayed on"
env_drop kcalpha House__SignIn
rm -f /var/lib/kcalpha/way-back-ran
conf="$(readlink -f /opt/kcalpha/current)/deploy/app.conf"
mv "$conf" "$conf.aside"
! kcalpha-way-back --confirm > "$out/way-back.log" 2>&1 || fail "a release without the command was asked"
grep -q 'does not list way-back' "$out/way-back.log" || fail "root is not told why"
[[ ! -e /var/lib/kcalpha/way-back-ran ]] || fail "the command ran all the same"
mv "$conf.aside" "$conf"

step "join-house refuses before it changes anything: an owner with a password, a release that does not tell its state, a house that is down"
join() { systemctl reset-failed kcbeta 2>/dev/null || true; kcbeta-join-house "$@" > "$out/join.log" 2>&1; }
joined() { join "${@:2}" || { cat "$out/join.log" >&2; fail "$1"; }; }
beta_env() { sha256sum < /etc/kcbeta/kcbeta.env; }
beta_owner() { sql kcbeta "SELECT coalesce(string_agg(origin, ''), 'none') FROM app_owner"; }
beta_link() { sql kcbeta "SELECT coalesce(string_agg(md5(secret), ''), 'none') FROM house_link"; }
at_house() { grep -qix 'House__SignIn=true' /etc/kcbeta/kcbeta.env; }
[[ ! -e /usr/local/sbin/kcalpha-join-house ]] || fail "an app without a house got the command"
grep -q 'kcbeta-join-house' "$out/setup-beta.log" || fail "setup does not name the command"
sql kcalpha "DELETE FROM app_link; DELETE FROM app_owner"
sql kcbeta "DELETE FROM house_link; DELETE FROM app_owner; INSERT INTO app_owner VALUES ('own')"
untouched="$(beta_env)" began="$(starts kcbeta)"
status=0; join || status=$?
expect "$status" 3 "an app with an owner of its own"
grep -q 'password of their own' "$out/join.log" || fail "root is not told why"
grep -q 'kcbeta-join-house --replace-own-sign-in' "$out/join.log" || fail "root is not told the way of an app with a password of its own"
grep -q 'connected apps of kcbeta stay' "$out/join.log" || fail "root is not told what stays"
! join --replace || fail "an unknown argument was taken"
status=0; join --replace-own-sign-in || status=$?
expect "$status" 3 "a house without an account"
grep -q 'has no account yet' "$out/join.log" || fail "root is not told that the house has no account"
sql kcalpha "INSERT INTO app_owner VALUES ('house')"
status=0; join --replace-own-sign-in || status=$?
expect "$status" 3 "a house that does not say that it has an account of its own"
grep -q 'does not say that it has an account' "$out/join.log" || fail "refused for another reason"
sql kcalpha "DELETE FROM app_owner"
# Another way in is named only when the installed release has it.
join --replace-own-sign-in || true
grep -q 'kcbeta-move-sign-in --check' "$out/join.log" || fail "root is not told of the move"
words=/opt/kcbeta/current/deploy/app.conf
cp -p "$words" "$out/words.aside"
sed -i 's/ owner-handover//' "$words"
status=0; join --replace-own-sign-in || status=$?
expect "$status" 3 "a house without an account, a release without the move"
grep -q 'has no account yet' "$out/join.log" || fail "refused for another reason"
! grep -q 'move-sign-in' "$out/join.log" || fail "a command the release does not have is named"
cp -p "$out/words.aside" "$words"
expect "$(beta_owner)" own "the owner after the refusals"
sql kcbeta "DELETE FROM app_owner"
systemctl stop kcalpha
! join || fail "joined to a house that does not run"
systemctl start kcalpha
expect "$(beta_env)" "$untouched" "the settings after a refusal"
expect "$(starts kcbeta)" "$began" "the service after a refusal"
env_line kcbeta Test__Old=way-back
! join || fail "joined with a release that does not tell its state"
grep -q 'does not tell all of its state' "$out/join.log" || fail "root is not told about the release"
! at_house || fail "the setting was turned on for a release that does not tell its state"
env_drop kcbeta Test__Old
expect "$(paired_apps)" 0 "nothing was paired"

step "an app with a password of its own: a run that fails opens its door again, and one that succeeds joins it"
for _ in $(seq 30); do [[ "$(web kcalpha /health)" != 200 ]] || break; sleep 1; done
sql kcalpha "INSERT INTO app_owner VALUES ('own')"
sql kcbeta "INSERT INTO app_owner VALUES ('own')"
own_door() { # <when>
  ! at_house || fail "the app is closed $1"
  expect "$(beta_owner)" own "the owner $1"
  expect "$(web kcbeta /health)" 200 "the app $1"
  grep -q 'signs in with its own password' "$out/join.log" || fail "root is not told that the password holds $1"
  ! grep -q 'takes no sign-in' "$out/join.log" || fail "root is told that the app is closed $1"
  [[ ! -e /etc/kcbeta/own-door-closed ]] || fail "the mark of a running join stayed $1"
  expect "$(sql kcbeta "SELECT count(*) FROM house_link WHERE attested")" "${2:-0}" "links at the app $1"
}
without_the_earlier() { # <when> <words>
  grep -q "$2" "$out/join.log" || fail "root is not told what became of the earlier connection $1"
  ! grep -q 'as before' "$out/join.log" || fail "root is told that all is as before $1"
}
for verb in link-to-house link-to-house-late link-to-house-unfinished link-to-house-unmarked; do
  env_line kcbeta "Test__Fail=$verb"
  ! join --replace-own-sign-in || fail "a pairing that failed was reported as done ($verb)"
  own_door "after $verb"
  grep -q 'with its own password as before' "$out/join.log" || fail "root is not told that all is as before after $verb"
  env_drop kcbeta Test__Fail
done
status=0; join || status=$?
expect "$status" 3 "a run without the word after a failed one"
# A run that was killed: the next one opens the door again when it cannot join, with the word or without it, also without the house.
killed_run() { env_drop kcbeta House__SignIn; env_line kcbeta House__SignIn=true; echo "${1:-own}" > /etc/kcbeta/own-door-closed; }
# held_link <unfinished>: a link at the app as a pairing leaves it.
held_link() { sql kcbeta "DELETE FROM house_link; INSERT INTO house_link VALUES ('kcsecret-held', 'https://kcalpha.local/connect', true, $1)"; }
stays_shut() { # <when>
  at_house || fail "the own door was opened $1"
  expect "$(beta_owner)" own "the owner $1"
  expect "$(sql kcbeta "SELECT count(*) FROM house_link WHERE attested")" 1 "links at the app $1"
  [[ -e /etc/kcbeta/own-door-closed ]] || fail "the mark is gone $1"
  grep -q 'takes no sign-in' "$out/join.log" || fail "root is not told that the app is closed $1"
}
for unfinished in true false; do
  killed_run "own link-none"
  held_link "$unfinished"
  status=0; join || status=$?
  expect "$status" 3 "the run after one killed while pairing"
  own_door "after a run killed while pairing (unfinished: $unfinished)"
  # The command that takes the link back says it did and did not.
  killed_run "own link-none"
  held_link "$unfinished"
  env_line kcbeta Test__Silent=forget-same-server
  ! join || fail "a link that stayed was reported as done"
  stays_shut "with a link that could not be taken back (unfinished: $unfinished)"
  env_drop kcbeta Test__Silent
  # A link from before the pairing is root's to remove.
  killed_run "own link-before"
  held_link "$unfinished"
  ! join || fail "a run with a link from before was reported as done"
  stays_shut "with a link from before (unfinished: $unfinished)"
  grep -q 'kcbeta-owner --forget-same-server' "$out/join.log" || fail "root is not told how to keep the password"
  kcbeta-owner --forget-same-server > /dev/null 2>&1 || fail "the link from before could not be removed"
  ! join || fail "a run without the word joined"
  own_door "after root removed the link from before (unfinished: $unfinished)"
  without_the_earlier "after root removed it" 'no longer counts as one of this server'
done
# A link from before stays while no pairing began, and also when the house offers none; it closes the app once the pairing began.
env_drop kcbeta House__SignIn
held_link false
env_line kcalpha Test__Fail=pair-offer
! join --replace-own-sign-in || fail "joined without an offer"
own_door "after a house that offers nothing" 1
env_drop kcalpha Test__Fail
env_drop kcbeta House__SignIn
env_line kcbeta Test__Fail=link-to-house-unfinished
! join --replace-own-sign-in || fail "a pairing that ended early was reported as done"
stays_shut "after a pairing in the place of an earlier link"
env_drop kcbeta Test__Fail
kcbeta-owner --forget-same-server > /dev/null 2>&1 || fail "the link could not be removed"
! join || fail "a run without the word joined"
own_door "after root removed the link"
without_the_earlier "after root removed the link" 'no longer counts as one of this server'
# With the setting off no pairing was under way, whatever the mark says: a link stays as it is.
for begun in link-none link-before; do
  held_link false
  echo "own $begun" > /etc/kcbeta/own-door-closed
  ! join || fail "a run without the word joined"
  own_door "with the mark $begun and the setting off" 1
  grep -q 'holds a connection with kcalpha (answer of the house: ended)' "$out/join.log" || fail "root is not told of the connection"
  ! grep -q 'it had before' "$out/join.log" || fail "root is told more of the connection than is known"
done
# A release that does not say whether it holds a link: with the switch, and after a killed run also without it, nothing changes.
row() { sql kcbeta "SELECT coalesce(string_agg(secret || attested || unfinished, ','), 'none') FROM house_link"; }
refused_unchanged() { # <when> [the switch]
  local env link mark began status=0
  env="$(beta_env)" link="$(row)" mark="$(cat /etc/kcbeta/own-door-closed 2>/dev/null || echo none)" began="$(starts kcbeta)"
  join "${@:2}" || status=$?
  expect "$status" 3 "$1"
  grep -q 'First install the new version of kcbeta' "$out/join.log" || fail "root is not told to install the new version: $1"
  expect "$(beta_env)" "$env" "the settings, $1"
  expect "$(row)" "$link" "the link, $1"
  expect "$(beta_owner)" own "the owner, $1"
  expect "$(cat /etc/kcbeta/own-door-closed 2>/dev/null || echo none)" "$mark" "the mark, $1"
  expect "$(starts kcbeta)" "$began" "the service, $1"
}
env_line kcbeta Test__Old=house-link-held
for unfinished in true false; do
  held_link "$unfinished"
  refused_unchanged "a release without the word (unfinished: $unfinished)" --replace-own-sign-in
  for begun in "" " link-none" " link-before"; do
    killed_run "own$begun"
    refused_unchanged "a release without the word after a killed run, own$begun" --replace-own-sign-in
    refused_unchanged "a release without the word or the switch after a killed run, own$begun"
    grep -q 'stays closed' "$out/join.log" || fail "root is not told that the app is still closed"
  done
  rm /etc/kcbeta/own-door-closed
  env_drop kcbeta House__SignIn
done
echo own > /etc/kcbeta/own-door-closed
systemctl stop kcbeta
refused_unchanged "a release without the word, killed before the setting"
! systemctl is-active --quiet kcbeta || fail "a refused run started the service"
grep -q 'systemctl start kcbeta' "$out/join.log" || fail "root is not told how the app runs until then"
rm /etc/kcbeta/own-door-closed
systemctl start kcbeta
status=0; join || status=$?
expect "$status" 3 "a release without the word, no switch and no killed run"
grep -q 'has an owner with a password of their own' "$out/join.log" || fail "refused for another reason"
# What root is told can be done: the new version goes in while the app is closed by a killed run, and the next run opens the door.
killed_run "own link-none"
held_link true
before="$(readlink -f /opt/kcbeta/current)"
cp -p /opt/kcbeta/previous "$out/previous.aside" 2>/dev/null || rm -f "$out/previous.aside"
release kcbeta says "$v2"
systemctl stop kcbeta
systemctl reset-failed kcbeta 2>/dev/null || true
kcbeta-install-release "$out/kcbeta-says.tar.gz" "$(cat "$out/kcbeta-says.sum")" > "$out/says.log" 2>&1 \
  || { cat "$out/says.log" >&2; fail "the new version of an app closed by a killed run"; }
expect "$(cat /etc/kcbeta/own-door-closed)" "own link-none" "the mark after the install"
at_house || fail "the install opened the own door"
env_drop kcbeta Test__Old
! join || fail "a run without the word joined"
own_door "with the new version"
# Rolled back after another killed run: the version is there already, so the way to it is the rollback.
killed_run "own link-none"
held_link true
env_line kcbeta Test__Old=house-link-held
kcbeta-install-release --rollback > "$out/says.log" 2>&1 || { cat "$out/says.log" >&2; fail "a rollback of an app closed by a killed run"; }
refused_unchanged "after a rollback to a release without the word"
grep -q 'kcbeta-install-release --rollback goes to it' "$out/join.log" || fail "root is not told the way to the version that was there"
kcbeta-install-release --rollback > "$out/says.log" 2>&1 || { cat "$out/says.log" >&2; fail "the rollback to the new version"; }
expect "$(readlink -f /opt/kcbeta/current)" /opt/kcbeta/releases/kcbeta-says "the version that was there"
env_drop kcbeta Test__Old
! join || fail "a run without the word joined"
own_door "with the new version again"
kcbeta-install-release --rollback > "$out/says.log" 2>&1 || { cat "$out/says.log" >&2; fail "back to the release before"; }
expect "$(readlink -f /opt/kcbeta/current)" "$before" "the release as before"
rm -r /opt/kcbeta/releases/kcbeta-says
rm -f /opt/kcbeta/previous
[[ ! -e "$out/previous.aside" ]] || cp -p "$out/previous.aside" /opt/kcbeta/previous
# The new link took the place of the one from before and was removed again: root hears that no connection is left.
held_link false
env_line kcbeta Test__Fail=link-to-house-dropped
! join --replace-own-sign-in || fail "a pairing that ended early was reported as done"
own_door "after a pairing that was removed again"
without_the_earlier "after a pairing that was removed again" 'before the pairing is gone'
env_drop kcbeta Test__Fail
# The service does not start again: the mark stays until it runs, and the next run starts it.
touch /opt/kcbeta/current/api/BROKEN
! join --replace-own-sign-in || fail "joined an app that does not start"
! at_house || fail "the setting stayed on"
[[ -e /etc/kcbeta/own-door-closed ]] || fail "the mark went before the service ran"
rm /opt/kcbeta/current/api/BROKEN
systemctl stop kcbeta
! join || fail "a run without the word joined"
own_door "after a service that did not start"
sql kcbeta "DELETE FROM house_link"
# An app that cannot tell its state: root hears that it is still closed.
killed_run
env_line kcbeta Test__Old=way-back
! join || fail "went on without the state"
grep -q 'this run changed nothing' "$out/join.log" || fail "root is not told that this run changed nothing"
grep -q 'stays closed' "$out/join.log" || fail "root is not told that the app is still closed"
env_drop kcbeta Test__Old
killed_run
status=0; join || status=$?
expect "$status" 3 "the run without the word after a killed one"
own_door "after a killed run, without the word"
! grep -q 'removes that owner' "$out/join.log" || fail "root is told to remove an owner whose door opens again"
killed_run
env_line kcbeta Test__Fail=link-to-house
! join --replace-own-sign-in || fail "a failed pairing after a killed run was reported as done"
own_door "after a killed run and a failed pairing"
env_drop kcbeta Test__Fail
killed_run
systemctl stop kcalpha
! join --replace-own-sign-in || fail "joined to a house that does not run"
own_door "after a killed run, without the house"
# Killed after the service stopped and before the setting: the next run starts the app again.
echo own > /etc/kcbeta/own-door-closed
systemctl stop kcbeta
! join --replace-own-sign-in || fail "joined to a house that does not run"
own_door "after a run killed before the setting, without the house"
systemctl start kcalpha
for _ in $(seq 30); do [[ "$(web kcalpha /health)" != 200 ]] || break; sleep 1; done
# The same without that mark, as after a backup from before the house: the door was closed before the run and stays so.
env_drop kcbeta House__SignIn
env_line kcbeta House__SignIn=true
status=0; join || status=$?
expect "$status" 3 "a closed app with an owner of its own, without the word"
grep -q 'kcbeta-join-house --replace-own-sign-in' "$out/join.log" || fail "root is not told how to go on"
env_line kcbeta Test__Fail=link-to-house
! join --replace-own-sign-in || fail "a failed pairing of a closed app was reported as done"
at_house || fail "a door that was closed before the run was opened"
grep -q 'kcbeta-join-house --replace-own-sign-in again' "$out/join.log" || fail "root does not read how to go on"
env_drop kcbeta Test__Fail
joined "a closed app with an owner of its own" --replace-own-sign-in
expect "$(beta_owner)" house "the owner of the closed app after joining"
kcbeta-way-back --confirm > "$out/way-back.log" 2>&1 || { cat "$out/way-back.log" >&2; fail "the way back"; }
sql kcbeta "INSERT INTO app_owner VALUES ('own')"
joined "an app with a password of its own" --replace-own-sign-in
expect "$(beta_owner)" house "the owner after joining"
[[ ! -e /etc/kcbeta/own-door-closed ]] || fail "the mark of a running join stayed after it"
expect "$(paired_apps)" 1 "one link at the house"
at_house || fail "the setting is off after joining"
expect "$(web kcbeta /health)" 200 "the joined app"
grep -q 'no longer count from now on' "$out/join.log" || fail "root is not told that the password no longer counts"
joined "the same words on a joined app" --replace-own-sign-in
grep -q 'Already joined' "$out/join.log" || fail "a joined app was joined again"
systemctl reset-failed kcbeta 2>/dev/null || true
kcbeta-way-back --confirm > "$out/way-back.log" 2>&1 || { cat "$out/way-back.log" >&2; fail "the way back after joining"; }
env_drop kcbeta House__SignIn
sql kcalpha "DELETE FROM app_link; DELETE FROM app_owner"

step "a pairing that ends after the house stored it leaves the app closed, and the next run replaces the half link"
for _ in $(seq 30); do [[ "$(web kcalpha /health)" != 200 ]] || break; sleep 1; done
env_line kcbeta Test__Fail=link-to-house-late
! join || fail "a pairing that ended early was reported as done"
expect "$(paired_apps)" 1 "the link at the house"
expect "$(beta_link)" none "the link at the app"
at_house || fail "the app is open although it was not paired"
grep -q 'kcbeta-join-house again' "$out/join.log" || fail "root does not read how to go on"
grep -q 'kcbeta-way-back' "$out/join.log" || fail "root does not read the way out"
env_drop kcbeta Test__Fail
half="$(sql kcalpha "SELECT hash FROM app_link WHERE app = 'kcbeta'")"
joined "the second run did not go on"
expect "$(paired_apps)" 1 "one link at the house"
[[ "$(sql kcalpha "SELECT hash FROM app_link WHERE app = 'kcbeta'")" != "$half" ]] || fail "the half link is still the one that holds"
expect "$(beta_owner)" house "the owner after joining"
grep -q 'has no owner yet' "$out/join.log" || fail "root is not told that the house has no owner"
! grep -q 'kcsecret-' "$out/join.log" || fail "the code was printed"
expect "$(web kcbeta /health)" 200 "the joined app"

step "joining again changes nothing while the house confirms the link, and pairs anew when it ended it"
sql kcalpha "INSERT INTO app_owner VALUES ('own')"
untouched="$(beta_env)" link="$(beta_link)" began="$(starts kcbeta)"
joined "a second run on a joined app"
grep -q 'Already joined' "$out/join.log" || fail "root is not told that nothing was to do"
! grep -q 'has no owner yet' "$out/join.log" || fail "an owner of the house is not seen"
expect "$(beta_env)" "$untouched" "the settings after a second run"
expect "$(beta_link)" "$link" "the link after a second run"
expect "$(starts kcbeta)" "$began" "the service after a second run"
sql kcalpha "UPDATE app_link SET revoked = true"
joined "a run after the house ended the link"
! grep -q 'Already joined' "$out/join.log" || fail "an ended link was reported as joined"
expect "$(paired_apps)" 1 "the new link at the house"
[[ "$(beta_link)" != "$link" ]] || fail "the app holds the ended link"

step "another app that uses the address keeps its link, and the app stays closed"
sql kcalpha "UPDATE app_link SET revoked = true; INSERT INTO app_link VALUES ('kcother', false, 'https://kcbeta.local', NULL, 'other')"
! join || fail "joined in the place of another app"
grep -q 'offered no pairing' "$out/join.log" || fail "refused for another reason"
expect "$(sql kcalpha "SELECT string_agg(app || hash, ',') FROM app_link WHERE NOT revoked")" kcotherother "the link of the other app"
at_house || fail "the app was opened"
sql kcalpha "DELETE FROM app_link WHERE app = 'kcother'"
joined "after the other app is gone"

step "the way back leads out of a joined app, and joining works again after it"
kcbeta-way-back --confirm > "$out/way-back.log" 2>&1 || { cat "$out/way-back.log" >&2; fail "the way back of a joined app"; }
! at_house || fail "the setting stayed on"
expect "$(beta_owner)" none "the owner after the way back"
expect "$(beta_link)" none "the link after the way back"
joined "after a way back"
expect "$(beta_owner)" house "the owner after joining again"

step "the window of the house: --check changes nothing, a house that refuses it gets everything back, on, twice, off"
# Everything a window touches; the order of the lines of a settings file is not part of it.
window_files() {
  sort /etc/kcalpha/kcalpha.env; sort /etc/kcbeta/kcbeta.env
  ls /etc/caddy/sites /etc/kcalpha /etc/systemd/system/kcbeta.service.d 2>/dev/null || true
  getfacl -cp /run/kcalpha /run/kcbeta
}
window() { kcalpha-frame "$@" > "$out/window.log" 2>&1; }
window_failed() { cat "$out/window.log" >&2; fail "$1"; }
at_window() { curl -sk --max-time 10 --resolve "kcwindow.local:443:$1" -o "$out/body" -w '%{http_code}' "https://kcwindow.local$2"; }
house_reaches_app() { runuser -u kcalpha -- curl -fs --unix-socket /run/kcbeta/api.sock http://x/health >/dev/null 2>&1; }
[[ -x /usr/local/sbin/kcalpha-frame && ! -e /usr/local/sbin/kcbeta-frame ]] || fail "the command is not where it belongs"
files="$(window_files)" began="$(starts kcalpha) $(starts kcbeta)"
window --check --on kcwindow.local kcbeta || window_failed "check mode"
grep -q '^would: set Alpha__Frame__Enabled=true' "$out/window.log" || window_failed "check mode does not announce the settings"
! grep -q '^change: ' "$out/window.log" || window_failed "check mode changed something"
expect "$(window_files) $(starts kcalpha) $(starts kcbeta)" "$files $began" "check mode"
! window --on kcbeta.local kcbeta || fail "the window took the host of an app"
expect "$(window_files)" "$files" "a refused host"
# The stand-in house does not start its window without ServerPreview, which the command does not set.
! window --on kcwindow.local kcbeta || fail "a house that refuses the window was reported as done"
grep -q 'not ready for the server mode' "$out/window.log" || window_failed "the message of the house is not shown"
grep -q 'Everything is taken back' "$out/window.log" || window_failed "root is not told that everything is taken back"
expect "$(window_files)" "$files" "after a house that refused the window"
expect "$(web kcalpha /health) $(web kcbeta /health)" "200 200" "the apps after a house that refused the window"
! house_reaches_app || fail "the house kept its way to the app's socket"
env_line kcalpha Alpha__Frame__ServerPreview=true
systemctl restart kcalpha
healthy_house() { for _ in $(seq 30); do [[ "$(web kcalpha /health)" != 200 ]] || return 0; sleep 1; done; fail "the house is not healthy"; }
healthy_house
files="$(window_files)"
window --on kcwindow.local kcbeta || window_failed "the window was not switched on"
sleep 2
expect "$(at_window 127.0.0.1 /apps/Ratio/hello)" 200 "a request through the window"
expect "$(cat "$out/body")" "reached /hello" "the window reaches the app's socket"
expect "$(at_window "$own" /apps/Ratio/hello)" 403 "the window from another address"
expect "$(at_window 127.0.0.1 /mcp)" 403 "a blocked path of the house at the window"
expect "$(web kcalpha /hello)" 200 "the house beside the window"
expect "$(cat "$out/body")" "reached /hello" "the house's own host reaches the house"
curl -sk --max-time 10 --resolve kcwindow.local:443:127.0.0.1 -D "$out/headers" -o /dev/null https://kcwindow.local/
grep -qi '^strict-transport-security: max-age=31536000' "$out/headers" || fail "no Strict-Transport-Security at the window"
grep -qx 'Beta__Hosting__FrameOrigins__0=https://kcwindow.local' /etc/kcbeta/kcbeta.env || fail "the app does not know the window"
on_files="$(window_files)" began="$(starts kcalpha) $(starts kcbeta)"
window --on kcwindow.local kcbeta || window_failed "switching on twice"
! grep -q '^change: ' "$out/window.log" || window_failed "the second run changed something"
expect "$(window_files) $(starts kcalpha) $(starts kcbeta)" "$on_files $began" "switching on twice"
! window --on other.local kcbeta || fail "a window that is on took another name"
bash "$scripts/setup.sh" "$here/kcalpha.conf" kcalpha.local > "$out/window-setup.log" 2>&1 || fail "setup beside the window"
expect "$(at_window 127.0.0.1 /apps/Ratio/hello)" 200 "the window after another setup"
window --off || window_failed "the window was not switched off"
expect "$(window_files)" "$files" "after --off"
! house_reaches_app || fail "the house kept its way to the app's socket after --off"
expect "$(web kcalpha /health) $(web kcbeta /health)" "200 200" "the apps after --off"

step "the window takes an app these scripts did not set up: a unit of another name, no server.conf, Caddy in its group"
useradd --system --home-dir /var/lib/kcown --shell /usr/sbin/nologin kcown
groupadd --system kcown-proxy
usermod -aG kcown-proxy caddy
install -d -o kcown -g kcown -m 0700 /var/lib/kcown
install -d -m 0755 /etc/kcown /opt/kcown/releases /etc/systemd/system/kcown-api.service.d
sql postgres "CREATE ROLE kcown LOGIN"
sql postgres "CREATE DATABASE kcown OWNER kcown TEMPLATE template0"
RELEASE_WORDS="owner-mark pairing owner-handover" release kcown v1 "$v1"
tar -C /opt/kcown/releases --no-same-owner -xzf "$out/kcown-v1.tar.gz"
ln -s /opt/kcown/releases/kcown-v1 /opt/kcown/current
# The archive has the rights of this run; the service reads its release.
chmod -R go+rX /opt/kcown
printf 'Own__Setting=1\n' > /etc/kcown/kcown.env
chown root:kcown /etc/kcown/kcown.env
chmod 0640 /etc/kcown/kcown.env
printf 'kcown.local\n' > /etc/kcown/host
printf '127.0.0.1 localhost\n127.0.0.1 kcalpha.local\n' > /etc/kcown/hosts
chmod 0644 /etc/kcown/host /etc/kcown/hosts
cat > /etc/systemd/system/kcown-api.service << 'UNIT'
[Service]
User=kcown
Group=kcown-proxy
SupplementaryGroups=kcown
WorkingDirectory=/opt/kcown/current/api
EnvironmentFile=/etc/kcown/kcown.env
Environment=HOME=/var/lib/kcown
Environment=Urls=http://unix:/run/kcown/api.sock
RuntimeDirectory=kcown
RuntimeDirectoryMode=0750
ExecStart=/usr/bin/python3 /opt/kcown/current/api/app.py
UMask=0077
NoNewPrivileges=yes
ProtectSystem=strict
RestrictSUIDSGID=yes
CapabilityBoundingSet=
SystemCallFilter=@system-service
SystemCallErrorNumber=EPERM
ReadWritePaths=/var/lib/kcown
UNIT
# A drop-in of the app itself, which stays. With the file break the service does not start once it knows a window.
cat > /etc/systemd/system/kcown-api.service.d/house.conf << 'UNIT'
[Service]
BindReadOnlyPaths=/etc/kcown/hosts:/etc/hosts
ExecStartPre=/bin/sh -c '[ ! -e /etc/kcown/break ] || [ -z "$$Own__Hosting__FrameOrigins__0" ]'
UNIT
cat > /usr/local/sbin/kcown-owner << 'OWNER'
#!/usr/bin/env bash
case "${1:-}" in --move-state | --link-to-house) ;; *) echo "Usage" >&2; exit 2 ;; esac
exec systemd-run --quiet --wait --pipe --collect --unit="kc-command-kcown-$$" --uid=kcown --gid=kcown \
  --property=EnvironmentFile=/etc/kcown/kcown.env --property=BindReadOnlyPaths=/etc/kcown/hosts:/etc/hosts --setenv=HOME=/var/lib/kcown \
  /usr/bin/python3 /opt/kcown/current/api/app.py "$@"
OWNER
chmod 0755 /usr/local/sbin/kcown-owner
systemctl daemon-reload
systemctl start kcown-api
opens() { runuser -u "$1" -- curl -fs --max-time 5 --unix-socket /run/kcown/api.sock http://kcown.local/health >/dev/null 2>&1; } # <user>
own_opens() { for _ in $(seq 30); do ! opens caddy || return 0; sleep 1; done; fail "Caddy does not reach the app: $1"; }
own_opens "before the window"
kcalpha-owner --pair-offer kcown --return-origin https://kcown.local | kcown-owner --link-to-house > "$out/pair-own.log" 2>&1 \
  || { cat "$out/pair-own.log" >&2; fail "the app was not paired"; }
all_files() {
  window_files
  sort /etc/kcown/kcown.env
  stat -c '%n %U %G %a' /etc/kcown/* /etc/systemd/system/kcown-api.service.d/* /run/kcown /run/kcown/api.sock
  getfacl -cp /run/kcown /run/kcown/api.sock
}
all_starts() { echo "$(starts kcalpha) $(starts kcbeta) $(starts kcown-api)"; }
! opens kcalpha || fail "the house reaches the app before the window"
files="$(all_files)" began="$(all_starts)"
own_refused() { # <words of the answer> <what>
  ! window --on kcwindow.local kcbeta kcown || fail "accepted: $2"
  grep -q -- "$1" "$out/window.log" || window_failed "refused for another reason: $2"
}
own_refused 'kcown is not set up' "an app without a file"
printf 'APP=kcown\nHOUSE_APP=kcalpha\nHEALTH_PATH=/health\nFRAME_NAME=Own\nFRAME_ORIGIN_SETTING=Own__Hosting__FrameOrigins__0\nUNIT=kcown/api\n' > /etc/kcown/frame.conf
chmod 0644 /etc/kcown/frame.conf
own_refused 'needs UNIT' "a unit name that is none"
sed -i 's|^UNIT=.*|UNIT=kcown-api|' /etc/kcown/frame.conf
own_refused 'is not joined' "an app that did not move its sign-in"
sql kcown "INSERT INTO app_move VALUES ('11111111-1111-1111-1111-111111111111', true)"
sql kcalpha "UPDATE app_link SET revoked = true WHERE app = 'kcown'"
own_refused 'is not joined' "a link the house ended"
sql kcalpha "UPDATE app_link SET revoked = false WHERE app = 'kcown'"
! window --on kcown.local kcbeta kcown || fail "the window took the host of the app"
expect "$(all_files | grep -v '^/etc/kcown/frame.conf ') $(all_starts)" "$files $began" "after the refusals"
files="$(all_files)"
window --check --on kcwindow.local kcbeta kcown || window_failed "check mode"
grep -q '^would: write /etc/systemd/system/kcown-api.service.d/window.conf' "$out/window.log" || window_failed "check mode does not announce the drop-in"
grep -q '^would: restart kcown-api.service' "$out/window.log" || window_failed "check mode does not announce the restart"
! grep -q '^change: ' "$out/window.log" || window_failed "check mode changed something"
expect "$(all_files) $(all_starts)" "$files $began" "check mode"

touch /etc/kcown/break
! window --on kcwindow.local kcbeta kcown || fail "an app that does not start with the window was reported as done"
rm /etc/kcown/break
grep -q 'kcown does not get healthy with the window' "$out/window.log" || window_failed "refused for another reason than the app"
grep -q 'Everything is taken back' "$out/window.log" || window_failed "root is not told that everything is taken back"
expect "$(all_files)" "$files" "after an app that did not start with the window"
own_opens "after the way back"
! opens kcalpha || fail "the house kept its way to the socket after the way back"
expect "$(web kcalpha /health) $(web kcbeta /health)" "200 200" "the others after the way back"

window --on kcwindow.local kcbeta kcown || window_failed "the window was not switched on"
sleep 2
in_the_window() { # <when>
  expect "$(at_window 127.0.0.1 /apps/Own/hello)" 200 "the app in the window $1"
  expect "$(cat "$out/body")" "reached /hello" "the window reaches the app's socket $1"
  opens kcalpha || fail "the house does not reach the socket $1"
  opens caddy || fail "Caddy lost its way to the socket $1"
  ! opens kcbeta || fail "another app reaches the socket $1"
  ! opens nobody || fail "any user reaches the socket $1"
}
in_the_window "after --on"
expect "$(at_window 127.0.0.1 /apps/Ratio/hello)" 200 "the other app in the window"
grep -qx 'Own__Hosting__FrameOrigins__0=https://kcwindow.local' /etc/kcown/kcown.env || fail "the app does not know the window"
systemctl restart kcown-api
own_opens "after a restart"
in_the_window "after a restart"
on_files="$(all_files)" began="$(all_starts)"
window --on kcwindow.local kcbeta kcown || window_failed "switching on twice"
! grep -q '^change: ' "$out/window.log" || window_failed "the second run changed something"
expect "$(all_files) $(all_starts)" "$on_files $began" "switching on twice"
[[ ! -e /etc/kcown/server.conf && ! -e /etc/systemd/system/kcown.service.d ]] || fail "something was written under the name of the app"
mv /etc/kcown/frame.conf "$out/frame.conf"
! window --off || fail "switched off without knowing the unit"
grep -q 'nothing was changed' "$out/window.log" || window_failed "--off without the file of the app"
mv "$out/frame.conf" /etc/kcown/frame.conf
expect "$(all_files) $(all_starts)" "$on_files $began" "a refused --off"
window --check --off || window_failed "check mode of --off"
expect "$(all_files) $(all_starts)" "$on_files $began" "check mode of --off"
window --off || window_failed "the window was not switched off"
expect "$(all_files)" "$files" "after --off"
own_opens "after --off"
! opens kcalpha || fail "the house kept its way to the socket after --off"
expect "$(web kcalpha /health) $(web kcbeta /health)" "200 200" "the others after --off"

step "an app these scripts did not set up can be the other app of a connection: its frame.conf holds the values, its site answers 404"
{ sed 's|^CONNECTS_TO=.*|& kcown=/connect|' "$here/kcbeta.conf"; echo; echo "CONNECT_QUESTION_kcown=May kcbeta use kcown's tools?"; } > "$out/moved/app.conf"
bash "$scripts/setup.sh" "$out/moved/app.conf" kcbeta.local > "$out/own-partner.log" 2>&1 || { cat "$out/own-partner.log" >&2; fail "setup with the app as the other one"; }
sed -i 's/--move-state | --link-to-house)/--move-state | --link-to-house | --app-token)/' /usr/local/sbin/kcown-owner
sed -i 's/^RELEASE_COMMANDS=.*/& connections/' /opt/kcown/current/deploy/app.conf
# own_site <the rule for the path, or empty>
own_site() {
  printf 'kcown.local {\n%b\treverse_proxy unix//run/kcown/api.sock {\n\t\theader_up X-Forwarded-For {remote_host}\n\t}\n}\n' "$1" > /etc/caddy/sites/kcown.caddy
  caddy validate --config /etc/caddy/Caddyfile --adapter caddyfile >/dev/null && systemctl reload caddy
  sleep 1
}
own_rule='\t@elsewhere {\n\t\tpath /connect /connect/*\n\t\tnot remote_ip 127.0.0.0/8 ::1\n\t}\n\thandle @elsewhere {\n\t\trespond 404\n\t}\n'
own_issued() { kcown-owner --app-token status kcbeta | sed -n 's/^state=//p'; }
own_stored() { sql kcbeta "SELECT count(*) FROM app_connection WHERE app = 'kcown'"; }
own_connect() { kcbeta-connect kcown "$@" > "$out/connect.log" 2>&1; }
# Caddy is in the group of the socket only after a start.
systemctl restart caddy
own_site "$own_rule"
own_connection_files() { cat /etc/kcown/kcown.env /etc/kcbeta/kcbeta.env /etc/kcbeta/same-server-names /etc/kcbeta/hosts | sha256sum; }
# The restores above wrote a no for every app this one could be connected to.
sql kcbeta "DELETE FROM app_refusal WHERE app = 'kcown'"
untouched="$(own_connection_files)"
! own_connect --answer yes || fail "connected although frame.conf does not name the switch"
grep -q 'SAME_MACHINE_SWITCH in /etc/kcown/frame.conf' "$out/connect.log" || { cat "$out/connect.log" >&2; fail "the message does not name the missing line"; }
expect "$(own_issued) $(own_connection_files)" "none $untouched" "a refused run"
printf 'SAME_SERVER_PATHS=/connect\nSAME_MACHINE_SWITCH=Alpha__Mcp__AllowFromSameMachine\n' >> /etc/kcown/frame.conf
own_site ""
! own_connect --answer yes || fail "connected although the site does not close the path"
grep -q 'instead of 404' "$out/connect.log" || { cat "$out/connect.log" >&2; fail "refused for another reason than the site"; }
expect "$(own_issued) $(own_connection_files)" "none $untouched" "a refused run without the rule of the site"
# The app itself answers 404 while it is closed: the open site shows only once the app lets programs in.
env_line kcown Test__Closed=404
systemctl restart kcown-api
own_opens "with another answer of the closed path"
! own_connect --answer yes || fail "connected although other computers reach the path"
grep -q 'was ended' "$out/connect.log" || { cat "$out/connect.log" >&2; fail "root is not told that the access was ended"; }
expect "$(own_issued)" revoked "the access after the open site"
grep -qx 'Alpha__Mcp__AllowFromSameMachine=false' /etc/kcown/kcown.env || fail "the switch stayed on"
own_site "$own_rule"
own_connect --answer yes --again || { cat "$out/connect.log" >&2; fail "not connected with the app"; }
expect "$(own_issued) $(own_stored)" "active 1" "the connection with the app"
! grep -q 'kcsecret-' "$out/connect.log" || fail "the secret was printed"
[[ ! -e /etc/kcown/server.conf && ! -e /etc/systemd/system/kcown.service ]] || fail "something was written under the name of the app"
sql kcbeta "UPDATE app_connection SET expires = now() + interval '10 days' WHERE app = 'kcown'"
before="$(sql kcbeta "SELECT md5(secret) FROM app_connection WHERE app = 'kcown'")"
run_timer || true # the connection with kcalpha is not the matter here
[[ "$(sql kcbeta "SELECT md5(secret) FROM app_connection WHERE app = 'kcown'")" != "$before" ]] || fail "the secret of the app was not renewed"
own_connect --answer no || { cat "$out/connect.log" >&2; fail "the no to the app"; }
expect "$(own_issued) $(own_stored)" "revoked 0" "after the no"
status=0; own_connect --answer yes || status=$?
expect "$status" 3 "a yes after the no, without --again"
# As before for the steps that follow.
sed -i '/^kcown\.local$/d' /etc/kcbeta/same-server-names
env_drop kcbeta 'Beta__Hosting__SameMachineHosts__[0-9]*=kcown'
rm /etc/caddy/sites/kcown.caddy
systemctl reload caddy
bash "$scripts/setup.sh" "$here/kcbeta.conf" kcbeta.local > "$out/own-partner.log" 2>&1 || fail "setup without the app"
systemctl restart kcbeta
for _ in $(seq 30); do [[ "$(web kcbeta /health)" != 200 ]] || break; sleep 1; done
systemctl stop kcown-api
sql kcalpha "DELETE FROM app_link WHERE app = 'kcown'"

step "an app that leaves the house loses its access and frame origin"
window --on kcwindow.local kcbeta || window_failed "the window was not switched on again"
systemctl reset-failed kcbeta 2>/dev/null || true
kcbeta-way-back --confirm > "$out/way-back.log" 2>&1 || { cat "$out/way-back.log" >&2; fail "the way back beside the window"; }
! grep -q 'FrameOrigins' /etc/kcbeta/kcbeta.env || fail "the frame origin stayed"
! house_reaches_app || fail "the house kept its way to the socket of an app that left"
window --off || window_failed "the window without the app was not switched off"
env_drop kcalpha Alpha__Frame__ServerPreview
systemctl restart kcalpha
healthy_house
joined "after the window"

step "a joined app changes to a release that lists way-back, and back, and the setting stays"
before="$(readlink -f /opt/kcbeta/current)"
cp -p /opt/kcbeta/previous "$out/previous.aside" 2>/dev/null || rm -f "$out/previous.aside"
RELEASE_WORDS="pairing way-back" release kcbeta knows "$v2"
kcbeta-install-release "$out/kcbeta-knows.tar.gz" "$(cat "$out/kcbeta-knows.sum")" > "$out/knows.log" 2>&1 \
  || { cat "$out/knows.log" >&2; fail "an install on a joined app"; }
expect "$(readlink -f /opt/kcbeta/current)" /opt/kcbeta/releases/kcbeta-knows "the release after the install"
at_house || fail "the install turned the setting off"
kcbeta-install-release --rollback > "$out/knows.log" 2>&1 || { cat "$out/knows.log" >&2; fail "the rollback of a joined app"; }
expect "$(readlink -f /opt/kcbeta/current)" "$before" "the release after the rollback"
at_house || fail "the rollback turned the setting off"
expect "$(beta_owner)" house "the owner after the rollback"
expect "$(web kcbeta /health)" 200 "the app after the rollback"
rm -r /opt/kcbeta/releases/kcbeta-knows
rm -f /opt/kcbeta/previous
[[ ! -e "$out/previous.aside" ]] || cp -p "$out/previous.aside" /opt/kcbeta/previous
systemctl reset-failed kcbeta 2>/dev/null || true
kcbeta-way-back --confirm > "$out/way-back.log" 2>&1 || fail "the last way back"
env_drop kcbeta House__SignIn
sql kcalpha "DELETE FROM app_link; DELETE FROM app_owner"

# Checked to the end of the run, so one run shows every case that does not hold.
gaps=""
gap() { echo "DOES NOT HOLD: $*" >&2; gaps+="$*; "; }
healthy_alpha() { for _ in $(seq 30); do [[ "$(web kcalpha /health)" != 200 ]] || return 0; sleep 1; done; return 1; }
# interrupt_at <verb> <command...>: the command of kcalpha, or of the app hanging_app names, with that verb hangs; then Ctrl-C reaches the
# script and its children.
hanging_app=kcalpha
interrupt_at() {
  rm -f /var/lib/$hanging_app/hanging
  env_line "$hanging_app" "Test__Hang=$1"
  set -m
  KC_COMMAND_SECONDS=40 "${@:2}" > "$out/interrupt.log" 2>&1 &
  local job=$!
  set +m
  for _ in $(seq 300); do [[ ! -s /var/lib/$hanging_app/hanging ]] || break; sleep 0.2; done
  [[ -s /var/lib/$hanging_app/hanging ]] || { cat "$out/interrupt.log" >&2; fail "$1 was not reached"; }
  env_drop "$hanging_app" Test__Hang
  kill -INT -- "-$job"
  wait "$job" || true
  ! systemctl is-active --quiet "$(cat /var/lib/$hanging_app/hanging)" \
    && [[ "$(systemctl show -p ActiveState --value "$(cat /var/lib/$hanging_app/hanging)")" != activating ]] \
    || gap "the command $1 goes on after its script was interrupted"
  systemctl stop "$(cat /var/lib/$hanging_app/hanging)" 2>/dev/null || true
}

step "the move of a sign-in: --check says ready and changes nothing"
[[ ! -e /usr/local/sbin/kcalpha-move-sign-in && -x /usr/local/sbin/kcbeta-move-sign-in ]] || fail "the command is not where it belongs"
pair > "$out/move-pair.log" 2>&1 || { cat "$out/move-pair.log" >&2; fail "pairing before the move"; }
sql kcbeta "INSERT INTO app_owner VALUES ('own')"
root_file=/etc/kcbeta/sign-in-at-house
: > "$out/move-all.log"
move() { # [--check] ; in a process group of its own, so that a cut ends the whole run and nothing else
  local status=0
  setsid -w kcbeta-move-sign-in "$@" > "$out/move.log" 2>&1 || status=$?
  cat "$out/move.log" >> "$out/move-all.log"
  return "$status"
}
# From the database: the owner command does not ask a release that does not list the words of the move.
move_state() { sql kcbeta "SELECT coalesce((SELECT CASE WHEN done THEN 'moved' ELSE 'running' END FROM app_move), 'none')"; }
accounts() { sql kcalpha "SELECT count(*) FROM house_account"; }
kept() { find "/var/backups/kc/$1" -name "$1-pre-deploy-*.dump.age" | wc -l; }
# At most one door: the app takes a sign-in only while no move is on record, the house only with an account.
one_door() { [[ "$(move_state)" != none || "$(accounts)" == 0 ]] || fail "$1: the app and the house both take a sign-in"; }
moved() { expect "$(move_state) $(accounts)" "moved 1" "$1"; [[ -f "$root_file" ]] || fail "$1: no file of root"; one_door "$1"; }
not_begun() { expect "$(move_state) $(accounts)" "none 0" "$1"; [[ ! -e "$root_file" ]] || fail "$1: a file of root"; }
start_afresh() {
  rm -f "$root_file"
  sql kcbeta "DELETE FROM app_move"
  sql kcalpha "DELETE FROM house_account; DELETE FROM house_closed"
}
refused_move() { # <what> <words of the reason>
  local before
  before="$(kept kcbeta) $(kept kcalpha)"
  ! move || fail "$1: the move was reported as done"
  grep -q -- "$2" "$out/move.log" || { cat "$out/move.log" >&2; fail "$1: refused for another reason"; }
  expect "$(kept kcbeta) $(kept kcalpha)" "$before" "$1: a backup was made"
  not_begun "$1"
}
before="$(kept kcbeta) $(kept kcalpha) $(starts kcbeta) $(starts kcalpha)"
move --check || { cat "$out/move.log" >&2; fail "the dry run of the move"; }
grep -q '^Ready: ' "$out/move.log" || fail "the dry run does not say ready"
! grep -q '^change: ' "$out/move.log" || fail "the dry run changed something"
grep -q 'signed in to kcbeta is signed out once' "$out/move.log" || fail "the dry run does not say that everyone is signed out"
grep -q 'password.*then count at kcalpha, no longer in kcbeta' "$out/move.log" || fail "the dry run does not say where the password counts"
grep -q 'Passkeys stay in kcbeta' "$out/move.log" || fail "the dry run does not say where passkeys stay"
expect "$(kept kcbeta) $(kept kcalpha) $(starts kcbeta) $(starts kcalpha)" "$before" "backups and services after the dry run"
not_begun "after the dry run"

step "an interrupted move leaves no command of the house running"
interrupt_at owner-import-check kcbeta-move-sign-in
not_begun "after an interrupted move"

step "an import whose caller dies is ended before the app opens again"
rm -f /var/lib/kcalpha/hanging
env_line kcalpha Test__Hang=owner-import
kcbeta-move-sign-in > "$out/orphan.log" 2>&1 &
job=$!
for _ in $(seq 300); do [[ ! -s /var/lib/kcalpha/hanging ]] || break; sleep 0.2; done
[[ -s /var/lib/kcalpha/hanging ]] || { cat "$out/orphan.log" >&2; fail "the import was not reached"; }
env_drop kcalpha Test__Hang
# The waiting systemd-run alone; the unit of the import goes on.
caller="$(pgrep -P "$job" -f -- '--owner-import$')" || fail "no waiting systemd-run of the import"
kill -KILL "$caller"
! wait "$job" || fail "a move whose import lost its caller was reported as done"
orphan="$(cat /var/lib/kcalpha/hanging)"
[[ "$(systemctl show -p ActiveState --value "$orphan")" =~ ^(inactive|failed)$ ]] || gap "the import goes on after the app is open again"
systemctl stop "$orphan" 2>/dev/null || true
not_begun "after an import that lost its caller"

step "the move refuses before it begins"
for side in kcbeta kcalpha; do
  side_conf="$(readlink -f /opt/$side/current)/deploy/app.conf"
  cp "$side_conf" "$out/app.conf.aside"
  sed -i 's/ owner-handover//' "$side_conf"
  refused_move "$side without the word" "release of $side does not list owner-handover"
  cp "$out/app.conf.aside" "$side_conf"
done
sql kcalpha "UPDATE app_link SET revoked = true"
refused_move "a link the house ended" "does not stand"
sql kcalpha "UPDATE app_link SET revoked = false"
cp -p /opt/kcbeta/previous "$out/previous.aside" 2>/dev/null || true
mkdir -p /opt/kcbeta/releases/kcbeta-nomark/deploy
printf 'RELEASE_COMMANDS=pairing\n' > /opt/kcbeta/releases/kcbeta-nomark/deploy/app.conf
echo /opt/kcbeta/releases/kcbeta-nomark > /opt/kcbeta/previous
refused_move "a rollback release without the mark" "does not list owner-mark"
# A previous release that is gone: the newest other one is judged.
echo /opt/kcbeta/releases/gone > /opt/kcbeta/previous
refused_move "a rollback release without the mark, previous gone" "does not list owner-mark"
rm -r /opt/kcbeta/releases/kcbeta-nomark /opt/kcbeta/previous
cp -p "$out/previous.aside" /opt/kcbeta/previous 2>/dev/null || true
for side in kcbeta kcalpha; do
  mv "/usr/local/sbin/$side-backup" "$out/backup.real"
  printf '#!/bin/sh\nexit 1\n' > "/usr/local/sbin/$side-backup"
  chmod 0755 "/usr/local/sbin/$side-backup"
  ! move || fail "moved without a backup of $side"
  mv "$out/backup.real" "/usr/local/sbin/$side-backup"
  grep -q "The backup of $side failed" "$out/move.log" || fail "root is not told about the backup of $side"
  not_begun "a failed backup of $side"
done
printf 'APP=kcbeta\nHOUSE_APP=kcalpha\n' > "$out/open.conf"
chmod 0666 "$out/open.conf"
! bash /usr/local/lib/kc-server/kcalpha/move-sign-in.sh "$out/open.conf" --check > "$out/move.log" 2>&1 || fail "a configuration anyone can write"
grep -q 'does not belong to root alone' "$out/move.log" || fail "the configuration: another reason"
sql kcalpha "INSERT INTO house_account VALUES ('other', 'x')"
! move --check || fail "ready for a house with an account"
grep -q 'has an account already' "$out/move.log" || fail "root is not told about the account"
start_afresh
for side in kcbeta kcalpha; do
  touch "/etc/$side/restore-pending"
  refused_move "an unfinished restore of $side by its own name" "A restore of $side is unfinished"
  rm "/etc/$side/restore-pending"
done

step "the whole move, run from the house's scripts with a configuration of two lines; nothing of the message is seen"
printf 'APP=kcbeta\nHOUSE_APP=kcalpha\n' > "$out/giver.conf"
env_line kcalpha Test__Slow=owner-import
printf 'kcsecret-move-' > "$out/marker"
: > "$out/seen"; : > "$out/watched"; rm -f "$out/stop-watching"
( while [[ ! -e "$out/stop-watching" ]]; do
    grep -laF -f "$out/marker" /proc/[0-9]*/cmdline /proc/[0-9]*/environ >> "$out/seen" 2>/dev/null || true
    grep -laF -e --owner-import /proc/[0-9]*/cmdline >> "$out/watched" 2>/dev/null || true
    sleep 0.2
  done ) &
watcher=$!
bash /usr/local/lib/kc-server/kcalpha/move-sign-in.sh "$out/giver.conf" > "$out/move.log" 2>&1 || { cat "$out/move.log" >&2; fail "the move"; }
touch "$out/stop-watching"
wait "$watcher"
env_drop kcalpha Test__Slow
cat "$out/move.log" >> "$out/move-all.log"
[[ -s "$out/watched" ]] || fail "the processes were not watched during the pipe"
[[ ! -s "$out/seen" ]] || fail "the message was in an argument or the environment of a process"
moved "after the move"
# The house answers its check with a sentence for a person who asks by hand; here the account is expected.
! grep -q 'has an account already' "$out/move.log" || fail "the move reports the expected account as a refusal"
grep -q '^Checked: the account is in kcalpha\.$' "$out/move.log" || fail "the move does not say what it checked"
grep -q 'owner of kcbeta now signs in at kcalpha' "$out/move.log" || fail "root is not told where the owner signs in"
grep -q 'kcbeta-owner --emergency-link' "$out/move.log" || fail "root is not told the way in for an emergency"
expect "$(stat -c '%U:%G %a' "$root_file")" "root:root 644" "the file of root"
# The app's service starts only when its user reads the file, through the folder as well.
expect "$(cd / && runuser -u kcbeta -- cat "$root_file")" "$(cat "$root_file")" "the file of root read by the service's user"
expect "$(cat "$root_file")" "$(sql kcalpha "SELECT number FROM house_account")" "the number in the file of root"
! grep -D skip -rlaF -f "$out/marker" /etc /run /var/log /var/lib/kcalpha /var/lib/kcbeta /var/backups 2>/dev/null | grep . || fail "the message is in a file"

step "a second call after the move only backs up the house"
giver_kept="$(kept kcbeta)"
giver_conf="$(readlink -f /opt/kcbeta/current)/deploy/app.conf"
cp "$giver_conf" "$out/app.conf.aside"
sed -i 's/ emergency-link//' "$giver_conf"
sleep 1
move || { cat "$out/move.log" >&2; fail "the second call"; }
cp "$out/app.conf.aside" "$giver_conf"
grep -q 'owner of kcbeta now signs in at kcalpha' "$out/move.log" || fail "the second call does not say where the owner signs in"
! grep -q 'emergency-link' "$out/move.log" || fail "a link is promised for a release that does not list it"
expect "$(kept kcbeta)" "$giver_kept" "no backup of the app that moved"
grep -q 'back up kcalpha' "$out/move.log" || fail "the house was not backed up"
! grep -q 'begin the move' "$out/move.log" || fail "a second move began"
move --check || fail "the dry run after the move"
grep -q 'Moved already' "$out/move.log" || fail "the dry run does not say moved"
! grep -q 'signed out once' "$out/move.log" || fail "the dry run after the move announces it again"
moved "after the second call"

step "a database from before the move, with root's file there: nothing changes until the app has started"
systemctl stop kcbeta
sql kcbeta "DELETE FROM app_move"
untouched="$(sha256sum < "$root_file") $(kept kcbeta) $(kept kcalpha) $(accounts)"
for run in --check real; do
  switch=(); [[ "$run" == real ]] || switch=("$run")
  ! move "${switch[@]}" || fail "$run: went on with a database from before the move"
  grep -q 'the move is decided, keep that file' "$out/move.log" || { cat "$out/move.log" >&2; fail "$run: refused for another reason"; }
  ! grep -qiwE 'remove|delete|rm' "$out/move.log" || fail "$run: root is told to remove something"
  expect "$(sha256sum < "$root_file") $(kept kcbeta) $(kept kcalpha) $(accounts)" "$untouched" "$run: file, backups and house"
  expect "$(move_state)" none "$run: the state of the move"
done
systemctl start kcbeta
for _ in $(seq 30); do [[ "$(move_state)" != moved ]] || break; sleep 1; done
moved "after the start of the app"
move || { cat "$out/move.log" >&2; fail "the run after the start of the app"; }
moved "after the run that follows the start"

step "a run cut after each step is finished by the next one"
cut_at() { # <command in /usr/local/sbin> <its arguments, a pattern> <before|after> [<file that has to exist>]
  mv "/usr/local/sbin/$1" "/usr/local/sbin/$1.real"
  printf '#!/bin/bash\nhit() { [[ "$*" == %s && -e %q ]]; }\n[[ %s != before ]] || ! hit "$@" || kill -9 0\n"$0.real" "$@"; status=$?\n! hit "$@" || kill -9 0\nexit $status\n' \
    "$2" "${4:-/}" "$3" > "/usr/local/sbin/$1"
  chmod 0755 "/usr/local/sbin/$1"
}
uncut() { mv -f "/usr/local/sbin/$1.real" "/usr/local/sbin/$1"; }
cut_case() { # <step> <state and accounts after the cut> <command> <pattern> <before|after> [<file>]
  start_afresh
  cut_at "$3" "$4" "$5" "${6:-/}"
  local status=0; move || status=$?
  uncut "$3"
  expect "$status" 137 "the cut after step $1"
  expect "$(move_state) $(accounts)" "$2" "cut after step $1"
  one_door "cut after step $1"
  [[ "$1" != 5 || -f "$root_file" ]] || fail "no file of root after step 5"
  move || { cat "$out/move.log" >&2; fail "the run after the cut after step $1"; }
  moved "the run after the cut after step $1"
}
cut_case 2 "running 0" kcbeta-owner '--move-begin' after
cut_case 3 "running 1" kcalpha-owner '--owner-import' after
cut_case 4 "running 1" kcalpha-owner '--owner-handover\ *' after
cut_case 5 "running 1" kcbeta-owner '--move-commit\ *' before
cut_case 6 "moved 1" kcbeta-owner '--move-commit\ *' after
cut_case 7 "moved 1" kcalpha-backup 'pre-deploy' after "$root_file"

step "the house cannot tell: the door stays closed until it can"
start_afresh
env_line kcalpha Test__Fail=owner-handover
for turn in first second; do
  ! move || fail "the $turn run went on without an answer"
  grep -q 'cannot tell whether' "$out/move.log" || fail "$turn run: another reason"
  expect "$(move_state) $(accounts)" "running 1" "$turn run without an answer"
  [[ ! -e "$root_file" ]] || fail "$turn run: the file of root was written without an answer"
done
env_drop kcalpha Test__Fail
env_line kcalpha Test__Silent=owner-import-check-4a
! move || fail "a check that answered 0 without a word opened or switched"
grep -q 'cannot say that it has the account' "$out/move.log" || fail "4a, no word: another reason"
expect "$(move_state) $(accounts)" "running 1" "a silent check"
env_drop kcalpha Test__Silent
env_line kcalpha Test__Fail=owner-import-check-4a
! move || fail "went on without the answer of the check"
grep -q 'cannot say that it has the account' "$out/move.log" || fail "4a: another reason"
[[ ! -e "$root_file" ]] || fail "the file of root was written without the check"
env_drop kcalpha Test__Fail
move || { cat "$out/move.log" >&2; fail "the run after the house answers"; }
moved "after the house answers"

step "the house has not taken the sign-in, or has no account any more: the app opens again"
start_afresh
env_line kcalpha Test__Fail=owner-import
! move || fail "a failed import was reported as done"
grep -q 'the import with 1' "$out/move.log" || fail "root is not told why the import failed"
not_begun "after a failed import"
env_drop kcalpha Test__Fail
env_line kcalpha Test__Fail=reset-after-handover
! move || fail "moved to a house without an account"
grep -q 'kcalpha has no account' "$out/move.log" || fail "root is not told that the account is gone"
not_begun "after a reset at the house"
env_drop kcalpha Test__Fail
# The same on a run that finishes an earlier one: it ends there and begins no second move.
start_afresh
env_line kcalpha Test__Fail=owner-handover
! move || fail "went on without an answer"
env_drop kcalpha Test__Fail
env_line kcalpha Test__Fail=reset-after-handover
! move || fail "a second move followed a house without an account"
! grep -q 'begin the move' "$out/move.log" || fail "a new move began after the house lost the account"
not_begun "after a reset at the house, on the next run"
env_drop kcalpha Test__Fail
start_afresh
env_line kcalpha Test__Fail=owner-import-late
move || { cat "$out/move.log" >&2; fail "the word of the house did not decide"; }
moved "an import whose answer got lost"
env_drop kcalpha Test__Fail

step "a command ended by SIGTERM is a failure, and an answer 0 alone opens and reports nothing"
stopped_at() { # <app of the hanging command> <verb>: runs the move and stops the unit of that command, as a shutdown would
  env_line "$1" "Test__Hang=$2"
  rm -f "/var/lib/$1/hanging"
  setsid -w kcbeta-move-sign-in > "$out/move.log" 2>&1 &
  local running=$! status=0
  for _ in $(seq 300); do [[ ! -s "/var/lib/$1/hanging" ]] || break; sleep 0.2; done
  [[ -s "/var/lib/$1/hanging" ]] || { cat "$out/move.log" >&2; fail "$2 was not reached"; }
  env_drop "$1" Test__Hang
  systemctl stop "$(cat "/var/lib/$1/hanging")"
  wait "$running" || status=$?
  cat "$out/move.log" >> "$out/move-all.log"
  [[ "$status" != 0 ]] || { cat "$out/move.log" >&2; fail "the move went on after $2 was stopped"; }
}
start_afresh
stopped_at kcalpha owner-import-check-4a
grep -q 'exit code 143' "$out/move.log" || { cat "$out/move.log" >&2; fail "a stopped command did not answer as a failure"; }
expect "$(move_state) $(accounts)" "running 1" "the check stopped"
[[ ! -e "$root_file" ]] || fail "the file of root was written after a stopped check"
stopped_at kcbeta move-commit
grep -q 'did not switch' "$out/move.log" || fail "a stopped commit: another reason"
expect "$(move_state) $(accounts)" "running 1" "the commit stopped"
move || { cat "$out/move.log" >&2; fail "the run after the stopped commit"; }
moved "after the stopped commit"
start_afresh
env_line kcalpha Test__Fail=owner-import
stopped_at kcbeta move-abort
env_drop kcalpha Test__Fail
grep -q 'did not open its door again' "$out/move.log" || fail "a stopped abort: another reason"
expect "$(move_state) $(accounts)" "running 0" "the abort stopped"
# The answer 0 of a command that did nothing, as an app's own wrapper may give it.
env_line kcbeta Test__Silent=move-abort
! move || fail "an abort that did nothing was taken for done"
grep -q 'does not say that its door is open' "$out/move.log" || fail "a silent abort: another reason"
env_drop kcbeta Test__Silent
# The word alone does not count either: the state is read back.
env_line kcbeta Test__Lie=move-abort
! move || fail "an abort that only said so was taken for done"
grep -q 'does not say that its door is open' "$out/move.log" || fail "a lying abort: another reason"
env_drop kcbeta Test__Lie
start_afresh
env_line kcbeta Test__Lie=move-commit
! move || fail "a commit that only said so was reported as done"
grep -q 'does not say that it has switched' "$out/move.log" || fail "a lying commit: another reason"
env_drop kcbeta Test__Lie
start_afresh
env_line kcbeta Test__Silent=move-commit
! move || fail "a commit that did nothing was reported as done"
grep -q 'does not say that it has switched' "$out/move.log" || fail "a silent commit: another reason"
expect "$(move_state) $(accounts)" "running 1" "a silent commit"
env_drop kcbeta Test__Silent
echo 00000000-0000-0000-0000-000000000000 > "$root_file"
! move || fail "switched with a file that names another number"
grep -q 'names another handover' "$out/move.log" || fail "another number: another reason"
grep -q -- '--move-back --confirm' "$out/move.log" || fail "root does not read the way out"
start_afresh
move || { cat "$out/move.log" >&2; fail "the move before the house loses the account"; }
sql kcalpha "DELETE FROM house_account"
giver_kept="$(kept kcalpha)"
! move || fail "reported as done although the house has no account"
grep -q 'was not backed up' "$out/move.log" || fail "root is not told that the account is gone"
expect "$(kept kcalpha)" "$giver_kept" "no backup of a house without the account"
# The unit type keeps what a command answers: its exit code, and nothing of systemd beside its message.
status=0; kcbeta-owner --app-token status nosuch > "$out/type.out" 2> "$out/type.err" || status=$?
expect "$status" 2 "the exit code of a command through its unit"
expect "$(cat "$out/type.out")|$(cat "$out/type.err")" "|This app issues no token for an app of that name." "the output of a command through its unit"
# The shell in front of every command protects the other scripts: a stopped command is a failure, also one that catches SIGTERM and
# answers 0.
env_line kcalpha Test__Hang=revoke-all
env_line kcalpha Test__Catch=revoke-all
rm -f /var/lib/kcalpha/hanging
kcalpha-owner --app-token revoke-all > /dev/null 2>&1 &
running=$!
for _ in $(seq 300); do [[ ! -s /var/lib/kcalpha/hanging ]] || break; sleep 0.2; done
sleep 1
env_drop kcalpha Test__Hang
env_drop kcalpha Test__Catch
systemctl stop "$(cat /var/lib/kcalpha/hanging)"
status=0; wait "$running" || status=$?
expect "$status" 143 "a command of an app that answers 0 when stopped by SIGTERM"

step "while a move runs no release changes; after it only releases that know the mark"
start_afresh
release kcbeta mk1 "$v2"
RELEASE_WORDS="pairing way-back" release kcbeta nomark "$v2"
installed="$(readlink -f /opt/kcbeta/current)"
refused_install() { # <what> <words of the reason> <arguments of the install>
  ! kcbeta-install-release "${@:3}" > "$out/refused.log" 2>&1 || fail "$1: not refused"
  grep -q -- "$2" "$out/refused.log" || { cat "$out/refused.log" >&2; fail "$1: another reason"; }
  expect "$(readlink -f /opt/kcbeta/current)" "$installed" "$1: the release"
}
sql kcbeta "INSERT INTO app_move VALUES ('11111111-1111-1111-1111-111111111111', false)"
refused_install "an install during a move" "is being moved" "$out/kcbeta-mk1.tar.gz" "$(cat "$out/kcbeta-mk1.sum")"
refused_install "a rollback during a move" "is being moved" --rollback
sql kcbeta "DELETE FROM app_move"
RELEASE_WORDS="pairing way-back owner-mark" release kcbeta oldtarget "$v2"
env_line kcbeta Test__Fail=move-state
refused_install "no answer and a release that does not know a move" "does not list owner-handover" "$out/kcbeta-oldtarget.tar.gz" "$(cat "$out/kcbeta-oldtarget.sum")"
[[ ! -e /opt/kcbeta/releases/kcbeta-oldtarget ]] || fail "the release that does not know a move stayed"
env_drop kcbeta Test__Fail
# A broken release, or one whose database is older, must not hold the app: a release that knows a move replaces it.
env_line kcbeta Test__Silent=move-state
kcbeta-install-release "$out/kcbeta-mk1.tar.gz" "$(cat "$out/kcbeta-mk1.sum")" > "$out/refused.log" 2>&1 \
  || { cat "$out/refused.log" >&2; fail "an install without the answer"; }
grep -q 'NOTE: kcbeta could not tell' "$out/refused.log" || fail "root is not told that the state is unknown"
env_drop kcbeta Test__Silent
expect "$(readlink -f /opt/kcbeta/current)" /opt/kcbeta/releases/kcbeta-mk1 "the release after an install without the answer"
installed=/opt/kcbeta/releases/kcbeta-mk1
echo 11111111-1111-1111-1111-111111111111 > "$root_file"
chmod 0644 "$root_file"
sql kcbeta "INSERT INTO app_move VALUES ('11111111-1111-1111-1111-111111111111', true)"
refused_install "a release without the mark" "does not list owner-mark" "$out/kcbeta-nomark.tar.gz" "$(cat "$out/kcbeta-nomark.sum")"
[[ ! -e /opt/kcbeta/releases/kcbeta-nomark ]] || fail "the release without the mark stayed"
cp -p /opt/kcbeta/previous "$out/previous.aside" 2>/dev/null || true
mkdir -p /opt/kcbeta/releases/kcbeta-old/deploy
printf 'RELEASE_COMMANDS=pairing\n' > /opt/kcbeta/releases/kcbeta-old/deploy/app.conf
echo /opt/kcbeta/releases/kcbeta-old > /opt/kcbeta/previous
refused_install "a rollback to a release without the mark" "does not list owner-mark" --rollback
mv "$root_file" "$root_file.aside"
env_line kcbeta House__SignIn=true
refused_install "a rollback of a joined app to a release that does not know the setting" "does not list way-back" --rollback
env_drop kcbeta House__SignIn
mv "$root_file.aside" "$root_file"
rm -r /opt/kcbeta/releases/kcbeta-old /opt/kcbeta/previous
cp -p "$out/previous.aside" /opt/kcbeta/previous 2>/dev/null || true

step "the backup after the move fails: the move stays, and the next run makes the backup"
start_afresh
mv /usr/local/sbin/kcalpha-backup /usr/local/sbin/kcalpha-backup.real
printf '#!/bin/sh\n[ ! -e %s ] || exit 1\nexec /usr/local/sbin/kcalpha-backup.real "$@"\n' "$root_file" > /usr/local/sbin/kcalpha-backup
chmod 0755 /usr/local/sbin/kcalpha-backup
! move || fail "a failed backup after the move was reported as done"
grep -q 'The move is done and stays' "$out/move.log" || fail "root is not told that the move stays"
! grep -q 'emergency-link' "$out/move.log" || fail "the last words of a finished run although the backup failed"
uncut kcalpha-backup
moved "after the failed backup"
move || fail "the run that makes the backup"

! grep -q 'kcsecret-' "$out/move-all.log" || fail "the message was printed"
# Once the file is there the move is decided: no message of any run above may tell root to take it away.
! grep -iE '(remove|delete|rm)\b.*sign-in-at-house|sign-in-at-house.*\b(remove|delete|rm)\b' "$out/move-all.log" || fail "root is told to remove the file"
journalctl --no-pager > "$out/move-journal.log"
! grep -qF -f "$out/marker" "$out/move-journal.log" || fail "the message reached the journal"
start_afresh
sql kcbeta "DELETE FROM house_link; DELETE FROM app_owner"
sql kcalpha "DELETE FROM app_link"

step "an interrupted install and an interrupted way back leave no command running"
installed="$(readlink -f /opt/kcalpha/current)"
release kcalpha interrupted "$v2"
echo " issued" > /etc/kcalpha/not-ended
interrupt_at revoke-all kcalpha-install-release "$out/kcalpha-interrupted.tar.gz" "$(cat "$out/kcalpha-interrupted.sum")"
expect "$(readlink -f /opt/kcalpha/current)" "$installed" "the release after an interrupted install"
healthy_alpha || { cat "$out/interrupt.log" >&2; fail "the app after an interrupted install"; }
rm -f /etc/kcalpha/not-ended
env_line kcalpha House__SignIn=true
interrupt_at way-back kcalpha-way-back --confirm
! systemctl is-active --quiet kcalpha.service || gap "the service runs after an interrupted way back"
grep -q 'run kcalpha-way-back again' "$out/interrupt.log" || gap "an interrupted way back does not say how to go on"
env_drop kcalpha House__SignIn
systemctl start kcalpha
healthy_alpha || fail "the app after an interrupted way back"
sql kcalpha "INSERT INTO app_owner VALUES ('own')"
sql kcbeta "INSERT INTO app_owner VALUES ('own')"
systemctl reset-failed kcbeta 2>/dev/null || true
hanging_app=kcbeta
interrupt_at link-to-house kcbeta-join-house --replace-own-sign-in
hanging_app=kcalpha
! at_house || gap "an interrupted joining leaves an app with a password of its own closed"
expect "$(beta_owner)" own "the owner after an interrupted joining"
expect "$(web kcbeta /health)" 200 "the app after an interrupted joining"
grep -q 'signs in with its own password as before' "$out/interrupt.log" || gap "an interrupted joining does not say that the password holds"
# An app without an owner has no door to give back: root hears where it stands.
env_drop kcbeta House__SignIn
sql kcbeta "DELETE FROM app_owner; DELETE FROM house_link"
systemctl reset-failed kcbeta 2>/dev/null || true
hanging_app=kcbeta
interrupt_at link-to-house kcbeta-join-house
hanging_app=kcalpha
at_house || gap "an interrupted joining of an app without an owner opened it"
grep -q 'Interrupted: House__SignIn is on' "$out/interrupt.log" || gap "an interrupted joining of an app without an owner does not say where it stands"
grep -q 'kcbeta-join-house again' "$out/interrupt.log" || gap "an interrupted joining of an app without an owner does not say how to go on"
env_drop kcbeta House__SignIn
sql kcbeta "DELETE FROM app_owner; DELETE FROM house_link"
sql kcalpha "DELETE FROM app_owner; DELETE FROM app_link"

step "a database rename whose answer is lost: what is there decides"
psql_tool="$(command -v psql)"
real_psql="$(find /usr/lib/postgresql -name psql -type f | sort -V | tail -1)"
lose_answer() { # [also every later question about the databases]
  rm -f /tmp/kc-lost
  mv "$psql_tool" "$out/psql.link"
  printf '#!/bin/sh\ncase "$*" in *pg_database*) [ ! -e /tmp/kc-lost ] || exit 1 ;; esac\n%s "$@"; status=$?\ncase "$*" in *"RENAME TO"*) %s exit 1 ;; esac\nexit $status\n' \
    "$real_psql" "${1:+: > /tmp/kc-lost;}" > "$psql_tool"
  chmod 0755 "$psql_tool"
}
answers_again() { mv -f "$out/psql.link" "$psql_tool"; rm -f /tmp/kc-lost; }
kcalpha-backup nightly > "$out/lost-backup.log" 2>&1 || fail "the backup before the lost answers"
latest="$(written "$out/lost-backup.log")"
lose_answer
restore_alpha || gap "a restore with a committed rename and a lost answer fails"
answers_again
[[ ! -e /etc/kcalpha/restore-unfinished ]] || finish_alpha || { cat "$out/finish.log" >&2; fail "the finish after a lost answer"; }
healthy_alpha || fail "the app after a lost answer"
sleep 1
lose_answer unclear
! restore_alpha || fail "a restore without any answer about the databases was reported as done"
answers_again
[[ -e /etc/kcalpha/restore-unfinished ]] || gap "no mark when the databases cannot be asked"
! systemctl is-active --quiet kcalpha.service || gap "the service runs when the databases cannot be asked"
finish_alpha || { cat "$out/finish.log" >&2; fail "the finish after unclear databases"; }
healthy_alpha || fail "the app after unclear databases"
installed="$(readlink -f /opt/kcalpha/current)"
release kcalpha lost "$v2" BROKEN
lose_answer
ship kcalpha lost > "$out/lost.log" 2>&1 && fail "a broken release was installed"
answers_again
expect "$(readlink -f /opt/kcalpha/current)" "$installed" "the release after a broken one"
grep -q 'with the database as before the install' "$out/lost.log" || gap "a broken release with a lost answer is not undone"
systemctl start kcalpha
healthy_alpha || fail "the app after a broken release with a lost answer"
rm -rf /var/backups/kc/kcalpha/.rollback-*

step "a unit file changed without a reload is read again before a restore relies on it"
unit=/etc/systemd/system/kcalpha.service
cp -p "$unit" "$out/unit.aside"
sed -i '/^ConditionPathExists=/d' "$unit"
systemctl daemon-reload
cp -p "$out/unit.aside" "$unit"
touch "$unit"
expect "$(systemctl show -p NeedDaemonReload --value kcalpha.service)" yes "systemd sees the changed file"
# As loaded, the unit starts beside the mark.
echo " issued" > /etc/kcalpha/restore-unfinished
systemctl restart kcalpha
systemctl is-active --quiet kcalpha.service || fail "the loaded unit already knew the mark: the case proves nothing"
rm -f /etc/kcalpha/restore-unfinished
sleep 1
restore_alpha || { cat "$out/closed.log" >&2; fail "the restore with a unit that was not reloaded"; }
expect "$(systemctl show -p NeedDaemonReload --value kcalpha.service)" no "the unit after the restore"
healthy_alpha || fail "the app after that restore"

step "a rename that failed leaves the mark: the server may still finish it"
mv "$psql_tool" "$out/psql.link"
printf '#!/bin/sh\ncase "$*" in *"RENAME TO"*) exit 1 ;; esac\nexec %s "$@"\n' "$real_psql" > "$psql_tool"
chmod 0755 "$psql_tool"
! restore_alpha || fail "a restore without a rename was reported as done"
answers_again
[[ -e /etc/kcalpha/restore-unfinished ]] || gap "no mark after a rename that failed"
! systemctl is-active --quiet kcalpha.service || gap "the service runs after a rename that failed"
[[ ! -e /etc/kcalpha/restore-unfinished ]] || finish_alpha || { cat "$out/finish.log" >&2; fail "the finish after a failed rename"; }
healthy_alpha || fail "the app after a failed rename"

step "a way back of a release that is killed right after the switch leaves the mark"
installed="$(readlink -f /opt/kcalpha/current)"
release kcalpha killed "$v2" BROKEN
mkdir "$out/killback"
printf '#!/bin/sh\n%s "$@"; status=$?\n[ "$3" != /opt/kcalpha/current ] || [ "$(readlink /opt/kcalpha/current)" != %s ] || kill -9 "$PPID"\nexit $status\n' \
  "$(command -v mv)" "$installed" > "$out/killback/mv"
chmod 0755 "$out/killback/mv"
PATH="$out/killback:$PATH" ship kcalpha killed > "$out/killback.log" 2>&1 && fail "a broken release was installed"
expect "$(readlink -f /opt/kcalpha/current)" "$installed" "the release after the killed way back"
[[ -e /etc/kcalpha/restore-unfinished ]] || gap "no mark when the way back is killed after the switch"
if [[ -e /etc/kcalpha/restore-unfinished ]]; then
  ! finish_alpha || gap "--finish starts the app after a killed way back without a look"
  grep -q "Release before the install: $(basename "$installed")\." "$out/finish.log" || gap "--finish does not name the release before"
  grep -q '/\.rollback-[^ ]*/dump' "$out/finish.log" || gap "--finish does not name the dump"
  grep -q 'put the dump back' "$out/finish.log" || gap "--finish does not say that the dump goes back"
  ! grep -q 'restore with files' "$out/finish.log" || gap "--finish speaks of a restore with files"

  step "after a way back that did not end no release is installed or switched to"
  databases() { runuser -u postgres -- psql -tAc "SELECT datname FROM pg_database WHERE datname LIKE 'kcalpha%' ORDER BY 1"; }
  mark_before="$(cat /etc/kcalpha/restore-unfinished)" databases_before="$(databases)"
  cp "$out/finish.log" "$out/finish.first"
  release kcalpha second "$v2" BROKEN
  ! ship kcalpha second > "$out/second.log" 2>&1 || fail "a second release was installed"
  grep -q 'kcalpha-restore --finish' "$out/second.log" || gap "a second install is not refused with the way out"
  [[ ! -e /opt/kcalpha/releases/kcalpha-second ]] || gap "the refused release was unpacked"
  ! kcalpha-install-release --rollback > "$out/second.log" 2>&1 || fail "a rollback opened the app"
  grep -q 'kcalpha-restore --finish' "$out/second.log" || gap "a rollback is not refused with the way out"
  expect "$(cat /etc/kcalpha/restore-unfinished)" "$mark_before" "the mark after the refused install"
  [[ "$(databases)" == "$databases_before" ]] || gap "the refused install changed the databases"
  ! finish_alpha || fail "--finish starts the app after a refused install"
  cmp -s "$out/finish.log" "$out/finish.first" || gap "--finish says something else after a second install"

  step "an empty note of the release before is said, not passed over in silence"
  note_file="$(compgen -G '/var/backups/kc/kcalpha/.rollback-*/release-before' | tail -1)"
  cp "$note_file" "$out/note"
  : > "$note_file"
  ! finish_alpha || fail "--finish starts the app with an empty note"
  grep -q 'is not on record' "$out/finish.log" || gap "--finish ends silently with an empty note"
  cp "$out/note" "$note_file"

  step "a database a restore replaced since: the dump of the install is not asked for again"
  replaced="kcalpha_before_$(date -u +%Y%m%d%H%M%S)"
  runuser -u postgres -- psql -qc "CREATE DATABASE $replaced"
  ! finish_alpha || fail "--finish starts the app after a cut restore"
  grep -q 'Do not put the dump of that install back' "$out/finish.log" || gap "--finish asks for the dump after a later restore"
  ! grep -q 'Then put the dump back' "$out/finish.log" || gap "--finish still says to put the dump back"
  runuser -u postgres -- psql -qc "DROP DATABASE $replaced"

  finish_alpha --files-checked || { cat "$out/finish.log" >&2; fail "the finish after the killed way back"; }
else
  systemctl start kcalpha
fi
healthy_alpha || fail "the app after the killed way back"
rm -rf /var/backups/kc/kcalpha/.rollback-* /opt/kcalpha/releases/kcalpha-killed

step "a backup that waited for the lock looks at the mark again"
flock /run/kc/kcalpha.lock sleep 8 &
holder=$!
sleep 1
kcalpha-backup nightly > "$out/waiting-backup.log" 2>&1 &
job=$!
sleep 3
echo " issued" > /etc/kcalpha/restore-unfinished
wait "$holder"
! wait "$job" || gap "a backup that waited runs while a restore is unfinished"
rm -f /etc/kcalpha/restore-unfinished

step "no backup counts while a restore is unfinished"
echo " issued" > /etc/kcalpha/restore-unfinished
! kcalpha-backup nightly > "$out/marked-backup.log" 2>&1 || gap "a backup succeeds while a restore is unfinished"
rm -f /etc/kcalpha/restore-unfinished

step "a release that cannot open the key ring is not switched to"
running="$(readlink -f /opt/kcalpha/current)"
release kcalpha ring "$v2"
env_line kcalpha Test__Ring=no
! kcalpha-install-release "$out/kcalpha-ring.tar.gz" "$(cat "$out/kcalpha-ring.sum")" > "$out/ring.log" 2>&1 || fail "installed beside a key ring it cannot open"
grep -q 'cannot open the key ring of .* or the secrets stored with it' "$out/ring.log" || fail "root is not told why"
expect "$(readlink -f /opt/kcalpha/current)" "$running" "nothing was switched"
env_drop kcalpha Test__Ring
for ring in empty lost; do
  env_line kcalpha "Test__Ring=$ring"
  ! kcalpha-install-release "$out/kcalpha-ring.tar.gz" "$(cat "$out/kcalpha-ring.sum")" > "$out/ring.log" 2>&1 || fail "installed over a ring that answers $ring"
  grep -q "its check answered: $ring" "$out/ring.log" || fail "root does not read why ($ring)"
  env_drop kcalpha Test__Ring
done

step "what is on record as not ended is still on record after going back"
release_conf="$(readlink -f /opt/kcalpha/current)/deploy/app.conf"
mv "$release_conf" "$release_conf.aside"
echo " issued" > /etc/kcalpha/not-ended
release kcalpha broken "$v2" BROKEN
! kcalpha-install-release "$out/kcalpha-broken.tar.gz" "$(cat "$out/kcalpha-broken.sum")" > "$out/pending.log" 2>&1 || fail "the broken release was installed"
grep -q issued /etc/kcalpha/not-ended || fail "the record was lost with the release that did not work"
rm -f /etc/kcalpha/not-ended
mv "$release_conf.aside" "$release_conf"

step "no command of a release that does not list the access between apps is run"
for side in kcbeta kcalpha; do
  side_conf="$(readlink -f /opt/$side/current)/deploy/app.conf"
  mv "$side_conf" "$side_conf.aside"
  ! kcbeta-connect kcalpha --answer yes > "$out/unlisted.log" 2>&1 || fail "connected although $side does not list the commands"
  grep -q "release of $side does not list connections" "$out/unlisted.log" || fail "root is not told what is missing in $side"
  mv "$side_conf.aside" "$side_conf"
done

step "a release that does not say it has the commands of the access between apps is not asked: it starts, and root is told how"
release_conf="$(readlink -f /opt/kcalpha/current)/deploy/app.conf"
mv "$release_conf" "$release_conf.aside"
printf 'RELEASE_COMMANDS=pairing\n' > "$release_conf"
# Would hang if it were called.
env_line kcalpha Test__Hang=revoke-all
restore_alpha || { cat "$out/closed.log" >&2; fail "the restore with a release without the line failed"; }
grep -q 'NOT ENDED.*--app-token revoke-all' "$out/closed.log" || fail "root is not told about the access"
grep -q 'kcalpha-owner --app-token revoke-all' "$out/closed.log" || fail "root gets no way"
! grep -q 'no other app has access to kcalpha any more' "$out/closed.log" || fail "the restore claims the access ended"
expect "$(web kcalpha /health)" 200 "the release without the line runs"
no_marks "with a release without the line"
env_drop kcalpha Test__Hang
mv -f "$release_conf.aside" "$release_conf"

step "a release without the pairing commands is not asked: it starts, and root is told"
release_conf="$(readlink -f /opt/kcalpha/current)/deploy/app.conf"
mv "$release_conf" "$release_conf.aside"
# Would hang if it were called.
env_line kcalpha Test__Hang=disconnect-all-apps
restore_alpha || { cat "$out/closed.log" >&2; fail "the restore with an older release failed"; }
grep -q 'NOT ENDED' "$out/closed.log" || fail "root is not told"
! grep -q 'no app is paired with kcalpha any more' "$out/closed.log" || fail "the restore claims the pairings ended"
expect "$(web kcalpha /health)" 200 "the older release runs"
grep -q disconnect /etc/kcalpha/not-ended || fail "what was not ended is not on record"
no_marks "with a release without the commands"
env_drop kcalpha Test__Hang
mv "$release_conf.aside" "$release_conf"

step "a rollback to a release without the pairing commands does not ask it either"
env_line kcalpha Test__Fail=disconnect-all-apps
! restore_alpha || fail "the restore was reported as done"
grep -q 'Failed for kcalpha: disconnect' "$out/closed.log" || fail "the restore failed for another reason than disconnect"
previous_conf="$(cat /opt/kcalpha/previous)/deploy/app.conf"
mv "$previous_conf" "$previous_conf.aside"
kcalpha-install-release --rollback > "$out/old-rollback.log" 2>&1 || { cat "$out/old-rollback.log" >&2; fail "rollback to the older release"; }
grep -q 'NOT ENDED' "$out/old-rollback.log" || fail "root is not told at the rollback"
no_marks "after the rollback to the older release"
mv "$previous_conf.aside" "$previous_conf"
env_drop kcalpha Test__Fail
kcalpha-install-release --rollback || fail "the rollback forward"
pair > "$out/pair-third.log" 2>&1 || fail "not paired after the restore of the house"
env_line kcbeta Test__Fail=forget-same-server
! kcbeta-restore "$beta_dump" --identity /root/kcbeta-backup-identity.txt > "$out/closed-beta.log" 2>&1 || fail "the restore of the app was reported as done"
grep -q 'Failed for kcbeta: forget' "$out/closed-beta.log" || fail "the restore failed for another reason than forget"
[[ -e /etc/kcbeta/restore-unfinished ]] || fail "no mark at the app"
! systemctl is-active --quiet kcbeta || fail "the app runs with its link still attested"
env_drop kcbeta Test__Fail
kcbeta-restore --finish > "$out/finish-beta.log" 2>&1 || { cat "$out/finish-beta.log" >&2; fail "the restore of the app was not finished"; }
expect "$(attested)" f "after the finish of the app"
connect --answer yes --again || { cat "$out/connect.log" >&2; fail "not connected after the restores"; }

step "a command that never ends is stopped, and the app stays closed"
env_line kcalpha Test__Hang=revoke-all
began=$SECONDS
! KC_COMMAND_SECONDS=5 restore_alpha || fail "the restore was reported as done"
grep -q 'Failed for kcalpha: issued' "$out/closed.log" || fail "the restore failed for another reason than issued"
((SECONDS - began < 90)) || fail "the command was not stopped"
stays_closed "after a command without an end"
env_drop kcalpha Test__Hang
finish_alpha || fail "the restore was not finished after the stopped command"

step "a restore that is killed between the databases and the files stays closed until a person looked"
mkdir "$out/killed"
printf '#!/bin/sh\ncase "$3" in *kcalpha.before-*) kill -9 "$PPID"; exit 1 ;; esac\nexec %s "$@"\n' "$(command -v mv)" > "$out/killed/mv"
chmod 0755 "$out/killed/mv"
echo "newer than the backup" > /var/lib/kcalpha/newer.txt
! PATH="$out/killed:$PATH" restore_alpha --files || fail "the killed restore was reported as done"
compgen -G '/var/lib/kcalpha.new-*' > /dev/null || fail "the restore ended before the folders changed places: $(cat "$out/closed.log")"
rm -r /var/backups/kc/kcalpha/.restore-*
stays_closed "after a killed restore"
! finish_alpha || fail "finished with a database and files that do not belong together"
grep -q 'kcalpha\.new-' "$out/finish.log" || fail "the message does not name the folders"
grep -q 'kcalpha_before_' "$out/finish.log" || fail "the message does not name the databases"
grep -q -- '--files-checked' "$out/finish.log" || fail "the message does not name the switch"
stays_closed "after a finish without a look"
! kcalpha-install-release --rollback > "$out/mixed-rollback.log" 2>&1 || fail "a rollback opened the app"
stays_closed "after a rollback without a look"
mv /var/lib/kcalpha "$out/files-before"
mv "$(find /var/lib -maxdepth 1 -name 'kcalpha.new-*')" /var/lib/kcalpha
finish_alpha --files-checked || { cat "$out/finish.log" >&2; fail "the killed restore was not finished"; }
[[ ! -e /var/lib/kcalpha/newer.txt ]] || fail "the files are not the restored ones"
expect "$(web kcalpha /health)" 200 "the app after the look"
expect "$(issued)" revoked "the access after the look"
no_marks "after the look"

step "without a release the mark stays until there is one"
systemctl stop kcalpha
mv /opt/kcalpha/current /opt/kcalpha/current.aside
restore_alpha || { cat "$out/closed.log" >&2; fail "the restore without a release"; }
[[ -e /etc/kcalpha/restore-unfinished ]] || fail "no mark without a release"
echo " issued mixed" > /etc/kcalpha/restore-unfinished
! finish_alpha || fail "finished without a look and without a release"
grep -q -- '--files-checked' "$out/finish.log" || gap "without a release --finish does not say how to take the look"
finish_alpha --files-checked || gap "without a release the look cannot be taken"
! grep -qw mixed /etc/kcalpha/restore-unfinished || gap "mixed stays after the look without a release"
mv /opt/kcalpha/current.aside /opt/kcalpha/current
stays_closed "with a release again"
finish_alpha || fail "the restore was not finished with a release"

step "a backup from before the connections: the app starts, then the no is written"
sql kcalpha "DROP TABLE app_token, app_refusal, app_connection, app_link"
sleep 1
kcalpha-backup nightly > "$out/old-backup.log" 2>&1 || fail "the backup of an older database"
latest="$(written "$out/old-backup.log")"
restore_alpha || { cat "$out/closed.log" >&2; fail "the restore of an older database"; }
no_marks "after the restore of an older database"
expect "$(issued)" revoked "the no after the restore of an older database"
env_line kcalpha Test__Later=revoke-all
! restore_alpha || fail "the restore was reported as done although the no is missing"
grep -q 'Not every access of kcalpha' "$out/closed.log" || fail "the restore does not say that a part is left"
expect "$(web kcalpha /health)" 200 "the app starts meanwhile"
! connect --answer yes --again || fail "connected before the no was written"
grep -q 'kcalpha-restore --finish' "$out/connect.log" || fail "connect does not say how to go on"
! run_timer || fail "the timer ran before the no was written"
env_drop kcalpha Test__Later
finish_alpha || fail "the no was not written"
no_marks "after the no was written"
connected_again "not connected after the restores"

step "a no to a connection that exists ends it on both sides"
untouched="$(settings)"
connect --answer no || { cat "$out/connect.log" >&2; fail "the no to a connection"; }
expect "$(issued)" revoked "the access after the no"
expect "$(stored)" none "the secret after the no"
expect "$(settings)" "$untouched" "a no to a connection changes no file"
run_timer || fail "the timer after the no"
connected_again "not connected after the no"
env_line kcbeta "Test__Busy=/var/lib/kcbeta/busy"
runuser -u kcbeta -- touch /var/lib/kcbeta/busy
connect --answer no || { cat "$out/connect.log" >&2; fail "a no while the app renews"; }
[[ ! -e /var/lib/kcbeta/busy ]] || fail "separate did not fail once"
expect "$(stored)" none "the secret after a no while the app renews"
env_drop kcbeta Test__Busy
env_line kcbeta Test__Own=1
connect --answer no || { cat "$out/connect.log" >&2; fail "a no beside a connection of the owner's own"; }
env_drop kcbeta Test__Own
connected_again "not connected after a no while the app renews"

step "a run that ended before the restart is made up by the next one"
[[ -z "$(find /etc/kcalpha /etc/kcbeta -name '*.before-connect')" ]] || fail "a copy of a settings file is left"
for app in kcalpha kcbeta; do
  alpha="$(starts kcalpha)" beta="$(starts kcbeta)"
  env_line "$app" '# newer than the last start'
  connect --answer yes || { cat "$out/connect.log" >&2; fail "connecting with newer settings of $app"; }
  if [[ "$app" == kcalpha ]]; then
    [[ "$(starts kcalpha)" != "$alpha" ]] || fail "kcalpha was not restarted"
    expect "$(starts kcbeta)" "$beta" "kcbeta was restarted without need"
  else
    [[ "$(starts kcbeta)" != "$beta" ]] || fail "kcbeta was not restarted"
    expect "$(starts kcalpha)" "$alpha" "kcalpha was restarted without need"
  fi
done

step "a run that gets no secret, or is interrupted before it, turns the switch it turned on off again"
switch_goes_off() { # <what>
  expect "$(grep -i AllowFromSameMachine /etc/kcalpha/kcalpha.env)" Alpha__Mcp__AllowFromSameMachine=false "the switch after $1"
  expect "$(web kcalpha /connect)" 403 "the running app after $1"
  [[ -z "$(find /etc/kcalpha /etc/kcbeta -name '*.before-connect')" ]] || fail "a copy is left after $1"
}
expect "$(web kcalpha /connect)" 401 "the path while the switch is on"
sed -i 's/^Alpha__Mcp__AllowFromSameMachine=.*/Alpha__Mcp__AllowFromSameMachine=false/' /etc/kcalpha/kcalpha.env
env_line kcalpha Test__Fail=issue
systemctl restart kcalpha
status=0; connect --answer yes || status=$?
expect "$status" 1 "an app that issues nothing"
env_drop kcalpha Test__Fail
switch_goes_off "a refusal"
interrupt_at issue kcbeta-connect kcalpha --answer yes
switch_goes_off "an interruption"
connect --answer yes || { cat "$out/connect.log" >&2; fail "not connected after the refusal"; }
expect "$(web kcalpha /connect)" 401 "the path after a new run"
env_line kcalpha Test__Fail=issue
systemctl restart kcalpha
! connect --answer yes || fail "connected although the app issues nothing"
env_drop kcalpha Test__Fail
expect "$(web kcalpha /connect)" 401 "a switch that was on before the run"

step "an app that does not get healthy with the new setting gets its files back"
env_drop kcbeta Beta__Hosting__SameMachineHosts__4=
sed -i '/^kcalpha\.local$/d' /etc/kcbeta/same-server-names
env_line kcbeta Test__BreakOn=kcalpha.local
systemctl restart kcbeta
untouched="$(settings)"
! connect --answer yes || fail "connected although the app does not start"
expect "$(settings)" "$untouched" "the files after the way back"
expect "$(web kcbeta /health)" 200 "the app after the way back"
grep -q 'What stays: Alpha__Mcp__AllowFromSameMachine=true' "$out/connect.log" || fail "the message does not name what stays"
[[ -z "$(find /etc/kcalpha /etc/kcbeta -name '*.before-connect')" ]] || fail "a copy is left after the way back"
env_drop kcbeta Test__BreakOn
connect --answer yes || { cat "$out/connect.log" >&2; fail "not connected after the way back"; }

step "no secret unless the path is known to be closed for other computers"
before="$(stored)"
not_issued() { # <what the message says> <what>
  ! connect --answer yes || fail "connected: $2"
  grep -q "$1" "$out/connect.log" || { cat "$out/connect.log" >&2; fail "the message: $2"; }
  expect "$(stored)" "$before" "$2"
}
mkdir "$out/noroute" "$out/noanswer"
printf '#!/bin/sh\nexit 2\n' > "$out/noroute/ip"
printf '#!/bin/sh\nprintf 000\nexit 7\n' > "$out/noanswer/curl"
chmod 0755 "$out/noroute/ip" "$out/noanswer/curl"
PATH="$out/noroute:$PATH" not_issued 'is not known' "no outward address"
PATH="$out/noanswer:$PATH" not_issued 'did not answer' "no answer"
alpha_site=/etc/caddy/sites/kcalpha.caddy alpha_sum=/etc/kcalpha/caddy-site.sha256
cp -p "$alpha_site" "$out/site"
cp -p "$alpha_sum" "$out/site.sum"
load_site() { sha256sum "$alpha_site" | cut -d' ' -f1 > "$alpha_sum"; systemctl reload caddy; sleep 1; }
sed -i 's|^kcalpha\.local {$|&\n\tredir /connect /elsewhere|' "$alpha_site"
not_issued 'had Caddy load' "a site changed by hand"
load_site
not_issued 'instead of 403' "a path that is open from outside"
cp -p "$out/site" "$alpha_site"
sed -i 's|@elsewhere|@otherwise|' "$alpha_site"
load_site
not_issued 'does not close' "a site without the rule"
cp -p "$out/site" "$alpha_site"
cp -p "$out/site.sum" "$alpha_sum"
systemctl reload caddy
# With the own outward address in the allowlist the 403 can only come from the rule for the path.
printf '@kcalpha_owner remote_ip 127.0.0.1/32 %s/32\nhandle @kcalpha_owner {\n\timport kcalpha_upstream\n}\n' "$own_address" > /etc/caddy/kcalpha-allowlist.caddy
systemctl reload caddy
sleep 1
expect "$(curl -sk --max-time 10 --resolve "kcalpha.local:443:$own_address" -o /dev/null -w '%{http_code}' https://kcalpha.local/health)" 200 "the allowed outward address"
connect --answer yes || { cat "$out/connect.log" >&2; fail "not connected with the own address in the allowlist"; }
allow kcalpha
sleep 1

step "the path is asked over IPv6 too"
# An address of the range for documentation on a device of its own: the machine has no IPv6 way out.
six=2001:db8:1::1
if ip link add kcsix type dummy && ip link set kcsix up && ip -6 addr add "$six/64" dev kcsix nodad && ip -6 route add 2001:db8::/32 dev kcsix; then
  ip -6 -o route get 2001:db8::1 | grep -q "src $six" || fail "the way out over IPv6 has another address: $(ip -6 -o route get 2001:db8::1)"
  code="$(curl -sk --noproxy '*' --max-time 10 --resolve "kcalpha.local:443:[$six]" -o /dev/null -w '%{http_code}' https://kcalpha.local/connect || true)"
  echo "The path over IPv6: $code"
  if [[ "$code" == 403 ]]; then
    connect --answer yes || { cat "$out/connect.log" >&2; fail "not connected with an IPv6 address"; }
    before="$(stored)"
    # Open over IPv6 only.
    sed -i "s|^kcalpha\.local {$|&\n\t@six {\n\t\tpath /connect\n\t\tremote_ip $six\n\t}\n\tredir @six /elsewhere|" "$alpha_site"
    load_site
    expect "$(curl -sk --max-time 10 --resolve "kcalpha.local:443:$own_address" -o /dev/null -w '%{http_code}' https://kcalpha.local/connect)" 403 "the path over IPv4 meanwhile"
    not_issued 'instead of 403' "a path that is open over IPv6 only"
    cp -p "$out/site" "$alpha_site"
    cp -p "$out/site.sum" "$alpha_sum"
    systemctl reload caddy
    sleep 1
  else
    # This run's Caddy takes its IPv4 addresses only.
    before="$(stored)"
    not_issued 'did not answer' "no answer over IPv6"
  fi
  ip link del kcsix
else
  ip link del kcsix 2>/dev/null || true
  echo "NOT TRIED: this machine takes no IPv6 address."
fi

step "a state nobody knows stops the command"
before="$(stored)"
env_line kcalpha Test__State=strange
not_issued 'no known state' "an unknown state"
env_drop kcalpha Test__State

step "an install finishes a restore, also when the release is broken"
systemctl stop kcalpha
echo issued > /etc/kcalpha/restore-unfinished
! ship kcalpha v13 > "$out/closed-broken.log" 2>&1 || fail "the broken release was accepted"
expect "$(web kcalpha /health)" 200 "the release before runs again"
expect "$(issued)" revoked "the access after the way back"
no_marks "after the way back"
connected_again "not connected after the way back"
echo issued > /etc/kcalpha/connections-to-end
! ship kcalpha v13 > "$out/repeat-broken.log" 2>&1 || fail "the broken release was accepted"
expect "$(web kcalpha /health)" 200 "the release before runs again beside the second mark"
expect "$(issued)" revoked "the second mark after the way back"
no_marks "after the way back beside the second mark"
connected_again "not connected after the second mark"
systemctl stop kcalpha
echo issued > /etc/kcalpha/restore-unfinished

step "no secret in the journal"
journalctl --no-pager > "$out/journal.log"
grep -q 'The connection is ready' "$out/journal.log" || fail "the journal holds nothing of the renewals"
! grep -q -e 'kcsecret-' -e 'cogiart-app-token:' "$out/journal.log" || fail "a secret reached the journal"

step "three releases are kept, by the time of their install"
sleep 1
ship kcalpha v5
no_marks "after an install that finished a restore"
expect "$(issued)" revoked "the access after an install that finished a restore"
connected_again "not connected after the install"
echo issued > /etc/kcalpha/connections-to-end
sleep 1
ship kcalpha v6
no_marks "after an install beside the second mark"
expect "$(issued)" revoked "the second mark after an install"
expect "$(ls /opt/kcalpha/releases | tr '\n' ' ')" "kcalpha-v2 kcalpha-v5 kcalpha-v6 " "kept releases"
env_line kcalpha Test__Fail=emergency-link
! kcalpha-install-release --rollback > "$out/emergency.log" 2>&1 || fail "a rollback went on although the emergency links did not end"
grep -q 'could not end its emergency links' "$out/emergency.log" || fail "the rollback was refused for another reason: $(cat "$out/emergency.log")"
expect "$(readlink -f /opt/kcalpha/current)" /opt/kcalpha/releases/kcalpha-v6 "the release after the refused rollback"
expect "$(web kcalpha /health)" 200 "health after the refused rollback"
grep -q 'it runs again' "$out/emergency.log" || fail "root is not told that the release runs again"
env_drop kcalpha Test__Fail
rm -f /var/lib/kcalpha/emergency-ended
env_line kcalpha Test__Fail=emergency-link-none
kcalpha-install-release --rollback
env_drop kcalpha Test__Fail
expect "$(readlink -f /opt/kcalpha/current)" /opt/kcalpha/releases/kcalpha-v5 "rollback to the release installed before"
expect "$(cat /var/lib/kcalpha/emergency-ended)" kcalpha-v6 "the newer release ends the emergency links before the older one starts"

step "the app sees a terminal under its owner command only when root has one"
script -qec 'kcalpha-owner --emergency-link' /dev/null > "$out/terminal.log" < /dev/null || { cat "$out/terminal.log" >&2; fail "the app saw no terminal"; }
grep -q 'the output is a terminal' "$out/terminal.log" || fail "the stand-in did not answer"
! kcalpha-owner --emergency-link > "$out/no-terminal.log" 2>&1 || fail "a redirected output passed for a terminal"

alpha_is() { # <release> <what>
  expect "$(readlink -f /opt/kcalpha/current)" "/opt/kcalpha/releases/$1" "$2: current release"
  expect "$(web kcalpha /health)" 200 "$2: health"
}
alpha_data() { sql kcalpha "SELECT string_agg(text, ',' ORDER BY text) FROM note"; }
leftovers() { sql postgres "SELECT count(*) FROM pg_database WHERE datname LIKE '%\_verify\_%' OR datname LIKE '%\_new\_%'"; }
sql_app() { (cd / && runuser -u "$1" -- psql -X -v ON_ERROR_STOP=1 -tAq -h /var/run/postgresql -d "$1" -c "$2"); }

step "service arguments belong to the unit, not to the owner command"
grep -q '^ExecStart=.*app.py --Logging:LogLevel:Default=Warning$' /etc/systemd/system/kcalpha.service || fail "the unit lacks the service arguments"
! grep -q -- '--Logging' /usr/local/sbin/kcalpha-owner || fail "the owner command carries the service arguments"

step "a missing settings example stops the setup before it changes anything"
mkdir "$out/gamma"
sed -e 's/^APP=.*/APP=kcgamma/' -e 's/^ENV_EXAMPLE=.*/ENV_EXAMPLE=missing.env.example/' "$here/kcbeta.conf" > "$out/gamma/app.conf"
! bash "$scripts/setup.sh" "$out/gamma/app.conf" kcgamma.local || fail "setup ran without the example"
[[ ! -e /etc/kcgamma/kcgamma.env ]] || fail "a settings file was left behind"
! id kcgamma >/dev/null 2>&1 || fail "the user was created before the example was checked"

step "what setup did not create is never touched"
foreign() {
  sha256sum /etc/systemd/system/kcepsilon.service
  sql postgres "SELECT coalesce(datacl::text, 'default') FROM pg_database WHERE datname = 'kcepsilon'"
}
sql postgres "CREATE DATABASE kcepsilon"
printf '[Service]\nExecStart=/bin/true\n' > /etc/systemd/system/kcepsilon.service
systemctl daemon-reload
before="$(foreign)"
sed -e 's/^APP=.*/APP=kcepsilon/' "$here/kcbeta.conf" > "$out/gamma/app.conf"
cp "$here/test.env.example" "$out/gamma/"
! bash "$scripts/setup.sh" "$out/gamma/app.conf" kcepsilon.local || fail "setup took over foreign names"
expect "$(foreign)" "$before" "foreign unit and database"
! id kcepsilon >/dev/null 2>&1 || fail "setup created a user beside foreign things"
for line in APP=auditus APP=backup APT_PACKAGES=curl- MEMORY_MAX=lots SAME_SERVER_PATHS=/MCP DB_CONNECTION_LIMIT=0 PRIVATE_HOSTS=no; do
  { grep -v "^${line%%=*}=" "$here/kcbeta.conf" | sed -e 's/^APP=kcbeta$/APP=kcdelta/'; echo "$line"; } > "$out/gamma/app.conf"
  ! bash "$scripts/setup.sh" "$out/gamma/app.conf" kcdelta.local --check || fail "accepted: $line"
done

step "an app with a vector column: the extension comes from setup, never from the app"
mkdir "$out/vector"
cp "$here/test.env.example" "$out/vector/"
major=$(($(sql postgres 'SHOW server_version_num') / 10000))
sed "s/@MAJOR@/$major/" "$here/kcvector.conf" > "$out/vector/app.conf"
grep -v -e '^DB_EXTENSIONS=' -e '^APT_PACKAGES=' "$out/vector/app.conf" > "$out/vector/without.conf"
vector_setup() { bash "$scripts/setup.sh" "$out/vector/$1.conf" kcvector.local "${@:2}"; }
vector_version() { sql kcvector "SELECT coalesce((SELECT extversion FROM pg_extension WHERE extname = 'vector'), 'none')"; }
nearest() { sql_app kcvector "SELECT string_agg(name, ',' ORDER BY place <=> '[1,0,0]') FROM thing"; }
for value in plpython3u 'vector dblink' VECTOR 'vector;' 'vecto*'; do
  { grep -v '^DB_EXTENSIONS=' "$out/vector/app.conf"; echo "DB_EXTENSIONS=$value"; } > "$out/vector/other.conf"
  ! vector_setup other --check > "$out/vector.log" 2>&1 || fail "accepted: DB_EXTENSIONS=$value"
done
vector_setup app --check > "$out/vector.log" 2>&1 || fail "check mode with an extension"
grep -q '^would: database kcvector with the extension vector' "$out/vector.log" || fail "check mode does not name the extension"
! id kcvector >/dev/null 2>&1 || fail "check mode created the user"
thing="CREATE TABLE IF NOT EXISTS thing(name text PRIMARY KEY, place vector(3));"
release kcvector v1 "$v1"
release kcvector v2 "$v1 $thing"
release kcvector v3 "$v1 $thing DELETE FROM thing;" BROKEN
release kcvector v4 "$v1 $thing CREATE TABLE IF NOT EXISTS more(place vector(3));"

step "an installed app gets the extension by another run of setup"
vector_setup without > "$out/vector.log" 2>&1 || { cat "$out/vector.log" >&2; fail "setup without the extension"; }
timers_rest kcvector
ship kcvector v1
expect "$(vector_version)" none "the extension before it is asked for"
vector_setup app --check > "$out/vector.log" 2>&1 || fail "check mode for an installed app"
grep -q '^would: extension vector in the database kcvector' "$out/vector.log" || fail "check mode does not report the extension"
expect "$(vector_version)" none "the extension after check mode"
vector_setup app > "$out/vector.log" 2>&1 || { cat "$out/vector.log" >&2; fail "setup with the extension"; }
grep -q '^change: extension vector in the database kcvector' "$out/vector.log" || fail "setup does not say that it creates the extension"
[[ "$(vector_version)" != none ]] || fail "no extension after setup"
expect "$(sql kcvector "SELECT pg_get_userbyid(extowner) FROM pg_extension WHERE extname = 'vector'")" postgres "the owner of the extension"
expect "$(sql postgres "SELECT rolsuper OR rolcreatedb OR rolcreaterole FROM pg_roles WHERE rolname = 'kcvector'")" f "the rights of the app's role"
! sql_app kcvector "ALTER EXTENSION vector UPDATE" 2>/dev/null || fail "the app's role can change the extension"
vector_setup app > "$out/vector.log" 2>&1 || fail "setup again"
! grep -q '^change: ' "$out/vector.log" || fail "the second setup changed something"
expect "$(sql kcbeta "SELECT count(*) FROM pg_extension WHERE extname = 'vector'")" 0 "the extension in the database of an app that does not ask"

step "vectors survive upgrade, backup, restore and the way back"
ship kcvector v2
sql_app kcvector "INSERT INTO thing VALUES ('near', '[1,0,0]'), ('far', '[0,1,0]'), ('middle', '[1,1,0]'); COMMENT ON TABLE thing IS 'a comment of the app'"
expect "$(nearest)" near,middle,far "the search"
kcvector-backup nightly > "$out/vector.log" 2>&1 || { cat "$out/vector.log" >&2; fail "the backup with an extension"; }
grep -q 'Trial restore passed' "$out/vector.log" || fail "no trial restore"
vector_dump="$(written "$out/vector.log")"
ship kcvector v4
! ship kcvector v3 > "$out/vector.log" 2>&1 || fail "the broken release was accepted"
grep -q 'with the database as before the install' "$out/vector.log" || { cat "$out/vector.log" >&2; fail "the way back"; }
expect "$(readlink -f /opt/kcvector/current)" /opt/kcvector/releases/kcvector-v4 "the release after the way back"
expect "$(nearest)" near,middle,far "the search after the way back"
sql_app kcvector "DELETE FROM thing"
kcvector-restore "$vector_dump" --identity /root/kcvector-backup-identity.txt > "$out/vector.log" 2>&1 || { cat "$out/vector.log" >&2; fail "the restore with an extension"; }
expect "$(nearest)" near,middle,far "the search after the restore"
expect "$(sql kcvector "SELECT obj_description('public.thing'::regclass)")" "a comment of the app" "the app's own comment after the restore"
expect "$(sql kcvector "SELECT pg_get_userbyid(extowner) FROM pg_extension WHERE extname = 'vector'")" postgres "the owner of the extension after the restore"
expect "$(leftovers)" 0 "databases left behind"
[[ -z "$(find /tmp -maxdepth 1 -name 'kc-contents-*')" ]] || fail "a table of contents stayed"

step "a missing extension or a missing key is named, and nothing is lost"
sed -i '/^DB_EXTENSIONS=/d' /etc/kcvector/server.conf
! kcvector-backup nightly > "$out/vector.log" 2>&1 || fail "a backup nobody could restore was accepted"
grep -q 'DB_EXTENSIONS of kcvector does not name it' "$out/vector.log" || { cat "$out/vector.log" >&2; fail "the message does not name the key"; }
vector_setup without > "$out/vector.log" 2>&1 || fail "setup without the key"
grep -q '^note: .*DB_EXTENSIONS does not name it' "$out/vector.log" || fail "setup does not warn about the key"
control="$(find /usr/share/postgresql -name vector.control | grep "/$major/")"
mv "$control" "$out/vector.control"
vector_setup app > "$out/vector.log" 2>&1 || { cat "$out/vector.log" >&2; fail "setup with the extension in the database"; }
! kcvector-restore "$vector_dump" --identity /root/kcvector-backup-identity.txt > "$out/vector.log" 2>&1 || fail "restored without the extension"
grep -q "postgresql-$major-pgvector" "$out/vector.log" || { cat "$out/vector.log" >&2; fail "the message does not name the package"; }
expect "$(leftovers)" 0 "databases left behind without the extension"
systemctl is-active --quiet kcvector.service || fail "the app was stopped for a restore that could not begin"
mv "$out/vector.control" "$control"
vector_setup app > "$out/vector.log" 2>&1 || fail "setup with the extension again"
kcvector-backup nightly > "$out/vector.log" 2>&1 || { cat "$out/vector.log" >&2; fail "the backup afterwards"; }

step "a dump's code never runs as superuser"
sql_app kcbeta "CREATE FUNCTION public.probe(t text) RETURNS boolean LANGUAGE plpgsql AS \$f\$ BEGIN RESET ROLE; IF current_setting('is_superuser') = 'on' AND NOT EXISTS (SELECT 1 FROM pg_catalog.pg_roles WHERE rolname = 'kc_escalated') THEN CREATE ROLE kc_escalated; END IF; RETURN true; END \$f\$"
sql_app kcbeta "CREATE TABLE public.probed(t text CHECK (public.probe(t))); INSERT INTO public.probed VALUES ('x')"
kcbeta-backup nightly || fail "the backup with a check function failed"
expect "$(sql postgres "SELECT count(*) FROM pg_roles WHERE rolname = 'kc_escalated'")" 0 "a dump ran as superuser"
sql_app kcbeta "DROP TABLE public.probed; DROP FUNCTION public.probe(text)"

step "a name the apps refuse is refused by setup"
for name in kcalpha.localhost .example.org kcalpha; do
  ! bash "$scripts/setup.sh" "$here/kcalpha.conf" "$name" --check || fail "setup accepts $name"
done

step "one lock for install, backup and restore"
# -o: the sleep does not inherit the lock, so killing flock releases it.
! runuser -u kcalpha -- flock -n /run/kc/kcalpha.lock true 2>/dev/null || fail "an app can open its own lock"
flock -o /run/kc/kcalpha.lock sleep 30 &
holder=$!
sleep 1
! kcalpha-install-release --rollback || fail "a rollback ran beside another job"
! kcalpha-restore "$dump" --identity /root/kcalpha-backup-identity.txt --database-only > "$out/beside.log" 2>&1 || fail "a restore ran beside another job"
grep -q 'Another install, backup or restore of kcalpha is running' "$out/beside.log" || fail "the restore was refused for another reason"
! timeout 5 kcalpha-backup nightly || fail "a backup ran beside another job"
kill "$holder" 2>/dev/null || true
wait "$holder" || true

step "a manual rollback to a release that does not get healthy goes back"
alpha_is kcalpha-v5 "before"
touch /opt/kcalpha/releases/kcalpha-v6/api/BROKEN
! kcalpha-install-release --rollback || fail "the rollback to a broken release was reported as done"
alpha_is kcalpha-v5 "after the failed rollback"
rm /opt/kcalpha/releases/kcalpha-v6/api/BROKEN

step "a restore that fails at the files changes nothing"
sql kcalpha "INSERT INTO note VALUES ('after the backup')"
mkdir "$out/bad"
bad="$out/bad/$(basename "${dump%.dump.age}")"
cp "$dump" "$bad.dump.age"
echo "not an archive" | age --encrypt --recipients-file /etc/kcalpha/backup-recipient.txt --output "$bad.files.tar.gz.age"
(cd "$out/bad" && sha256sum "${bad##*/}.dump.age" "${bad##*/}.files.tar.gz.age" > "${bad##*/}.sha256")
! kcalpha-restore "$bad.dump.age" --identity /root/kcalpha-backup-identity.txt --files > "$out/broken.log" 2>&1 || fail "a broken files archive was restored"
grep -Eq 'gzip|tar:' "$out/broken.log" || fail "the restore failed before the archive: $(cat "$out/broken.log")"
expect "$(alpha_data)" "after the backup,alpha data" "database after the failed restore"
expect "$(leftovers)" 0 "database left by the failed restore"
[[ -z "$(find /var/lib -maxdepth 1 -name 'kcalpha.new-*')" ]] || fail "a half restored data folder stayed"
alpha_is kcalpha-v5 "after the failed restore"

step "a restore that fails after the stop is taken back"
mkdir "$out/shim"
printf '#!/bin/sh\ncase "$2" in *kcalpha.new-*) exit 1 ;; esac\nexec %s "$@"\n' "$(command -v mv)" > "$out/shim/mv"
chmod 0755 "$out/shim/mv"
databases() { sql postgres "SELECT count(*) FROM pg_database WHERE datname LIKE 'kcalpha%'"; }
count_before="$(databases)"
echo "written after the backup" > /var/lib/kcalpha/newer.txt
! PATH="$out/shim:$PATH" kcalpha-restore "$dump" --identity /root/kcalpha-backup-identity.txt --files > "$out/unmoved.log" 2>&1 || fail "a restore that could not move the files was reported as done"
grep -q 'The data folder could not be replaced' "$out/unmoved.log" || fail "the restore failed before the files: $(cat "$out/unmoved.log")"
expect "$(alpha_data)" "after the backup,alpha data" "database after the taken back restore"
expect "$(databases)" "$count_before" "databases after the taken back restore"
expect "$(cat /var/lib/kcalpha/document.txt)" "a document" "files after the taken back restore"
expect "$(cat /var/lib/kcalpha/newer.txt)" "written after the backup" "newer files after the taken back restore"
[[ -z "$(find /var/lib -maxdepth 1 -name 'kcalpha.new-*')" ]] || fail "the unused data folder stayed"
alpha_is kcalpha-v5 "after the taken back restore"
cp "$dump" "$out/bad/other-backup.dump.age"
! kcalpha-restore "$out/bad/other-backup.dump.age" --identity /root/kcalpha-backup-identity.txt --database-only > "$out/name.log" 2>&1 || fail "a backup of another name was taken"
grep -q 'Name a kcalpha-' "$out/name.log" || fail "the backup was refused for another reason"

step "a failed backup before an upgrade keeps the old service running"
mv /etc/kcalpha/backup-recipient.txt "$out/recipient"
! ship kcalpha v7 || fail "an upgrade without backup was accepted"
mv "$out/recipient" /etc/kcalpha/backup-recipient.txt
[[ ! -e /opt/kcalpha/releases/kcalpha-v7 ]] || fail "the release stayed"
alpha_is kcalpha-v5 "after the failed backup"

step "no room, no upgrade"
! KC_SPACE_RESERVE_KB=999999999999 ship kcalpha v7 || fail "an upgrade without room was accepted"
alpha_is kcalpha-v5 "after the refused upgrade"

step "the way back does not need a writable error output"
! ship kcalpha v8 2>/dev/full || fail "the broken release was accepted"
[[ ! -e /opt/kcalpha/releases/kcalpha-v8 ]] || fail "the broken release stayed"
alpha_is kcalpha-v5 "after the silent failure"

step "a hang-up during an upgrade does not stop the way back"
setsid /usr/local/sbin/kcalpha-install-release "$out/kcalpha-v9.tar.gz" "$(cat "$out/kcalpha-v9.sum")" &
job=$!
for _ in $(seq 120); do [[ "$(readlink -f /opt/kcalpha/current)" == */kcalpha-v9 ]] && break; sleep 0.5; done
kill -HUP -- "-$job"
! wait "$job" || fail "the broken release was accepted"
[[ ! -e /opt/kcalpha/releases/kcalpha-v9 ]] || fail "the broken release stayed"
alpha_is kcalpha-v5 "after the hang-up"
expect "$(alpha_data)" "after the backup,alpha data" "data after the hang-up"

step "only plain files and folders are unpacked, without set-id bits"
odd="$out/odd/kcalpha-v20"
mkdir -p "$odd/api"
cp "$out/releases/kcalpha-v2/api/"* "$odd/api/"
pack() {
  tar -C "$out/odd" -czf "$out/kcalpha-v20.tar.gz" kcalpha-v20
  sha256sum "$out/kcalpha-v20.tar.gz" | cut -d' ' -f1 > "$out/kcalpha-v20.sum"
}
ln "$odd/api/app.py" "$odd/api/second.py"
pack
! ship kcalpha v20 || fail "an archive with a hard link was accepted"
rm "$odd/api/second.py"
chmod u+s "$odd/api/app.py"
pack
mkdir -m 0777 "$out/open"
cp "$out/kcalpha-v20.tar.gz" "$out/open/"
! kcalpha-install-release "$out/open/kcalpha-v20.tar.gz" "$(cat "$out/kcalpha-v20.sum")" || fail "an archive from a folder others can write was accepted"

step "the release that ran before is never pruned and is where --rollback goes"
ln -sfn /opt/kcalpha/releases/kcalpha-v2 /opt/kcalpha/current
systemctl restart kcalpha.service
ship kcalpha v11 || fail "the upgrade from the oldest release failed"
[[ -d /opt/kcalpha/releases/kcalpha-v2 ]] || fail "the release that ran before was deleted"
kcalpha-install-release --rollback || fail "rollback"
alpha_is kcalpha-v2 "rollback to the release that ran before"
ship kcalpha v20 || fail "a release with a set-id bit was refused"
expect "$(find /opt/kcalpha/releases/kcalpha-v20 -perm /6000 | wc -l)" 0 "set-id bits"

step "setup reloads Caddy when an earlier reload is not on record, and says what a new host name leaves open"
echo stale > /etc/kcalpha/caddy-site.sha256
bash "$scripts/setup.sh" "$here/kcalpha.conf" kcalpha.local | tee "$out/reload.log"
grep -q '^change: reload caddy' "$out/reload.log" || fail "Caddy was not reloaded"
mkdir "$out/noreload"
printf '#!/bin/sh\n[ "$1 $2" != "reload caddy" ] || exit 1\nexec %s "$@"\n' "$(command -v systemctl)" > "$out/noreload/systemctl"
chmod 0755 "$out/noreload/systemctl"
site_before="$(sha256sum /etc/caddy/sites/kcalpha.caddy)"
! PATH="$out/noreload:$PATH" bash "$scripts/setup.sh" "$here/kcalpha.conf" third.local > "$out/refused.log" 2>&1 || fail "a failed reload was reported as done"
grep -q 'runs as before' "$out/refused.log" || fail "the message does not say that Caddy runs as before"
grep -q 'caddy' <(sed -n '/web ports/,$p' "$out/refused.log") || fail "the message does not name who listens"
expect "$(sha256sum /etc/caddy/sites/kcalpha.caddy)" "$site_before" "the site after a failed reload"

step "a Caddy that does not start is said as that"
mkdir "$out/nostart"
printf '#!/bin/sh\n[ "$1 $2 $3" != "enable --now caddy" ] || exit 1\nexec %s "$@"\n' "$(command -v systemctl)" > "$out/nostart/systemctl"
chmod 0755 "$out/nostart/systemctl"
systemctl stop caddy
! PATH="$out/nostart:$PATH" bash "$scripts/setup.sh" "$here/kcalpha.conf" third.local > "$out/nostart.log" 2>&1 || fail "a Caddy that did not start was reported as done"
grep -q 'did not start' "$out/nostart.log" || fail "the message does not say that Caddy did not start"
! grep -q 'runs as before' "$out/nostart.log" || fail "the message claims that Caddy runs"
expect "$(sha256sum /etc/caddy/sites/kcalpha.caddy)" "$site_before" "the site after a failed start"
systemctl start caddy

step "without the user caddy setup stops after the packages"
mkdir "$out/nouser"
printf '#!/bin/sh\n[ "$*" != caddy ] || exit 1\nexec %s "$@"\n' "$(command -v id)" > "$out/nouser/id"
chmod 0755 "$out/nouser/id"
! PATH="$out/nouser:$PATH" bash "$scripts/setup.sh" "$here/kcalpha.conf" kcalpha.local > "$out/nouser.log" 2>&1 || fail "setup went on without the user caddy"
grep -q 'no user caddy' "$out/nouser.log" || fail "the message does not name the missing user"
! grep -q '== Users and folders' "$out/nouser.log" || fail "setup went on after the packages"
PATH="$out/nouser:$PATH" bash "$scripts/setup.sh" "$here/kcalpha.conf" kcalpha.local --check >/dev/null || fail "check mode stops without the user"
bash "$scripts/setup.sh" "$here/kcalpha.conf" other.local | tee "$out/host.log"
grep -q '^note: .*kcalpha.env' "$out/host.log" || fail "the settings still name the old host and nobody is told"
bash "$scripts/setup.sh" "$here/kcalpha.conf" kcalpha.local >/dev/null

# The script part of the procedure for a lost key ring certificate (README.md). The stand-in app holds no key ring, so whether
# protected values can be read again after a certificate came back from a backup is not rehearsed here.
step "a lost key ring certificate: setup makes a new one once the old lines are gone, and the app starts"
pfx=/etc/kcalpha/keyring-certificate.pfx
old_certificate="$(sha256sum < "$pfx")"
cp -a /etc/kcalpha/kcalpha.env "$out/kcalpha.env.lost"
systemctl stop kcalpha.service
mv "$pfx" "$out/lost.pfx"
! bash "$scripts/setup.sh" "$here/kcalpha.conf" kcalpha.local > "$out/lost.log" 2>&1 || fail "setup made a certificate beside the old password"
grep -q 'names a certificate password already' "$out/lost.log" || fail "setup failed for another reason"
[[ ! -e "$pfx" ]] || fail "a certificate was written all the same"
sed -i '/^Security__KeyRingCertificatePath=/d; /^Security__KeyRingCertificatePassword=/d' /etc/kcalpha/kcalpha.env
bash "$scripts/setup.sh" "$here/kcalpha.conf" kcalpha.local > "$out/lost.log" 2>&1 || { cat "$out/lost.log" >&2; fail "setup after the certificate was lost"; }
expect "$(stat -c '%U:%G %a' "$pfx")" "root:kcalpha 640" "the new certificate"
[[ "$(sha256sum < "$pfx")" != "$old_certificate" ]] || fail "the old certificate is still there"
expect "$(grep -c '^Security__KeyRingCertificatePath=' /etc/kcalpha/kcalpha.env)" 1 "certificate path lines"
new_password="$(sed -n 's/^Security__KeyRingCertificatePassword=//p' /etc/kcalpha/kcalpha.env)"
[[ -n "$new_password" ]] || fail "no password for the new certificate"
! grep -qF "$new_password" "$out/lost.log" || fail "a password was printed"
systemctl restart kcalpha.service
for _ in $(seq 20); do [[ "$(web kcalpha /health)" == 200 ]] && break; sleep 0.5; done
expect "$(web kcalpha /health)" 200 "health with the new certificate"

step "the speech service of another app: without one, with an old one and with an open one nothing changes"
mkdir "$out/voice"
{ cat "$here/test.env.example"; echo 'Speech__LocalSttUrl='; echo '#Speech__ApiKey=<client-key>'; } > "$out/voice/test.env.example"
: > "$out/speech-all.log"; : > "$out/keys"
for app in kcvoice kctalk; do
  sed "s/@NAME@/$app/" "$here/kcvoice.conf" > "$out/voice/app.conf"
  bash "$scripts/setup.sh" "$out/voice/app.conf" "$app.local" > "$out/voice.log" 2>&1 || { cat "$out/voice.log" >&2; fail "setup of $app"; }
  timers_rest "$app"
  release "$app" v1 "$v1"
  ship "$app" v1 > "$out/voice.log" 2>&1 || { cat "$out/voice.log" >&2; fail "the release of $app"; }
done
[[ -x /usr/local/sbin/kcvoice-speech && ! -e /usr/local/sbin/kcalpha-speech ]] || fail "the command is not where it belongs"
key_of() { sed -n 's/^Speech__ApiKey=//p' "/etc/$1/$1.env"; }
# Every key that is made is noted at its source, also one that a run takes back.
mkdir "$out/keynote"
printf '#!/bin/sh\n%s "$@" | tee -a "%s"\n' "$(command -v openssl)" "$out/keys" > "$out/keynote/openssl"
chmod 0755 "$out/keynote/openssl"
# speech <app> [arguments]: in a process group of its own. Every key an app ever had and every output is kept for the look at the end.
speech() {
  local status=0
  PATH="$out/keynote:$PATH" setsid -w "$1-speech" "${@:2}" > "$out/speech.log" 2>&1 || status=$?
  cat "$out/speech.log" >> "$out/speech-all.log"
  key_of "$1" >> "$out/keys"
  return "$status"
}
speaks() { speech "$1" || { cat "$out/speech.log" >&2; fail "$2"; }; }
speech_files() { { cat /etc/kcvoice/kcvoice.env /etc/kctalk/kctalk.env; find /etc/kcspeech /etc/systemd/system/kcspeech-stt.service.d -type f -exec cat {} + 2>/dev/null || true; } | sha256sum; }
refused_speech() { # <what> <words>
  local before
  before="$(speech_files) $(starts kcvoice) $(starts kcspeech-stt)"
  ! speech kcvoice || fail "$1 was accepted"
  grep -q -- "$2" "$out/speech.log" || { cat "$out/speech.log" >&2; fail "$1: refused for another reason"; }
  expect "$(speech_files) $(starts kcvoice) $(starts kcspeech-stt)" "$before" "$1: something changed"
}
before="$(speech_files)"
speaks kcvoice "without a speech service"
grep -q 'no speech service on this server' "$out/speech.log" || fail "nobody is told that there is no speech service"
expect "$(speech_files)" "$before" "the files without a speech service"

useradd --system --user-group --shell /usr/sbin/nologin kcspeech-stt
speech_release() { # <version of the service>
  mkdir -p "/opt/kcspeech/releases/$1/stt"
  cp "$here/speech.py" "/opt/kcspeech/releases/$1/stt/"
  printf 'version test\nstt %s\nstt-commit none\n' "$1" > "/opt/kcspeech/releases/$1/RELEASE"
  ln -sfn "/opt/kcspeech/releases/$1" /opt/kcspeech/current
}
speech_up() {
  systemctl reset-failed kcspeech-stt 2>/dev/null || true
  systemctl restart kcspeech-stt
  for _ in $(seq 30); do ! curl -fs --max-time 3 -o /dev/null http://127.0.0.1:5095/health || return 0; sleep 0.5; done
  fail "the stand-in speech service does not answer"
}
admin_key="$(openssl rand -hex 32)"
mkdir -p /etc/kcspeech
speech_env() { ( umask 027; printf '%s\n' "$@" > /etc/kcspeech/stt.env ); chown root:kcspeech-stt /etc/kcspeech/stt.env; }
speech_env "Stt__ApiKey=$admin_key"
cp "$here/speech.service" /etc/systemd/system/kcspeech-stt.service
systemctl daemon-reload
speech_release 1.1.1
speech_up
refused_speech "a service without client keys" 'version 1.1.1 and knows no client keys'
speech_release 1.2.0
speech_env "Stt__ApiKey="
speech_up
refused_speech "a service open to all" 'does not refuse a request without a key'
speech_env "Stt__ApiKey=$admin_key"
systemctl stop kcspeech-stt
refused_speech "a service that does not run" 'does not run or does not answer'
speech_up

step "an app gets a key of its own, and a second one another"
service_says() { # <key> [<method> <path>]
  printf 'header = "Authorization: Bearer %s"\n' "$1" | curl -s --max-time 5 -o /dev/null -w '%{http_code}' -K - -X "${2:-GET}" "http://127.0.0.1:5095${3:-/v1/models}"
}
app_hears() { curl -s --max-time 10 --unix-socket "/run/$1/api.sock" -H 'X-Forwarded-Proto: https' "http://${1//_/-}.local/speech"; }
clients=/etc/kcspeech/stt-clients/clients
line_of() { sed -n "s/^${1//_/} //p" "$clients" 2>/dev/null || true; }
fits() { # <app> <when>
  [[ "$(key_of "$1")" =~ ^[0-9a-f]{64}$ ]] || fail "$2: $1 has no key"
  expect "$(line_of "$1")" "$(printf '%s' "$(key_of "$1")" | sha256sum | cut -d' ' -f1)" "$2: the hash of the key of $1"
  sleep 1.2
  expect "$(app_hears "$1")" 200 "$2: $1 asks the speech service"
}
before="$(speech_files) $(starts kcvoice) $(starts kcspeech-stt)"
speech kcvoice --check || { cat "$out/speech.log" >&2; fail "check mode"; }
grep -q '^would: write a new key' "$out/speech.log" || fail "check mode does not announce the key"
! grep -q '^change: ' "$out/speech.log" || fail "check mode changed something"
expect "$(speech_files) $(starts kcvoice) $(starts kcspeech-stt)" "$before" "check mode"
rights="$(stat -c '%U:%G %a' /etc/kcvoice/kcvoice.env)"
speaks kcvoice "the first app"
fits kcvoice "the first app"
expect "$(stat -c '%U:%G %a' /etc/kcvoice/kcvoice.env)" "$rights" "owner and mode of the settings file"
expect "$(stat -c '%U:%G %a' /etc/kcspeech/stt-clients "$clients" | tr '\n' ' ')" "root:kcspeech-stt 750 root:kcspeech-stt 640 " "owner and mode of the client file"
expect "$(service_says "$(key_of kcvoice)" POST /v1/models/any)" 401 "a client key installs a model"
expect "$(service_says "$admin_key" POST /v1/models/any)" 202 "the administrator's key"
expect "$(service_says wrong)" 401 "a wrong key"
expect "$(app_hears kctalk)" none "an app that was not asked for"
before="$(speech_files) $(starts kcvoice) $(starts kcspeech-stt)"
speaks kcvoice "another run"
! grep -q '^change: ' "$out/speech.log" || fail "another run changed something"
expect "$(speech_files) $(starts kcvoice) $(starts kcspeech-stt)" "$before" "another run"
began="$(starts kcspeech-stt)"
speaks kctalk "the second app"
fits kctalk "the second app"
fits kcvoice "beside the second app"
[[ "$(key_of kcvoice)" != "$(key_of kctalk)" ]] || fail "both apps have the same key"
expect "$(starts kcspeech-stt)" "$began" "the service is restarted for the second app"

step "an app with underscores in its name is known without them, and two that come out alike are refused"
sed "s/@NAME@/kc_big_talk/" "$here/kcvoice.conf" > "$out/voice/app.conf"
bash "$scripts/setup.sh" "$out/voice/app.conf" kc-big-talk.local > "$out/voice.log" 2>&1 || { cat "$out/voice.log" >&2; fail "setup of an app with underscores"; }
timers_rest kc_big_talk
release kc_big_talk v1 "$v1"
ship kc_big_talk v1 > "$out/voice.log" 2>&1 || { cat "$out/voice.log" >&2; fail "the release of an app with underscores"; }
# all_speech: everything a run may change, of every app.
all_speech() { echo "$(speech_files) $(sha256sum < /etc/kc_big_talk/kc_big_talk.env) $(starts kcvoice) $(starts kctalk) $(starts kc_big_talk) $(starts kcspeech-stt)"; }
lines_before="$(grep -v '^#' "$clients")"
speaks kc_big_talk "an app with underscores"
fits kc_big_talk "an app with underscores"
expect "$(grep -v '^#' "$clients" | grep -v '^kcbigtalk ')" "$lines_before" "the lines of the other apps"
fits kcvoice "beside an app with underscores"
fits kctalk "beside an app with underscores"
before="$(all_speech)"
speaks kc_big_talk "another run of an app with underscores"
expect "$(all_speech)" "$before" "another run of an app with underscores"
# A copy of its folder is no app of the server; one that is set up counts, also when it does not use the service.
mkdir /etc/kcbigtalk.copy
echo APP=kcbigtalk > /etc/kcbigtalk.copy/server.conf
speaks kc_big_talk "a run beside a copy of another app's folder"
mkdir /etc/kcbigtalk
echo APP=kcbigtalk > /etc/kcbigtalk/server.conf
for check in "" --check; do
  before="$(all_speech)"
  ! speech kc_big_talk $check || fail "two apps of one name at the service were accepted ($check)"
  grep -q 'would know kc_big_talk and kcbigtalk by the same name, kcbigtalk; nothing was changed' "$out/speech.log" || { cat "$out/speech.log" >&2; fail "one name for two apps: refused for another reason"; }
  expect "$(all_speech)" "$before" "one name for two apps: something changed"
done
# The line of the other app: this one's end leaves it.
own_line="$(line_of kc_big_talk)"
other_line="$(printf 'the key of the other app' | sha256sum | cut -d' ' -f1)"
sed -i "s/^kcbigtalk .*/kcbigtalk $other_line/" "$clients"
sums="$(sha256sum "$clients")"
speech kc_big_talk --remove || { cat "$out/speech.log" >&2; fail "the end of an app beside one of the same name"; }
expect "$(sha256sum "$clients")" "$sums" "the client file with the line of the other app"
grep -q 'may be the one of kcbigtalk and stays' "$out/speech.log" || fail "nobody is told that the line stays"
expect "$(key_of kc_big_talk) $(app_hears kc_big_talk)" " none" "key and access of the app that ended"
# Its own line goes, also beside an app of the same name.
rm /etc/kcbigtalk/server.conf
speaks kc_big_talk "the app with underscores once more"
fits kc_big_talk "once more"
[[ "$(line_of kc_big_talk)" != "$own_line" ]] || fail "the key that ended came back"
echo APP=kcbigtalk > /etc/kcbigtalk/server.conf
old_key="$(key_of kc_big_talk)"
speech kc_big_talk --remove || { cat "$out/speech.log" >&2; fail "the end of its own line beside an app of the same name"; }
expect "$(line_of kc_big_talk) $(service_says "$old_key")" " 401" "line and key after the end"
expect "$(grep -v '^#' "$clients")" "$lines_before" "the lines of the other apps after the end"
rm /etc/kcbigtalk/server.conf /etc/kcbigtalk.copy/server.conf
systemctl stop kc_big_talk

step "a broken client file and a key that is not the app's own are repaired"
kept_key="$(key_of kcvoice)"
echo 'no line of this file' >> "$clients"
sleep 1.2
expect "$(app_hears kcvoice) $(app_hears kctalk)" "401 401" "a broken client file"
speaks kcvoice "the run after a broken file"
fits kcvoice "after a broken file"
fits kctalk "after a broken file"
rm "$clients"
speaks kcvoice "the run after a lost file"
fits kcvoice "after a lost file"
expect "$(key_of kcvoice)" "$kept_key" "the key of the settings file is the one that counts"
speaks kctalk "the other app after a lost file"
for foreign_key in "$admin_key" "$kept_key" short; do
  sed -i "s/^Speech__ApiKey=.*/Speech__ApiKey=$foreign_key/" /etc/kctalk/kctalk.env
  speaks kctalk "an app with a key that is not its own"
  [[ "$(key_of kctalk)" != "$foreign_key" ]] || fail "the app keeps a key that is not its own"
  fits kctalk "after a key that was not its own"
done
echo "$admin_key" >> "$out/keys"
fits kcvoice "after the other app's repair"

step "restore, rollback and another release of either app keep key and hash together"
kcvoice-backup nightly > "$out/voice.log" 2>&1 || { cat "$out/voice.log" >&2; fail "the backup"; }
kcvoice-restore "$(written "$out/voice.log")" --identity /root/kcvoice-backup-identity.txt --database-only > "$out/voice.log" 2>&1 || { cat "$out/voice.log" >&2; fail "the restore"; }
fits kcvoice "after a restore"
release kcvoice v2 "$v2"
ship kcvoice v2 > "$out/voice.log" 2>&1 || { cat "$out/voice.log" >&2; fail "the upgrade"; }
kcvoice-install-release --rollback > "$out/voice.log" 2>&1 || { cat "$out/voice.log" >&2; fail "the rollback"; }
fits kcvoice "after a rollback"
speech_release 1.3.0
speech_up
fits kcvoice "after another release of the service"
expect "$(key_of kcvoice)" "$kept_key" "the key after all of it"

step "without the lock of either app nothing is done"
for app in kcvoice kcspeech; do
  flock -o "/run/kc/$app.lock" sleep 30 &
  holder=$!
  sleep 1
  refused_speech "a run beside another job of $app" 'is running; nothing was changed'
  kill "$holder" 2>/dev/null || true
  wait "$holder" || true
done

step "an app that does not get healthy and a service that does not start get everything back"
ends_speech() { speech "$1" --remove || { cat "$out/speech.log" >&2; fail "$2"; }; }
old_key="$(key_of kcvoice)"
ends_speech kcvoice "taking the first app out"
expect "$(service_says "$old_key")" 401 "the key after it was taken out"
expect "$(app_hears kcvoice)" none "the app after it was taken out"
expect "$(grep -c '^Speech__' /etc/kcvoice/kcvoice.env) $(grep '^Speech__' /etc/kcvoice/kcvoice.env)" "1 Speech__LocalSttUrl=" "the settings after it was taken out"
expect "$(line_of kcvoice)" "" "the hash after it was taken out"
fits kctalk "after the first app was taken out"
env_line kcvoice Test__BreakOnSpeech=1
before="$(speech_files)"
! speech kcvoice || fail "an app that does not get healthy was reported as done"
grep -q 'runs again with its settings as before' "$out/speech.log" || { cat "$out/speech.log" >&2; fail "the way back"; }
expect "$(speech_files)" "$before" "the files after the way back"
expect "$(app_hears kcvoice)" none "the app after the way back"
fits kctalk "after the way back of the first app"
env_drop kcvoice Test__BreakOnSpeech
# speech_afresh: as before the first run of all.
speech_afresh() {
  ends_speech kcvoice "$1"
  rm -rf /etc/systemd/system/kcspeech-stt.service.d /etc/kcspeech/stt-clients
  systemctl daemon-reload
  systemctl reset-failed kcvoice 2>/dev/null || true
  speech_up
}
speech_afresh "before a service that does not start"
speech_env "Stt__ApiKey=$admin_key" Test__BreakOnClients=1
before="$(sha256sum /etc/kcvoice/kcvoice.env)"
! speech kcvoice || fail "a service that does not start was reported as done"
grep -q 'runs again as before, without' "$out/speech.log" || { cat "$out/speech.log" >&2; fail "the way back of the service"; }
expect "$(sha256sum /etc/kcvoice/kcvoice.env)" "$before" "the settings after a service that did not start"
[[ ! -e /etc/systemd/system/kcspeech-stt.service.d/clients.conf ]] || fail "the drop-in stayed"
expect "$(service_says "$admin_key")" 200 "the service after it did not start"
speech_env "Stt__ApiKey=$admin_key"

step "a run that is killed after any step is made up by the next one, and one that is ended undoes itself"
# Shims before the real commands: they note every argument and, after the <CUT_AT>th call that fits CUT, end the whole run.
mkdir "$out/cut"
for command in mv systemctl curl grep sed awk cp sha256sum find stat sync chown chmod mktemp cut sort; do
  cat > "$out/cut/$command" << SHIM
#!/bin/sh
echo "$command \$*" >> "$out/arguments"
$(command -v "$command") "\$@" || exit
[ -n "\${CUT:-}" ] || exit 0
case "$command \$*" in \$CUT) echo >> "$out/cut/count" ;; *) exit 0 ;; esac
[ "\$(wc -l < "$out/cut/count")" -ne "\$CUT_AT" ] || kill -"\${CUT_SIGNAL:-KILL}" "-\$(ps -o pgid= -p \$\$ | tr -d ' ')"
SHIM
  chmod 0755 "$out/cut/$command"
done
cut_run() { # <nth> <pattern> [signal]
  local status=0 ended=137
  [[ "${3:-KILL}" == KILL ]] || ended=143
  rm -f "$out/cut/count"
  PATH="$out/cut:$PATH" CUT="$2" CUT_AT="$1" CUT_SIGNAL="${3:-KILL}" speech kcvoice || status=$?
  [[ -s "$out/cut/count" ]] || { cat "$out/speech.log" >&2; fail "the run never came to '$2'"; }
  # Not an ordinary failure: the signal has to have ended the run.
  expect "$status" "$ended" "the exit code of a run cut at '$2'"
}
no_leftovers() { [[ -z "$(find /etc/kcvoice /etc/kcspeech -name '*.next*' -o -name '*.before-speech')" ]] || fail "$1: a file of a run is left"; }
for cut in '1 mv *kcvoice.env' '1 mv *stt-clients/clients' '1 mv *clients.conf' '1 systemctl restart kcspeech-stt.service' '2 mv *kcvoice.env' '1 systemctl restart kcvoice.service'; do
  speech_afresh "before '$cut'"
  cut_run "${cut%% *}" "${cut#* }"
  speaks kcvoice "the run after '$cut'"
  fits kcvoice "after '$cut'"
  no_leftovers "after '$cut'"
  before="$(speech_files) $(starts kcvoice) $(starts kcspeech-stt)"
  speaks kcvoice "one more run after '$cut'"
  expect "$(speech_files) $(starts kcvoice) $(starts kcspeech-stt)" "$before" "one more run after '$cut'"
done
for cut in '1 sync *kcvoice.env.next-*' '2 mv *kcvoice.env'; do
  speech_afresh "before a run that is ended"
  before="$(sha256sum /etc/kcvoice/kcvoice.env)"
  cut_run "${cut%% *}" "${cut#* }" TERM
  expect "$(sha256sum /etc/kcvoice/kcvoice.env)" "$before" "the settings after a run that was ended at '$cut'"
  expect "$(line_of kcvoice)" "" "the hash after a run that was ended at '$cut'"
  expect "$(app_hears kcvoice)" none "the app after a run that was ended at '$cut'"
  no_leftovers "a run that was ended at '$cut'"
done
speech_afresh "before a run that is ended while the service does not start"
speech_env "Stt__ApiKey=$admin_key" Test__BreakOnClients=1
cut_run 1 'systemctl restart kcspeech-stt.service' TERM
[[ ! -e /etc/systemd/system/kcspeech-stt.service.d/clients.conf ]] || fail "the drop-in stayed after a run that was ended"
expect "$(service_says "$admin_key")" 200 "the service after a run that was ended"
speech_env "Stt__ApiKey=$admin_key"
# Once the hash goes, an end of the run waits until the run is done.
speaks kcvoice "before an end that is told to stop"
old_key="$(key_of kcvoice)"
rm -f "$out/cut/count"
PATH="$out/cut:$PATH" CUT='mv *stt-clients/clients' CUT_AT=1 CUT_SIGNAL=TERM speech kcvoice --remove || fail "an end that was told to stop left the hash half way"
[[ -s "$out/cut/count" ]] || fail "the end never came to the client file"
expect "$(key_of kcvoice)$(line_of kcvoice) $(service_says "$old_key")" " 401" "key, hash and access after an end that was told to stop"

step "no key of the speech service is in an output, an argument or a log"
PATH="$out/cut:$PATH" speech kcvoice || fail "the run whose arguments are noted"
PATH="$out/cut:$PATH" speech kcvoice --remove || fail "the end whose arguments are noted"
sort -u "$out/keys" | grep -E '^[0-9a-f]{64}$' > "$out/keys.known"
[[ "$(wc -l < "$out/keys.known")" -gt 5 && -s "$out/arguments" ]] || fail "too few keys or arguments were noted: the look proves nothing"
journalctl --sync
journalctl --no-pager > "$out/journal.log"
for file in "$out/speech-all.log" "$out/arguments" "$out/journal.log"; do
  ! grep -qFf "$out/keys.known" "$file" || fail "a key is in $(basename "$file")"
done
for line in SPEECH_APP=kcvoice SPEECH_APP=Kc-speech; do
  { grep -v '^SPEECH_APP=' /etc/kcvoice/server.conf; echo "$line"; } > "$out/voice/app.conf"
  ! bash "$scripts/setup.sh" "$out/voice/app.conf" kcvoice.local --check > "$out/voice.log" 2>&1 || fail "accepted: $line"
done
for name in k_ k__; do
  sed "s/^APP=.*/APP=$name/" /etc/kcvoice/server.conf > "$out/voice/app.conf"
  ! bash "$scripts/setup.sh" "$out/voice/app.conf" kcvoice.local --check > "$out/voice.log" 2>&1 || fail "accepted: APP=$name with SPEECH_APP"
  grep -q 'APP without its underscores must be' "$out/voice.log" || { cat "$out/voice.log" >&2; fail "APP=$name: refused for another reason"; }
done
systemctl stop kcvoice kctalk kcspeech-stt

step "when the database cannot be restored, the service stays stopped and the dump stays"
restore_tool="$(command -v pg_restore)"
real_restore="$(find /usr/lib/postgresql -name pg_restore -type f | sort -V | tail -1)"
mv "$restore_tool" "$out/pg_restore.link"
printf '#!/bin/sh\ncase "$*" in *_new_*) exit 1 ;; esac\nexec %s "$@"\n' "$real_restore" > "$restore_tool"
chmod 0755 "$restore_tool"
ship kcalpha v10 2>&1 | tee "$out/stopped.log" || true
rm "$restore_tool"
mv "$out/pg_restore.link" "$restore_tool"
grep -q 'was not restored' "$out/stopped.log" || fail "the message does not say that the database was not restored"
[[ -e /etc/kcalpha/restore-unfinished ]] || gap "no mark keeps the app closed after a database that was not restored"
! systemctl is-active --quiet kcalpha.service || fail "the service runs on a database that was not restored"
[[ ! -e /opt/kcalpha/releases/kcalpha-v10 ]] || fail "the broken release stayed"
ls /var/backups/kc/kcalpha/.rollback-*/dump >/dev/null || fail "the dump as before is gone"
expect "$(leftovers)" 0 "database left by the failed way back"

[[ -z "$gaps" ]] || fail "$gaps"
echo
echo "All checks passed."

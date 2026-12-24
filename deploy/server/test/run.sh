#!/usr/bin/env bash
# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#
# Dry run of the server scripts on a throwaway Ubuntu machine (CI): two stand-in apps side by side; check mode, setup twice,
# install, the proxy rules, separation, upgrade, a broken release with rollback, backup, retention and restore. It creates users,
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

release() { # <app> <version> <migration> [BROKEN] ; RELEASE_TIME sets the time the archive carries
  local folder="$out/releases/$1-$2"
  mkdir -p "$folder/api"
  cp "$here/app.py" "$folder/api/"
  printf '%s\n' "$3" > "$folder/api/migrate.sql"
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
for version in v8 v9 v10; do release kcalpha "$version" "$v2" BROKEN; done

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
bash "$scripts/setup.sh" "$here/kcalpha.conf" kcalpha.local 2>&1 | tee "$out/again.log"
! grep -q '^change: ' "$out/again.log" || fail "the second setup changed something"
password="$(sed -n 's/^Security__KeyRingCertificatePassword=//p' /etc/kcalpha/kcalpha.env)"
[[ -n "$password" ]] || fail "no certificate password"
! grep -qF "$password" "$out"/*.log || fail "a password was printed"
! grep -q 'AGE-SECRET-KEY' "$out"/*.log || fail "a private key was printed"

step "first release"
ship kcalpha v1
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
expect "$(kcbeta-owner --resolve dns.google)" 127.0.0.1 "the owner command resolves like the unit"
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
kcalpha-backup nightly
[[ ! -e "$old" ]] || fail "an old backup stayed"
[[ -e /var/backups/kc/kcalpha/not-ours.txt ]] || fail "a foreign file was deleted"
dump="$(ls -1 /var/backups/kc/kcalpha/kcalpha-nightly-*.dump.age | tail -1)"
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
expect "$(kcalpha-owner --whoami)" kcalpha "the user of the owner command"

step "three releases are kept, by the time of their install"
sleep 1
ship kcalpha v5
sleep 1
ship kcalpha v6
expect "$(ls /opt/kcalpha/releases | tr '\n' ' ')" "kcalpha-v2 kcalpha-v5 kcalpha-v6 " "kept releases"
kcalpha-install-release --rollback
expect "$(readlink -f /opt/kcalpha/current)" /opt/kcalpha/releases/kcalpha-v5 "rollback to the release installed before"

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
! kcalpha-restore "$dump" --identity /root/kcalpha-backup-identity.txt || fail "a restore ran beside another job"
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
! kcalpha-restore "$bad.dump.age" --identity /root/kcalpha-backup-identity.txt --files || fail "a broken files archive was restored"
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
! PATH="$out/shim:$PATH" kcalpha-restore "$dump" --identity /root/kcalpha-backup-identity.txt --files || fail "a restore that could not move the files was reported as done"
expect "$(alpha_data)" "after the backup,alpha data" "database after the taken back restore"
expect "$(databases)" "$count_before" "databases after the taken back restore"
expect "$(cat /var/lib/kcalpha/document.txt)" "a document" "files after the taken back restore"
expect "$(cat /var/lib/kcalpha/newer.txt)" "written after the backup" "newer files after the taken back restore"
[[ -z "$(find /var/lib -maxdepth 1 -name 'kcalpha.new-*')" ]] || fail "the unused data folder stayed"
alpha_is kcalpha-v5 "after the taken back restore"
cp "$dump" "$out/bad/other-backup.dump.age"
! kcalpha-restore "$out/bad/other-backup.dump.age" --identity /root/kcalpha-backup-identity.txt || fail "a backup of another name was taken"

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
! systemctl is-active --quiet kcalpha.service || fail "the service runs on a database that was not restored"
[[ ! -e /opt/kcalpha/releases/kcalpha-v10 ]] || fail "the broken release stayed"
ls /var/backups/kc/kcalpha/.rollback-*/dump >/dev/null || fail "the dump as before is gone"
expect "$(leftovers)" 0 "database left by the failed way back"

echo
echo "All checks passed."

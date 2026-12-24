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
web() { curl -sk --max-time 10 --resolve "$1.localhost:443:127.0.0.1" -o "$out/body" -w '%{http_code}' "${@:3}" "https://$1.localhost$2"; }
expect() { [[ "$1" == "$2" ]] || fail "$3: expected '$2', got '$1'"; }

release() { # <app> <version> <migration> [BROKEN] ; RELEASE_TIME sets the time the archive carries
  local folder="$out/releases/$1-$2"
  mkdir -p "$folder/api"
  cp "$here/app.py" "$folder/api/"
  printf '%s\n' "$3" > "$folder/api/migrate.sql"
  [[ -z "${4:-}" ]] || touch "$folder/api/BROKEN"
  [[ -z "${RELEASE_TIME:-}" ]] || touch -d "$RELEASE_TIME" "$folder"
  tar -C "$out/releases" -czf "$out/$1-$2.tar.gz" "$1-$2"
  (cd "$out" && sha256sum "$1-$2.tar.gz" > "$1-$2.tar.gz.sha256")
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

step "check mode changes nothing"
bash "$scripts/setup.sh" "$here/kcalpha.conf" kcalpha.localhost --check | tee "$out/check.log"
grep -q '^would: ' "$out/check.log" || fail "check mode announced nothing"
! grep -q '^change: ' "$out/check.log" || fail "check mode changed something"
! id kcalpha >/dev/null 2>&1 || fail "check mode created the user"
[[ ! -e /etc/kcalpha && ! -e /opt/kcalpha && ! -e /etc/caddy/sites/kcalpha.caddy ]] || fail "check mode created files"

step "setup, and again"
bash "$scripts/setup.sh" "$here/kcalpha.conf" kcalpha.localhost --restart-caddy 2>&1 | tee "$out/setup.log"
bash "$scripts/setup.sh" "$here/kcalpha.conf" kcalpha.localhost 2>&1 | tee "$out/again.log"
! grep -q '^change: ' "$out/again.log" || fail "the second setup changed something"
caddyfile_before="$(sha256sum /etc/caddy/Caddyfile)"
alpha_site="$(sha256sum /etc/caddy/sites/kcalpha.caddy)"
bash "$scripts/setup.sh" "$here/kcbeta.conf" kcbeta.localhost --restart-caddy 2>&1 | tee "$out/setup-beta.log"
expect "$(sha256sum /etc/caddy/Caddyfile)" "$caddyfile_before" "the second app changed the Caddyfile"
expect "$(sha256sum /etc/caddy/sites/kcalpha.caddy)" "$alpha_site" "the second app changed the first one's site"
password="$(sed -n 's/^Security__KeyRingCertificatePassword=//p' /etc/kcalpha/kcalpha.env)"
[[ -n "$password" ]] || fail "no certificate password"
! grep -qF "$password" "$out"/*.log || fail "a password was printed"
! grep -q 'AGE-SECRET-KEY' "$out"/*.log || fail "a private key was printed"

step "first releases"
kcalpha-install-release "$out/kcalpha-v1.tar.gz"
kcbeta-install-release "$out/kcbeta-v1.tar.gz"
expect "$(stat -c '%U %a' /opt/kcalpha/current/api/app.py | cut -d' ' -f1)" root "owner of the release"
expect "$(stat -c '%a %G' /run/kcalpha/api.sock)" "660 kcalpha-proxy" "socket"
sql kcalpha "INSERT INTO note VALUES ('alpha data')"
sql kcbeta "INSERT INTO note VALUES ('beta data')"

step "proxy: closed, then open for one address"
sleep 3
expect "$(web kcalpha /health)" 403 "empty allowlist"
printf '@kcalpha_owner remote_ip 127.0.0.1/32\nhandle @kcalpha_owner {\n\timport kcalpha_upstream\n}\n' > /etc/caddy/kcalpha-allowlist.caddy
caddy validate --config /etc/caddy/Caddyfile --adapter caddyfile >/dev/null && systemctl reload caddy
expect "$(web kcalpha /health -H 'Authorization: Bearer MARKER-AUTH-93c1' -H 'Cookie: s=MARKER-COOKIE-93c1')" 200 "allowed address"
expect "$(cat "$out/body")" Healthy "health body"
expect "$(web kcalpha /headers -D "$out/headers" -H 'X-Forwarded-For: 198.51.100.7' -H 'Forwarded: for=198.51.100.7')" 200 "forwarded headers"
expect "$(cat "$out/body")" "127.0.0.1|None" "the forwarded address the app sees"
! grep -qi '^server:' "$out/headers" || fail "the Server header reached the client"
expect "$(web kcalpha /mcp)" 403 "blocked path"
expect "$(web kcalpha /MCP/x)" 403 "blocked path in capitals"
expect "$(web kcbeta /health)" 403 "the other app stays closed"
head -c 2000000 /dev/zero > "$out/big"
expect "$(web kcalpha /upload --data-binary "@$out/big")" 413 "body limit"
sleep 2
journalctl -u caddy --no-pager > "$out/caddy.log"
grep -q 'kcalpha.localhost' "$out/caddy.log" || fail "nothing was logged"
! grep -q 'MARKER-' "$out/caddy.log" || fail "a sign-in header or cookie reached the log"

step "separation"
! runuser -u kcalpha -- psql -X -d kcbeta -c 'SELECT 1' >/dev/null 2>&1 || fail "one app opens the other's database"
! runuser -u kcalpha -- curl -fs --unix-socket /run/kcbeta/api.sock http://x/health >/dev/null 2>&1 || fail "one app opens the other's socket"
! runuser -u kcalpha -- cat /etc/kcbeta/kcbeta.env >/dev/null 2>&1 || fail "one app reads the other's settings"

step "check mode of install and backup changes nothing"
files_before="$(ls -A /var/backups/kc/kcbeta /opt/kcbeta/releases)"
kcbeta-install-release "$out/kcbeta-v2.tar.gz" --check
kcbeta-backup nightly --check
expect "$(ls -A /var/backups/kc/kcbeta /opt/kcbeta/releases)" "$files_before" "check mode wrote files"

step "upgrade keeps the data"
kcalpha-install-release "$out/kcalpha-v2.tar.gz"
expect "$(sql kcalpha "SELECT string_agg(text, ',') FROM note")" "alpha data" "data after upgrade"
expect "$(sql kcalpha "SELECT to_regclass('tag') IS NOT NULL")" t "migration"
ls /var/backups/kc/kcalpha/kcalpha-pre-deploy-*.dump.age >/dev/null || fail "no backup before the upgrade"

step "a broken release goes back, database included"
! kcalpha-install-release "$out/kcalpha-v3.tar.gz" || fail "the broken release was accepted"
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
! kcalpha-install-release "$out/kcalpha-v4.tar.gz" || fail "a damaged archive was accepted"
[[ ! -e /opt/kcalpha/releases/kcalpha-v4 ]] || fail "a damaged archive was unpacked"

mv "$out/kcalpha-v5.tar.gz.sha256" "$out/v5.sha256"
! kcalpha-install-release "$out/kcalpha-v5.tar.gz" || fail "an archive without checksum was accepted"
mv "$out/v5.sha256" "$out/kcalpha-v5.tar.gz.sha256"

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
kcalpha-install-release "$out/kcalpha-v5.tar.gz"
sleep 1
kcalpha-install-release "$out/kcalpha-v6.tar.gz"
expect "$(ls /opt/kcalpha/releases | tr '\n' ' ')" "kcalpha-v2 kcalpha-v5 kcalpha-v6 " "kept releases"
kcalpha-install-release --rollback
expect "$(readlink -f /opt/kcalpha/current)" /opt/kcalpha/releases/kcalpha-v5 "rollback to the release installed before"

echo
echo "All checks passed."

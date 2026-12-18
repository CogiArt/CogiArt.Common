#!/usr/bin/env bash
# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#
# Init step of the Linux verification kit (runs once as root in the tools image, without network, before nginx and the API start).
# Generates at runtime, never in the repository: a throwaway CA and the TLS certificate of the public name for nginx (the check
# container trusts that CA), and the RSA certificate (PKCS#12, password from KC_KEYRING_PFX_PASSWORD) that protects the API's Data
# Protection key ring. Prepares the project volumes with the owners and modes the library's server mode expects:
#   /vol/sock     the socket folder, owner = API user, group = the proxy group (KC_PROXY_GID), 2750 (setgid: the socket gets the group)
#   /vol/keyring  the key ring, API user only, 0700
#   /vol/setup    the folder of the setup code file, API user only, 0700
#   /vol/secrets  the key-ring certificate, API user only (file 0400)
#   /vol/tls      nginx's key (root only) and certificate, the CA certificate (readable)
# Prints no key, password or certificate content.
set -euo pipefail

: "${KC_KEYRING_PFX_PASSWORD:?KC_KEYRING_PFX_PASSWORD is required}"
: "${KC_PUBLIC_HOST:?KC_PUBLIC_HOST is required}"
API_UID=${KC_API_UID:-1654}
PROXY_GID=${KC_PROXY_GID:-4242}
DAYS=2

work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT

openssl req -x509 -newkey rsa:3072 -nodes -days "$DAYS" -subj '/CN=kc-linux-check throwaway CA' \
    -addext 'basicConstraints=critical,CA:TRUE' -addext 'keyUsage=critical,keyCertSign,cRLSign' \
    -keyout "$work/ca.key" -out "$work/ca.crt" 2>/dev/null
openssl req -newkey rsa:2048 -nodes -subj "/CN=$KC_PUBLIC_HOST" -keyout "$work/server.key" -out "$work/server.csr" 2>/dev/null
printf 'basicConstraints=CA:FALSE\nkeyUsage=critical,digitalSignature,keyEncipherment\nextendedKeyUsage=serverAuth\nsubjectAltName=DNS:%s\n' \
    "$KC_PUBLIC_HOST" >"$work/server.ext"
openssl x509 -req -in "$work/server.csr" -CA "$work/ca.crt" -CAkey "$work/ca.key" -CAcreateserial -days "$DAYS" \
    -extfile "$work/server.ext" -out "$work/server.crt" 2>/dev/null

openssl req -x509 -newkey rsa:3072 -nodes -days "$DAYS" -subj '/CN=kc-linux-check key ring' \
    -keyout "$work/keyring.key" -out "$work/keyring.crt" 2>/dev/null
KC_PFX_PASS=$KC_KEYRING_PFX_PASSWORD openssl pkcs12 -export -inkey "$work/keyring.key" -in "$work/keyring.crt" \
    -name kc-linux-check-keyring -passout env:KC_PFX_PASS -out "$work/keyring.pfx"

install -d -o root -g root -m 0755 /vol/tls
install -o root -g root -m 0600 "$work/server.key" /vol/tls/server.key
install -o root -g root -m 0644 "$work/server.crt" /vol/tls/server.crt
install -o root -g root -m 0644 "$work/ca.crt" /vol/tls/ca.crt

chown "$API_UID:$API_UID" /vol/secrets
chmod 0700 /vol/secrets
install -o "$API_UID" -g "$API_UID" -m 0400 "$work/keyring.pfx" /vol/secrets/keyring.pfx

chown "$API_UID:$PROXY_GID" /vol/sock
chmod 2750 /vol/sock
chown "$API_UID:$API_UID" /vol/keyring /vol/setup
chmod 0700 /vol/keyring /vol/setup

echo "init: certificates generated (TLS for $KC_PUBLIC_HOST, key-ring certificate), volumes prepared (socket folder 2750 $API_UID:$PROXY_GID)"

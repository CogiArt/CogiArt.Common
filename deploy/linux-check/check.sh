#!/usr/bin/env bash
# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#
# The checks of the Linux verification kit (see README.md next to this file). Runs inside the check container of the compose project
# kc-linux-check, as the API's user (uid 1654), and reaches the demo API only through nginx over https with the kit's own CA, except
# the one direct socket probe. Phases (run.sh calls them in this order, restarting the API between phase1 and phase2):
#   wait     polls GET /api/session through nginx until 200 (KC_WAIT_SECONDS, default 120)
#   phase1   everything before the restart; keeps its state (cookie, TOTP secret and last step, password, tokens, ids) in KC_STATE_DIR
#   phase2   after the restart: the persisted key ring still opens what Data Protection protected, then the stalled-upstream check
# Every step prints PASS or FAIL; the exit code is the number of FAILs (capped at 100), 0 when all passed. Never prints a password,
# token, setup code, TOTP secret or code: only status codes, enum names and the last four characters of a token.
set -uo pipefail

BASE=${KC_BASE:-https://demo.cogiart-common.example.org}
ORIGIN=${KC_ORIGIN:-$BASE}
PUBLIC_HOST=${BASE#*://}
eval "XOPTS=(${KC_CURL_OPTS:---cacert /kit/tls/ca.crt})"
SOCKET=${KC_SOCKET:-/run/kc/api.sock}
SOCKET_DIR=${KC_SOCKET_DIR:-$(dirname "$SOCKET")}
SETUP_CODE_FILE=${KC_SETUP_CODE_FILE:-/kit/setup/setup-code.txt}
KEYRING_DIR=${KC_KEYRING_DIR:-/kit/keyring}
PEER_URL=${KC_PEER_URL:-http://127.0.0.1:5182/mcp}
PEER_TOKEN=${KC_PEER_TOKEN:-}
STATE_DIR=${KC_STATE_DIR:-/state}
SPOOF_IP=203.0.113.77
FOREIGN_ORIGIN=https://evil.example.net
FOREIGN_HOST=evil.example.net
DEMO_HEADER='X-Kc-Demo-Request: 1'
MCP_ACCEPT='Accept: application/json, text/event-stream'
MCP_NEW=2026-07-28
MCP_OLD=2025-06-18
STALL_MIN_SECONDS=${KC_STALL_MIN_SECONDS:-60}
STALL_MAX_SECONDS=${KC_STALL_MAX_SECONDS:-110}
FAILS=0
WORK=$(mktemp -d)
trap 'rm -rf "$WORK"' EXIT

check() {
    local name=$1 detail=$2
    shift 2
    if "$@"; then
        echo "PASS $name"
    else
        echo "FAIL $name${detail:+ [$detail]}"
        FAILS=$((FAILS + 1))
    fi
}

finish() {
    if ((FAILS > 0)); then
        echo "== $1: $FAILS step(s) failed"
        exit $((FAILS > 100 ? 100 : FAILS))
    fi
    echo "== $1: all steps passed"
    exit 0
}

# req METHOD PATH [curl args...]: body in $WORK/body, headers in $WORK/headers, status in STATUS (000 when no answer came; an answer
# followed by a transport error, e.g. nginx's 413 while the body is still being sent, keeps its status).
req() {
    local method=$1 path=$2
    shift 2
    : >"$WORK/body"
    : >"$WORK/headers"
    STATUS=$(curl -sS -o "$WORK/body" -D "$WORK/headers" -w '%{http_code}' --max-time "${KC_MAX_TIME:-30}" "${XOPTS[@]}" \
        -X "$method" "$@" "$BASE$path" 2>"$WORK/curl.err")
    [ -n "$STATUS" ] || STATUS=000
}

hdr() { grep -i "^$1:" "$WORK/headers" | tail -n 1 | cut -d: -f2- | tr -d '\r' | sed 's/^ *//'; }
body() { cat "$WORK/body"; }
jbody() { jq -r "$1" "$WORK/body" 2>/dev/null; }
is() { [ "$1" = "$2" ]; }
has() { grep -q -- "$2" <<<"$1"; }
json_post() { req "$1" "$2" -H 'Content-Type: application/json' --data-binary "$3" "${@:4}"; }

# The first JSON-RPC message of an MCP answer (SSE "data:" line, or a plain JSON body).
mcp_json() {
    if grep -q '^data: ' "$WORK/body"; then
        grep '^data: ' "$WORK/body" | head -n 1 | cut -c7-
    else
        cat "$WORK/body"
    fi
}

save() { printf '%s=%q\n' "$1" "$2" >>"$STATE_DIR/state"; }
load() { [ -f "$STATE_DIR/state" ] && . "$STATE_DIR/state"; }

# RFC 6238 (SHA-1, 6 digits, 30 s) with openssl and coreutils base32; $1 = Base32 secret, $2 = time step.
totp() {
    local secret padded hex counter mac offset part
    secret=$(printf '%s' "$1" | tr 'a-z' 'A-Z' | tr -d '= ')
    padded=$secret
    while ((${#padded} % 8 != 0)); do padded="$padded="; done
    hex=$(printf '%s' "$padded" | base32 -d | od -An -v -tx1 | tr -d ' \n')
    counter=$(printf '%016x' "$2")
    mac=$(printf "$(sed 's/../\\x&/g' <<<"$counter")" | openssl dgst -sha1 -mac HMAC -macopt "hexkey:$hex" | awk '{print $NF}')
    offset=$((16#${mac:39:1}))
    part=${mac:$((offset * 2)):8}
    printf '%06d' $(((16#$part & 0x7fffffff) % 1000000))
}

# The next usable step: newer than the last one the API accepted, at most one step ahead of now (the API's window).
next_step() {
    local now need
    while :; do
        now=$(($(date +%s) / 30))
        need=$((LAST_STEP + 1))
        ((need < now)) && need=$now
        if ((need <= now + 1)); then
            LAST_STEP=$need
            return
        fi
        sleep 2
    done
}

owner_read() { req GET "$1" -H "Cookie: $COOKIE" "${@:2}"; }
owner_write() { req "$1" "$2" -H "Cookie: $COOKIE" -H "$DEMO_HEADER" -H "Origin: $ORIGIN" -H 'Content-Type: application/json' --data-binary "$3"; }

session_cookie_from_headers() { grep -i '^set-cookie: *__Host-owner_session=' "$WORK/headers" | tail -n 1 | sed 's/^[^:]*: *//' | tr -d '\r'; }

login() {
    next_step
    local payload
    payload=$(jq -nc --arg p "$PASSWORD" --arg c "$(totp "$TOTP_SECRET" "$LAST_STEP")" '{password: $p, code: $c}')
    json_post POST /api/session/login "$payload" -H "$DEMO_HEADER" -H "Origin: $ORIGIN" "$@"
    save LAST_STEP "$LAST_STEP"
}

mcp() {
    local version=$1 payload=$2
    shift 2
    req POST /mcp -H "Authorization: Bearer $MCP_TOKEN" -H 'Content-Type: application/json' -H "$MCP_ACCEPT" \
        -H "MCP-Protocol-Version: $version" --data-binary "$payload" "$@"
}

mcp_meta() { jq -nc --arg v "$MCP_NEW" '{"io.modelcontextprotocol/protocolVersion": $v, "io.modelcontextprotocol/clientInfo": {name: "kc-linux-check", version: "1"}, "io.modelcontextprotocol/clientCapabilities": {}}'; }

keyring_fingerprint() { (cd "$KEYRING_DIR" && sha256sum key-*.xml 2>/dev/null | sort); }

# The outbound address guard (on in the kit, Demo:OutboundAddressGuard): the owner adds providers the way the AI settings do and starts
# their model update. Internal targets end as AddressNotAllowed before any connection (run.sh then counts the listeners' hits and the
# guard's log lines); the one allow-listed endpoint (kc-fakellm:8080) is reached and yields a model.
add_and_sync() {
    local id=$1 url=$2 started
    owner_write POST /api/llm/providers "$(jq -nc --arg i "$id" --arg u "$url" '{providerId: $i, providerName: $i, requiresApiKey: false, baseUrl: $u, isEnabled: true, priority: 10}')"
    ADD_STATUS=$STATUS
    started=$(date +%s%N)
    owner_write POST "/api/llm/providers/$id/models/sync" '{}'
    SYNC_MS=$((($(date +%s%N) - started) / 1000000))
    SKIPPED=$(jbody "[.providers[] | select(.providerId == \"$id\") | .skipped][0]")
    NEW_MODELS=$(jbody "[.providers[] | select(.providerId == \"$id\") | .newModelsCount][0]")
}

guard_checks() {
    local entry id url
    for entry in \
        "kc-metadata|http://169.254.169.254/|cloud metadata address" \
        "kc-postgres|http://postgres:5432/|compose-internal name of the database" \
        "kc-internal-db|http://internal-db:5432/|compose-internal name with a counting listener" \
        "kc-loop-decimal|http://2130706433:18080/|decimal 127.0.0.1 (listener in the API container)" \
        "kc-loop-v4compat|http://[::127.0.0.1]:18080/|IPv4-compatible IPv6 of 127.0.0.1"; do
        IFS='|' read -r id url label <<<"$entry"
        add_and_sync "$id" "$url"
        check "guard: $label is refused before connecting (AddressNotAllowed in ${SYNC_MS} ms)" "add $ADD_STATUS, sync $STATUS, skipped $SKIPPED" \
            [ "$ADD_STATUS" = 204 -a "$STATUS" = 200 -a "$SKIPPED" = AddressNotAllowed -a "$SYNC_MS" -lt "${KC_GUARD_MAX_MS:-5000}" ]
    done
    add_and_sync kc-fakellm http://kc-fakellm:8080/v1/
    check "guard: the allow-listed internal endpoint kc-fakellm:8080 is reached (models listed and tested)" "add $ADD_STATUS, sync $STATUS, skipped $SKIPPED, new $NEW_MODELS" \
        [ "$ADD_STATUS" = 204 -a "$STATUS" = 200 -a "$SKIPPED" = null -a "${NEW_MODELS:-0}" -ge 1 ]
}

phase_wait() {
    local deadline=$(($(date +%s) + ${KC_WAIT_SECONDS:-120}))
    while (($(date +%s) < deadline)); do
        req GET /api/session
        if [ "$STATUS" = 200 ]; then
            echo "PASS the API answers through nginx over https"
            exit 0
        fi
        sleep 2
    done
    echo "FAIL the API answers through nginx over https [last status $STATUS: $(head -c 200 "$WORK/curl.err" 2>/dev/null)]"
    exit 1
}

phase1() {
    mkdir -p "$STATE_DIR"
    : >"$STATE_DIR/state"
    chmod 600 "$STATE_DIR/state"
    local me
    me=${KC_CLIENT_IP:-$(hostname -i | awk '{print $1}')}

    echo "== phase 1: before the API restart (client address $me)"
    check "TOTP helper matches the RFC 6238 test vector" "" is "$(totp GEZDGNBVGY3TQOJQGEZDGNBVGY3TQOJQ 1)" 287082
    check "the peer token was handed in (KC_PEER_TOKEN)" "" [ -n "$PEER_TOKEN" ]

    req GET /api/session
    check "health: GET /api/session through nginx is 200, owner not set up" "status $STATUS, state $(jbody .state)" \
        [ "$STATUS" = 200 -a "$(jbody .state)" = SetupRequired ]
    check "security headers from the library (nosniff, DENY, no-referrer, CSP)" "" \
        [ "$(hdr X-Content-Type-Options)" = nosniff -a "$(hdr X-Frame-Options)" = DENY -a "$(hdr Referrer-Policy)" = no-referrer -a -n "$(hdr Content-Security-Policy)" ]
    check "HSTS from the library: the app saw https through X-Forwarded-Proto" "$(hdr Strict-Transport-Security)" \
        has "$(hdr Strict-Transport-Security)" 'max-age=31536000'
    check "nginx does not name its version" "$(hdr Server)" is "$(hdr Server)" nginx

    req GET /api/session -H "Host: $FOREIGN_HOST"
    check "foreign Host through nginx is refused by the catch-all server (421)" "status $STATUS" is "$STATUS" 421
    STATUS=$(curl -sS -o /dev/null -w '%{http_code}' --max-time 10 --unix-socket "$SOCKET" -H "Host: $FOREIGN_HOST" http://localhost/api/session 2>/dev/null) || STATUS=000
    check "foreign Host straight on the socket is refused by the library's host filter (400)" "status $STATUS" is "$STATUS" 400
    STATUS=$(curl -sS -o /dev/null -w '%{http_code}' --max-time 10 --unix-socket "$SOCKET" -H "Host: $PUBLIC_HOST" http://localhost/api/session 2>/dev/null) || STATUS=000
    check "the public Host straight on the socket passes (200)" "status $STATUS" is "$STATUS" 200
    check "socket file mode 0660 (set by the library), folder 2750" "$(stat -c '%a %a' "$SOCKET" "$SOCKET_DIR" 2>/dev/null | tr '\n' ' ')" \
        [ "$(stat -c '%a' "$SOCKET" 2>/dev/null)" = 660 -a "$(stat -c '%a' "$SOCKET_DIR" 2>/dev/null)" = 2750 ]

    json_post POST /api/session/login '{}' -H "$DEMO_HEADER" -H "Origin: $FOREIGN_ORIGIN"
    check "a write with a foreign Origin is refused (403, empty body)" "status $STATUS" [ "$STATUS" = 403 -a ! -s "$WORK/body" ]
    json_post POST /api/session/login '{}' -H "$DEMO_HEADER" -H "Origin: $ORIGIN" -H 'Sec-Fetch-Site: cross-site'
    check "a write labelled cross-site is refused (403)" "status $STATUS" is "$STATUS" 403
    json_post POST /api/session/login '{}' -H "$DEMO_HEADER" -H "Origin: $ORIGIN"
    check "the same write with the public Origin passes the rule (400 from the handler, not 403)" "status $STATUS" is "$STATUS" 400

    local big="$WORK/big.json"
    head -c 1200000 /dev/zero | tr '\0' 'a' | sed 's/^/{"x":"/; s/$/"}/' >"$big"
    req POST /mcp -H 'Content-Type: application/json' -H "$MCP_ACCEPT" --data-binary "@$big"
    check "nginx refuses a request body over 1 MB on /mcp (413)" "status $STATUS" is "$STATUS" 413

    local code
    code=$(tr -d '\r\n ' <"$SETUP_CODE_FILE" 2>/dev/null)
    check "the setup code file exists and is readable by the API user" "" [ -n "$code" ]
    json_post POST /api/session/setup/authenticator '{"setupCode":"WRONG-CODE-0000"}' -H "$DEMO_HEADER" -H "Origin: $ORIGIN"
    check "the setup refuses a wrong setup code (403)" "status $STATUS" is "$STATUS" 403
    json_post POST /api/session/setup/authenticator "$(jq -nc --arg c "$code" '{setupCode: $c}')" -H "$DEMO_HEADER" -H "Origin: $ORIGIN"
    TOTP_SECRET=$(jbody .secret)
    local enrolment
    enrolment=$(jbody .enrolmentId)
    check "the setup starts an authenticator enrolment (200)" "status $STATUS" [ "$STATUS" = 200 -a -n "$TOTP_SECRET" -a "$TOTP_SECRET" != null ]
    PASSWORD="kc-$(openssl rand -hex 16)"
    LAST_STEP=0
    next_step
    json_post POST /api/session/setup "$(jq -nc --arg p "$PASSWORD" --arg s "$code" --arg e "$enrolment" --arg c "$(totp "$TOTP_SECRET" "$LAST_STEP")" \
        '{password: $p, setupCode: $s, enrolmentId: $e, code: $c}')" -H "$DEMO_HEADER" -H "Origin: $ORIGIN"
    check "setup with setup code, password and authenticator code answers ten recovery codes (200)" "status $STATUS" \
        [ "$STATUS" = 200 -a "$(jbody '.recoveryCodes | length')" = 10 ]
    save PASSWORD "$PASSWORD"
    save TOTP_SECRET "$TOTP_SECRET"
    save LAST_STEP "$LAST_STEP"

    json_post POST /api/session/login "$(jq -nc --arg p "$PASSWORD" '{password: $p}')" -H "$DEMO_HEADER" -H "Origin: $ORIGIN"
    check "the password alone is refused (400, code required)" "status $STATUS" is "$STATUS" 400
    login -H "X-Forwarded-For: $SPOOF_IP"
    local cookie_line
    cookie_line=$(session_cookie_from_headers)
    check "password and TOTP code sign in through nginx (204)" "status $STATUS" is "$STATUS" 204
    COOKIE=$(cut -d';' -f1 <<<"$cookie_line")
    save COOKIE "$COOKIE"
    local attrs
    attrs=$(tr 'A-Z' 'a-z' <<<"$cookie_line")
    check "session cookie: __Host- prefix, Secure, HttpOnly, SameSite=Strict, Path=/, no Domain" "" \
        bash -c '[[ "$1" == __host-owner_session=* && "$1" == *"; secure"* && "$1" == *"; httponly"* && "$1" == *"samesite=strict"* && "$1" == *"; path=/"* && "$1" != *"domain="* ]]' _ "$attrs"

    owner_read '/api/session/events?page=1&pageSize=20'
    local ips
    ips=$(jbody '[.items[].ip] | map(tostring) | unique | join(",")')
    check "forwarded headers: the sign-in log holds the client's address, not the spoofed one and not empty" "seen $ips" \
        [ "$STATUS" = 200 -a "$ips" = "$me" ]

    req PUT /api/preferences/theme -H "Cookie: $COOKIE" -H "$DEMO_HEADER" -H 'Content-Type: application/json' --data-binary '{"theme":"dark"}'
    check "a cookie write without Origin and without Sec-Fetch-Site is refused (403)" "status $STATUS" is "$STATUS" 403
    owner_write PUT /api/preferences/theme '{"theme":"dark"}'
    check "the same write with the public Origin passes (2xx)" "status $STATUS" has "$STATUS" '^2'
    req GET /api/preferences
    check "an anonymous read of an owner route is 401" "status $STATUS" is "$STATUS" 401
    owner_read /api/preferences
    check "the owner reads /api/preferences (200)" "status $STATUS" is "$STATUS" 200

    owner_read /api/devices/settings
    check "devices settings (200, scope demo, link scheme kc-demo)" "status $STATUS" \
        [ "$STATUS" = 200 -a "$(jbody .defaultScope)" = demo -a "$(jbody .linkScheme)" = kc-demo ]
    owner_write POST /api/devices/pairing-code '{"label":"linux check"}'
    local pair_code
    pair_code=$(jbody .code)
    check "pairing code (201, no-store, kc-demo link)" "status $STATUS" \
        eval '[ "$STATUS" = 201 -a -n "$pair_code" ] && has "$(hdr Cache-Control)" no-store && has "$(jbody .link)" "^kc-demo://pair?"'
    local pair_body='{"code":"AAAA-AAAA","name":"linux check","os":"linux","arch":"x86-64"}'
    json_post POST /api/devices/pair "$pair_body"
    check "a wrong pairing code is refused (403)" "status $STATUS" is "$STATUS" 403
    sleep 1.2
    json_post POST /api/devices/pair "$(jq -nc --arg c "$pair_code" '{code: $c, name: "linux check", os: "linux", arch: "x86-64"}')"
    DEVICE_TOKEN=$(jbody .token)
    local device_id
    device_id=$(jbody .deviceId)
    check "pairing with the right code, without cookie, through nginx (201, scope demo)" "status $STATUS" \
        eval '[ "$STATUS" = 201 -a "$(jbody .scope)" = demo ] && has "$DEVICE_TOKEN" "^demo_dev_"'
    save DEVICE_TOKEN "$DEVICE_TOKEN"
    save DEVICE_ID "$device_id"
    req GET /api/demo/device/ping -H "Authorization: Bearer $DEVICE_TOKEN"
    check "the device token works on the device route (200, own device id)" "status $STATUS" \
        eval '[ "$STATUS" = 200 -a -n "$device_id" ] && grep -q -- "$device_id" "$WORK/body"'
    req GET /api/demo/device/ping
    check "the device route without a token is 401" "status $STATUS" is "$STATUS" 401
    owner_read /api/demo/device/ping
    check "the owner cookie does not open the device route (401)" "status $STATUS" is "$STATUS" 401
    req GET /api/preferences -H "Authorization: Bearer $DEVICE_TOKEN"
    check "the device token does not open an owner route (401)" "status $STATUS" is "$STATUS" 401

    owner_write POST /api/mcp/tokens '{"label":"linux check"}'
    MCP_TOKEN=$(jbody .token)
    check "MCP token created on the owner route (201, no-store; token …$(jbody .displaySuffix))" "status $STATUS" \
        eval '[ "$STATUS" = 201 ] && has "$(hdr Cache-Control)" no-store && has "$MCP_TOKEN" "^demo_mcp_"'
    save MCP_TOKEN "$MCP_TOKEN"

    local meta
    meta=$(mcp_meta)
    mcp "$MCP_NEW" "$(jq -nc --argjson m "$meta" '{jsonrpc: "2.0", id: 1, method: "server/discover", params: {_meta: $m}}')" -H 'Mcp-Method: server/discover'
    check "server/discover through nginx (200, SSE, serverInfo cogiart-common-demo)" "status $STATUS" \
        [ "$STATUS" = 200 -a "$(mcp_json | jq -r '.result._meta["io.modelcontextprotocol/serverInfo"].name')" = cogiart-common-demo ]
    check "server/discover carries the experimental token-scope capability as a list" "" \
        [ "$(mcp_json | jq -r '.result.capabilities.experimental["cogiart-common/token-scope"].scopes | type')" = array ]
    mcp "$MCP_NEW" "$(jq -nc --argjson m "$meta" '{jsonrpc: "2.0", id: 2, method: "server/discover", params: {_meta: $m}}')"
    check "MCP-Protocol-Version reaches the API: 2026-07-28 without Mcp-Method is refused (400, -32020)" "status $STATUS" \
        [ "$STATUS" = 400 -a "$(jq -r .error.code "$WORK/body" 2>/dev/null)" = -32020 ]
    mcp 1999-01-01 '{"jsonrpc":"2.0","id":3,"method":"initialize","params":{"protocolVersion":"2025-06-18","capabilities":{},"clientInfo":{"name":"kc-linux-check","version":"1"}}}'
    check "a forced unknown protocol version arrives and is refused (400, -32022, requested 1999-01-01)" "status $STATUS" \
        [ "$STATUS" = 400 -a "$(jq -r .error.code "$WORK/body" 2>/dev/null)" = -32022 -a "$(jq -r .error.data.requested "$WORK/body" 2>/dev/null)" = 1999-01-01 ]
    mcp "$MCP_OLD" '{"jsonrpc":"2.0","id":4,"method":"initialize","params":{"protocolVersion":"2025-06-18","capabilities":{},"clientInfo":{"name":"kc-linux-check","version":"1"}}}'
    check "initialize with the forced version 2025-06-18 (200, version echoed, token-scope list)" "status $STATUS" \
        [ "$STATUS" = 200 -a "$(mcp_json | jq -r .result.protocolVersion)" = "$MCP_OLD" -a "$(mcp_json | jq -r '.result.capabilities.experimental["cogiart-common/token-scope"].scopes | type')" = array ]
    mcp "$MCP_NEW" "$(jq -nc --argjson m "$meta" '{jsonrpc: "2.0", id: 5, method: "tools/list", params: {_meta: $m}}')" -H 'Mcp-Method: tools/list'
    check "tools/list (200, demo_list_notes read-only, demo_delete_note destructive)" "status $STATUS" \
        [ "$STATUS" = 200 -a "$(mcp_json | jq -r '[.result.tools[] | select(.name == "demo_list_notes" and .annotations.readOnlyHint == true)] | length')" = 1 \
        -a "$(mcp_json | jq -r '[.result.tools[] | select(.name == "demo_delete_note" and .annotations.destructiveHint == true)] | length')" = 1 ]
    local call
    call=$(jq -nc --argjson m "$meta" '{jsonrpc: "2.0", id: 6, method: "tools/call", params: {name: "demo_list_notes", arguments: {}, _meta: $m}}')
    mcp "$MCP_NEW" "$call" -H 'Mcp-Method: tools/call' -H 'Mcp-Name: demo_list_notes'
    check "read tool demo_list_notes answers in the untrusted frame (200)" "status $STATUS" \
        [ "$STATUS" = 200 -a "$(mcp_json | jq -r '.result.content[0].text | fromjson | .untrustedExternalContent')" = true ]
    mcp "$MCP_NEW" "$call" -H 'Mcp-Method: tools/call' -H 'Mcp-Name: other_tool'
    check "Mcp-Name reaches the API: a mismatching name is refused (400, header mismatch)" "status $STATUS" \
        eval '[ "$STATUS" = 400 ] && has "$(jq -r .error.message "$WORK/body" 2>/dev/null)" Mcp-Name'
    mcp "$MCP_NEW" "$call" -H 'Mcp-Method: tools/call' -H 'Mcp-Name: demo_list_notes' -H "Origin: $ORIGIN"
    check "a browser Origin on /mcp is refused (403), also the public one" "status $STATUS" is "$STATUS" 403
    req POST /mcp -H 'Content-Type: application/json' -H "$MCP_ACCEPT" --data-binary '{"jsonrpc":"2.0","id":7,"method":"tools/list"}'
    check "/mcp without a token is 401 with the bearer challenge" "status $STATUS" [ "$STATUS" = 401 -a "$(hdr WWW-Authenticate)" = Bearer ]
    req GET /mcp
    check "GET /mcp is 405 with Allow: POST" "status $STATUS" [ "$STATUS" = 405 -a "$(hdr Allow)" = POST ]

    owner_read /api/mcp-client/settings
    check "McpClient settings (200)" "status $STATUS" is "$STATUS" 200
    owner_write POST /api/mcp-client/connections "$(jq -nc --arg u "$PEER_URL" --arg t "$PEER_TOKEN" '{key: "peer", name: "Demo peer", baseUrl: $u, token: $t}')"
    local connection
    connection=$(jbody .id)
    check "add the peer connection (201, Ok, two new tools, peer name, scope items, token only as last four)" "status $STATUS, $(jbody .lastStatus)" \
        [ "$STATUS" = 201 -a "$(jbody .lastStatus)" = Ok -a "$(jbody .toolCounts.new)" = 2 -a "$(jbody .serverName)" = cogiart-common-demo-peer \
        -a "$(jbody '.scopesSeen | join(",")')" = items -a "$(jbody .displaySuffix)" = "${PEER_TOKEN: -4}" -a "$(grep -cF -- "$PEER_TOKEN" "$WORK/body")" = 0 ]
    save CONNECTION_ID "$connection"
    owner_write POST "/api/mcp-client/connections/$connection/test" '{}'
    check "test the peer connection (200, status Ok, peer server)" "status $STATUS, $(jbody .status)" \
        [ "$STATUS" = 200 -a "$(jbody .status)" = Ok -a "$(jbody .serverName)" = cogiart-common-demo-peer ]
    owner_write POST "/api/mcp-client/connections/$connection/tools/refresh" '{}'
    check "refresh the peer's tools (200, status Ok, two tools)" "status $STATUS, $(jbody .status)" \
        [ "$STATUS" = 200 -a "$(jbody .status)" = Ok -a "$(jbody '.tools | length')" = 2 ]
    owner_read "/api/mcp-client/connections/$connection/tools"
    local read_id read_fp write_id write_fp
    read_id=$(jbody '.[] | select(.name == "peer_list_items") | .id')
    read_fp=$(jbody '.[] | select(.name == "peer_list_items") | .seenFingerprint')
    write_id=$(jbody '.[] | select(.name == "peer_create_draft") | .id')
    write_fp=$(jbody '.[] | select(.name == "peer_create_draft") | .seenFingerprint')
    check "both peer tools listed" "status $STATUS" [ "$STATUS" = 200 -a -n "$read_id" -a -n "$write_id" ]
    owner_write PUT "/api/mcp-client/tools/$read_id/policy" "$(jq -nc --arg f "$read_fp" '{policy: "Allowed", fingerprint: $f}')"
    local s1=$STATUS
    owner_write PUT "/api/mcp-client/tools/$write_id/policy" "$(jq -nc --arg f "$write_fp" '{policy: "Confirm", fingerprint: $f}')"
    check "accept read Allowed, write Confirm (204, 204)" "status $s1/$STATUS" [ "$s1" = 204 -a "$STATUS" = 204 ]
    owner_read /api/demo/mcp-client/catalog
    check "the catalogue offers both peer tools" "status $STATUS" [ "$STATUS" = 200 -a "$(jbody '.tools | length')" = 2 ]
    owner_write POST /api/demo/mcp-client/call '{"runId":null,"toolKey":"peer__peer_list_items","arguments":{}}'
    local run_id
    run_id=$(jbody .runId)
    check "read call on the peer (Ok, framed as untrusted)" "status $STATUS, $(jbody .result.outcome)" \
        [ "$STATUS" = 200 -a "$(jbody .result.outcome)" = Ok -a "$(jbody .result.content.untrustedExternalContent)" = true ]
    owner_write POST /api/demo/mcp-client/call "$(jq -nc --arg r "$run_id" '{runId: $r, toolKey: "peer__peer_create_draft", arguments: {text: "from the linux check"}}')"
    local pending
    pending=$(jbody .result.pending.id)
    check "write call waits for the owner (RequiresConfirmation)" "$(jbody .result.outcome)" is "$(jbody .result.outcome)" RequiresConfirmation
    owner_write POST /api/demo/mcp-client/confirm "$(jq -nc --arg r "$run_id" --arg p "$pending" '{runId: $r, pendingId: $p, confirm: true}')"
    check "the confirmed call runs once (Ok)" "$(jbody .result.outcome)" \
        eval '[ "$(jbody .result.outcome)" = Ok ] && has "$(jbody ".result.content.data[0]")" "from the linux check"'

    guard_checks

    local keys
    keys=$(ls "$KEYRING_DIR"/key-*.xml 2>/dev/null | wc -l)
    check "the key ring folder holds at least one key file" "$keys file(s)" [ "$keys" -ge 1 ]
    local plain=0 encrypted=0 file
    for file in "$KEYRING_DIR"/key-*.xml; do
        [ -f "$file" ] || continue
        grep -q '<encryptedSecret' "$file" && grep -q 'EncryptedXmlDecryptor' "$file" && grep -q '<X509Certificate>' "$file" && encrypted=$((encrypted + 1))
        grep -q 'unencrypted form' "$file" && plain=$((plain + 1))
    done
    check "every key file is encrypted with the certificate (EncryptedXml, X509), none in plain form" "$encrypted of $keys encrypted, $plain plain" \
        [ "$encrypted" = "$keys" -a "$plain" = 0 ]
    keyring_fingerprint >"$STATE_DIR/keyring.before"
    finish "phase 1"
}

phase2() {
    load || { echo "FAIL phase 1 state is missing"; exit 1; }
    echo "== phase 2: after the API restart"
    owner_read /api/preferences
    check "the session cookie of phase 1 still works (200; the session row is in the database)" "status $STATUS" is "$STATUS" 200
    login
    check "a new sign-in with password and TOTP works: the persisted key ring opens the stored authenticator secret (204)" "status $STATUS" is "$STATUS" 204
    local fresh
    fresh=$(session_cookie_from_headers | cut -d';' -f1)
    [ -n "$fresh" ] && COOKIE=$fresh
    owner_write POST "/api/mcp-client/connections/$CONNECTION_ID/test" '{}'
    check "the McpClient peer token is still readable: test after the restart (200, status Ok, not TokenUnreadable)" "status $STATUS, $(jbody .status)" \
        [ "$STATUS" = 200 -a "$(jbody .status)" = Ok ]
    owner_read /api/mcp-client/connections
    check "the peer connection's last status is Ok after the restart" "$(jbody "[.[] | select(.id == \"$CONNECTION_ID\") | .lastStatus][0]")" \
        is "$(jbody "[.[] | select(.id == \"$CONNECTION_ID\") | .lastStatus][0]")" Ok
    req GET /api/demo/device/ping -H "Authorization: Bearer $DEVICE_TOKEN"
    check "the device token still works after the restart (200)" "status $STATUS" is "$STATUS" 200
    mcp "$MCP_OLD" '{"jsonrpc":"2.0","id":1,"method":"initialize","params":{"protocolVersion":"2025-06-18","capabilities":{},"clientInfo":{"name":"kc-linux-check","version":"1"}}}'
    check "the MCP token still works after the restart (200)" "status $STATUS" is "$STATUS" 200
    keyring_fingerprint >"$WORK/keyring.after"
    check "the key ring files are unchanged by the restart (no new key was needed)" "" cmp -s "$STATE_DIR/keyring.before" "$WORK/keyring.after"

    local started elapsed
    started=$(date +%s)
    KC_MAX_TIME=$((STALL_MAX_SECONDS + 20)) req GET /kc-check/stall
    elapsed=$(($(date +%s) - started))
    check "a stalled upstream behind the /mcp proxy settings ends by nginx's read deadline (504 after ${elapsed}s)" "status $STATUS" \
        [ "$STATUS" = 504 -a "$elapsed" -ge "$STALL_MIN_SECONDS" -a "$elapsed" -le "$STALL_MAX_SECONDS" ]
    finish "phase 2"
}

case "${1:-}" in
    wait) phase_wait ;;
    phase1) phase1 ;;
    phase2) phase2 ;;
    *) echo "usage: check.sh wait|phase1|phase2" >&2; exit 2 ;;
esac

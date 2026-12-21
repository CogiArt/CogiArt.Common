#!/usr/bin/env bash
# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#
# Runs the Linux verification kit end to end (README.md next to this file): generates the runtime secrets, builds the images, starts the
# compose project kc-linux-check, waits for the API behind nginx, runs check.sh phase1, restarts the API container, runs check.sh
# phase2 (key ring persisted, stalled upstream), checks the API log, collects the logs of all containers into ONE file
# out/run-<UTC timestamp>.log and ALWAYS removes the project again (down -v --remove-orphans), also on failure and Ctrl+C.
# Generated values (database password, key-ring certificate password, peer token) live only in this process's environment and are
# masked in the log. At the end the three images the kit built (kc-linux-check/api|nginx|tools:local) are removed too, unless
# --keep-images is given; pulled base images are left alone. Exit code 0 only when every step passed.
# Usage: deploy/linux-check/run.sh [--keep-images]   (from any folder)
set -Eeuo pipefail

KEEP_IMAGES=false
for arg in "$@"; do
    case "$arg" in
        --keep-images) KEEP_IMAGES=true ;;
        *) echo "unknown argument: $arg (allowed: --keep-images)" >&2; exit 2 ;;
    esac
done

PROJECT=kc-linux-check
KIT_DIR=$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)
OUT_DIR="$KIT_DIR/out"
STAMP=$(date -u +%Y%m%dT%H%M%SZ)
LOG="$OUT_DIR/run-$STAMP.log"
RUN_DEADLINE=$((SECONDS + 840))
FAILURES=0

random_hex() { head -c "$1" /dev/urandom | od -An -v -tx1 | tr -d ' \n'; }
export KC_DB_PASSWORD="$(random_hex 24)"
export KC_KEYRING_PFX_PASSWORD="$(random_hex 24)"
export KC_PEER_TOKEN="kc_peer_$(random_hex 20)"

mask() { sed -u -e "s/$KC_DB_PASSWORD/***db-password***/g" -e "s/$KC_KEYRING_PFX_PASSWORD/***pfx-password***/g" -e "s/$KC_PEER_TOKEN/***peer-token***/g"; }

mkdir -p "$OUT_DIR"
exec 3>&1
exec > >(mask | tee -a "$LOG" >&3) 2>&1
TEE_PID=$!

DC=(docker compose -p "$PROJECT" -f "$KIT_DIR/compose.yaml")

remaining() { echo $((RUN_DEADLINE - SECONDS)); }

within() {
    local seconds=$1
    shift
    local left
    left=$(remaining)
    ((left <= 0)) && { echo "FAIL the run exceeded its 14-minute budget before: $*"; return 124; }
    ((seconds > left)) && seconds=$left
    timeout --kill-after=10 "$seconds" "$@"
}

record() {
    if [ "$1" = 0 ]; then echo "PASS $2"; else echo "FAIL $2 (exit $1)"; FAILURES=$((FAILURES + 1)); fi
}

collect_logs() {
    echo "== container state"
    timeout 30 "${DC[@]}" ps -a 2>&1 || true
    echo "== logs of all containers"
    timeout 60 "${DC[@]}" logs --no-color --timestamps 2>&1 || true
}

cleanup() {
    local rc=$?
    trap - EXIT INT TERM
    set +e
    collect_logs
    echo "== removing the project $PROJECT (down -v --remove-orphans)"
    timeout 120 "${DC[@]}" down -v --remove-orphans --timeout 10 2>&1
    if [ "$KEEP_IMAGES" = true ]; then
        echo "== keeping the built images (--keep-images)"
    else
        echo "== removing the built images"
        timeout 60 docker image rm "$PROJECT/api:local" "$PROJECT/nginx:local" "$PROJECT/tools:local" 2>&1
    fi
    ((rc == 0 && FAILURES > 0)) && rc=1
    if ((rc == 0)); then echo "== RESULT: all steps passed"; else echo "== RESULT: FAILED ($FAILURES failed step group(s), exit $rc)"; fi
    echo "== log: $LOG ($((SECONDS))s)"
    exec 1>&3 2>&3
    wait "$TEE_PID" 2>/dev/null
    exit "$rc"
}
trap cleanup EXIT
trap 'echo "== interrupted"; exit 130' INT TERM

echo "== CogiArt.Common Linux verification kit, project $PROJECT, $(date -u +%FT%TZ)"
echo "== repository commit $(git -C "$KIT_DIR" rev-parse --short HEAD 2>/dev/null || echo unknown)"
docker version --format 'docker {{.Server.Version}}'
"${DC[@]}" version

# step NAME SECONDS COMMAND...: runs the command within its own and the run's time budget; a failure ends the run (fail fast).
step() {
    local name=$1 seconds=$2
    shift 2
    if within "$seconds" "$@"; then
        record 0 "$name"
    else
        record $? "$name"
        exit 1
    fi
}

echo "== clean start: removing a leftover project of the same name"
step "no leftover project" 120 "${DC[@]}" down -v --remove-orphans --timeout 5
echo "== build (pinned base images)"
step "images built" 600 "${DC[@]}" build
echo "== up"
step "project started" 180 "${DC[@]}" up -d
echo "== wait for the API behind nginx"
step "API reachable through nginx" 150 "${DC[@]}" exec -T checker bash /kit/check.sh wait

set +e
echo "== phase 1"
within 300 "${DC[@]}" exec -T checker bash /kit/check.sh phase1
record $? "check.sh phase1"
set -e

hits() { timeout 30 "${DC[@]}" logs --no-color "$1" 2>/dev/null | grep -c "kc-hit $2"; }

echo "== outbound address guard: log lines and listeners (before the restart: api-loopback shares the API's network namespace)"
set +e
api_log=$(timeout 60 "${DC[@]}" logs --no-color api 2>&1)
for expected in "LinkLocal 1" "Private 2" "Loopback 1" "Reserved 1"; do
    category=${expected% *}
    minimum=${expected#* }
    seen=$(grep -c "outbound address guard refused a connection of client llm-sync ($category)" <<<"$api_log")
    [ "$seen" -ge "$minimum" ]
    record $? "guard log line for $category (at least $minimum, seen $seen)"
done
seen=$(hits internal-db internal-db)
[ "$seen" = 0 ]
record $? "no connection reached the listener behind internal-db:5432 (seen $seen)"
seen=$(hits api-loopback api-loopback)
[ "$seen" = 0 ]
record $? "no connection reached the listener on 127.0.0.1:18080 inside the API container (seen $seen)"
seen=$(hits fakellm fakellm)
[ "$seen" -ge 1 ]
record $? "the allow-listed kc-fakellm:8080 was reached (seen $seen connection(s))"
within 20 "${DC[@]}" exec -T fakellm bash -c 'exec 3<>/dev/tcp/internal-db/5432' >/dev/null 2>&1
within 20 "${DC[@]}" exec -T api-loopback bash -c 'exec 3<>/dev/tcp/127.0.0.1/18080' >/dev/null 2>&1
sleep 1
seen=$(hits internal-db internal-db)
[ "$seen" = 1 ]
record $? "control: the internal-db listener counts a real connection (seen $seen)"
seen=$(hits api-loopback api-loopback)
[ "$seen" = 1 ]
record $? "control: the API-loopback listener counts a real connection (seen $seen)"
set -e

echo "== restart the API container (key ring, sessions and tokens must survive)"
step "API container restarted" 60 "${DC[@]}" restart api
step "API reachable through nginx after the restart" 150 "${DC[@]}" exec -T checker bash /kit/check.sh wait

set +e
echo "== phase 2"
within 240 "${DC[@]}" exec -T checker bash /kit/check.sh phase2
record $? "check.sh phase2"

echo "== API log checks"
api_log=$(timeout 60 "${DC[@]}" logs --no-color api 2>&1)
starts=$(grep -c 'Application started' <<<"$api_log")
[ "$starts" = 2 ]
record $? "the API started twice (before and after the restart), seen $starts"
grep -q 'Now listening on: http://unix:/run/kc/api.sock' <<<"$api_log"
record $? "the API listens on the Unix socket alone"
tcp=$(grep 'Now listening on:' <<<"$api_log" | grep -vc 'http://unix:/run/kc/api.sock')
[ "$tcp" = 0 ]
record $? "no other listener in the API log, seen $tcp"
! grep -q 'after the forwarded-headers step' <<<"$api_log"
record $? "no forwarded-headers leftover warning (nginx overwrote X-Forwarded-For, one hop)"
! grep -qi 'unencrypted form\|No XML encryptor configured' <<<"$api_log"
record $? "no Data Protection warning about unencrypted keys"
set -e

#!/usr/bin/env bash
# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#
# One connection of a kit listener that must stay untouched while the outbound address guard is on (socat runs it per accepted
# connection): writes "kc-hit <name>" to the container log and closes. run.sh counts these lines; the guard checks expect 0, the
# control connection afterwards 1.
echo "kc-hit ${1:-listener}" >&2

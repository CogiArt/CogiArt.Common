# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#
# The kit's helper image: the init step (openssl, install), the check container (bash, curl, jq, openssl, coreutils base32/stat/sha256sum)
# and the stalled upstream (socat accepts and never answers). Base image pinned by digest; the Alpine packages come from the 3.25 branch
# of that day (not pinned to a package version).
FROM alpine:3.25.1@sha256:deacde40308b959536d03736c06b3d40e090189155a25fe244ec5c606cf9dc2e
RUN apk add --no-cache bash coreutils curl jq openssl socat

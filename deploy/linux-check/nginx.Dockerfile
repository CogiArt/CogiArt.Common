# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#
# nginx for the Linux verification kit: the pinned stable image plus the group kcsock (gid 4242) that owns the API's socket folder
# (init.sh sets the folder to 2750 <api uid>:4242); the workers run with that group (nginx.conf "user nginx kcsock").
FROM nginx:1.30.9-alpine3.24@sha256:83cc137be6094da4a311e2882a048eb15d463ff06250f4c05dd611d27468bdce
RUN addgroup -S -g 4242 kcsock
COPY nginx/nginx.conf /etc/nginx/nginx.conf
COPY nginx/kc-app.conf nginx/kc-mcp-proxy.conf nginx/kc-check-only.conf /etc/nginx/kc/

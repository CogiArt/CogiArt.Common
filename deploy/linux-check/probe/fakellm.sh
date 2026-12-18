#!/usr/bin/env bash
# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#
# One connection of the kit's fake OpenAI-compatible model server (socat runs it per connection on kc-fakellm:8080, the one address the
# outbound address guard allows): GET /v1/models lists one model, POST /v1/chat/completions answers "ok" (the model update's test call).
# No key is needed and nothing of the request is logged; each connection writes one "kc-hit fakellm" line to the container log.
echo "kc-hit fakellm" >&2
IFS=' ' read -r method path _ || exit 0
length=0
while IFS= read -r line; do
    line=${line%$'\r'}
    [ -z "$line" ] && break
    case "${line,,}" in
        content-length:*) length=${line#*:}; length=${length//[!0-9]/} ;;
    esac
done
[ "${length:-0}" -gt 0 ] && head -c "$length" >/dev/null
case "$method ${path%%\?*}" in
    "GET /v1/models")
        body='{"object":"list","data":[{"id":"kc-fake-chat","object":"model"}]}' ;;
    "POST /v1/chat/completions")
        body='{"id":"kc-fake","object":"chat.completion","model":"kc-fake-chat","choices":[{"index":0,"message":{"role":"assistant","content":"ok"},"finish_reason":"stop"}],"usage":{"prompt_tokens":1,"completion_tokens":1,"total_tokens":2}}' ;;
    *)
        printf 'HTTP/1.1 404 Not Found\r\nContent-Length: 0\r\nConnection: close\r\n\r\n'
        exit 0 ;;
esac
printf 'HTTP/1.1 200 OK\r\nContent-Type: application/json\r\nContent-Length: %s\r\nConnection: close\r\n\r\n%s' "${#body}" "$body"

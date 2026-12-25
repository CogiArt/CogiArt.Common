# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#
# Stand-in speech service of the CI dry run. It plays the guard of the real one (version 1.2.0) and nothing else: no speech, no models.
#   - a request with an Origin header gets 403, GET /health is open;
#   - Stt__ApiKey opens every route; a key whose SHA-256 stands in Stt__ClientKeyFile opens three routes, everything else is 401;
#   - without either the service is open;
#   - the client file is read at the start and again about once a second; one bad line, a name or a hash given twice, or a missing file
#     lets no client in and leaves the service running.
# Test__BreakOnClients: it does not start with a client file.

import hashlib
import http.server
import os
import re
import sys
import time

ADMIN = os.environ.get("Stt__ApiKey", "").strip()
CLIENT_FILE = os.environ.get("Stt__ClientKeyFile", "").strip()
CLIENT_ROUTES = (("GET", "/v1/models"), ("POST", "/v1/audio/transcriptions"), ("POST", "/v1/audio/speech"))
state = {"read": None, "hashes": set()}


def digest(value):
    return hashlib.sha256(value.encode()).hexdigest()


def parse(text):
    names, hashes = set(), set()
    for line in text.splitlines():
        line = line.strip()
        if not line or line.startswith("#"):
            continue
        parts = line.split()
        if len(parts) != 2 or not re.fullmatch("[a-z][a-z0-9]{1,31}", parts[0]) or not re.fullmatch("[0-9A-Fa-f]{64}", parts[1]):
            return set()
        if parts[0] in names or parts[1].lower() in hashes:
            return set()
        names.add(parts[0])
        hashes.add(parts[1].lower())
    return hashes


def clients():
    if CLIENT_FILE and (state["read"] is None or time.monotonic() - state["read"] >= 1):
        state["read"] = time.monotonic()
        try:
            with open(CLIENT_FILE, encoding="utf-8") as file:
                state["hashes"] = parse(file.read())
        except (OSError, ValueError):
            state["hashes"] = set()
    return state["hashes"]


class Handler(http.server.BaseHTTPRequestHandler):
    def answer(self, status):
        self.rfile.read(int(self.headers.get("Content-Length", 0)))
        self.send_response(status)
        self.send_header("Content-Length", "0")
        self.end_headers()

    def allowed(self):
        if not ADMIN and not CLIENT_FILE:
            return True
        header = self.headers.get("Authorization", "")
        if not header.lower().startswith("bearer "):
            return False
        presented = digest(header[len("bearer "):])
        if ADMIN and presented == digest(ADMIN):
            return True
        return (self.command, self.path.lower()) in CLIENT_ROUTES and presented in clients()

    def handle_request_line(self):
        if "Origin" in self.headers:
            self.answer(403)
        elif (self.command, self.path) == ("GET", "/health"):
            self.answer(200)
        elif not self.allowed():
            self.answer(401)
        elif (self.command, self.path) in CLIENT_ROUTES:
            self.answer(200)
        elif self.command == "POST" and self.path.startswith("/v1/models/"):
            self.answer(202)
        else:
            self.answer(404)

    do_GET = do_POST = handle_request_line

    def log_message(self, *arguments):
        pass


if CLIENT_FILE and os.environ.get("Test__BreakOnClients"):
    sys.exit(1)
clients()
http.server.ThreadingHTTPServer(("127.0.0.1", int(os.environ.get("Test__Port", "5095"))), Handler).serve_forever()

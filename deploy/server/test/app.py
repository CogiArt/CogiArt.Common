# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#
# Stand-in app of the CI dry run: it "migrates" its own database at the start (migrate.sql, peer sign-in over the local socket),
# fails after that when the release holds a file BROKEN, and serves HTTP on the unix socket of its service like a CogiArt app.

import http.server
import os
import pwd
import socket
import socketserver
import subprocess
import sys

# The owner command: run with the settings file only, so before anything that needs the environment of the unit.
if sys.argv[1:2] == ["--resolve"]:
    print(socket.gethostbyname(sys.argv[2]))
    sys.exit(0)
if sys.argv[1:2] == ["--whoami"]:
    print(pwd.getpwuid(os.geteuid()).pw_name)
    sys.exit(0)

here = os.path.dirname(os.path.abspath(__file__))
database = os.path.basename(os.environ["HOME"])
path = os.environ["Urls"].split("unix:", 1)[1]


def psql(*arguments):
    command = ["psql", "-X", "-q", "-v", "ON_ERROR_STOP=1", "-h", "/var/run/postgresql", "-d", database, *arguments]
    return subprocess.run(command, stdout=subprocess.DEVNULL).returncode


class Handler(http.server.BaseHTTPRequestHandler):
    def answer(self, status, text):
        body = text.encode()
        self.send_response(status)
        self.send_header("Content-Length", str(len(body)))
        self.end_headers()
        self.wfile.write(body)

    def do_GET(self):
        if self.path == "/health":
            healthy = psql("-c", "SELECT 1") == 0
            self.answer(200 if healthy else 503, "Healthy" if healthy else "Unhealthy")
        elif self.path == "/headers":
            self.answer(200, f"{self.headers.get('X-Forwarded-For')}|{self.headers.get('Forwarded')}")
        else:
            self.answer(200, "reached " + self.path)

    def do_POST(self):
        self.rfile.read(int(self.headers.get("Content-Length", 0)))
        self.answer(200, "received")

    def address_string(self):
        return "socket"


if psql("-f", os.path.join(here, "migrate.sql")) != 0 or os.path.exists(os.path.join(here, "BROKEN")):
    sys.exit(1)
if os.path.exists(path):
    os.remove(path)
server = socketserver.ThreadingUnixStreamServer(path, Handler)
os.chmod(path, 0o660)
server.serve_forever()

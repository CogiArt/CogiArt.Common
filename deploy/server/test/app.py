# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#
# Stand-in app of the CI dry run: it "migrates" its own database at the start (migrate.sql, peer sign-in over the local socket),
# fails after that when the release holds a file BROKEN, and serves HTTP on the unix socket of its service like a CogiArt app.
# It also plays the commands of CogiArt.Common that connect two apps (--app-token, --app-connection) and that pair an app with its
# house (--pair-offer, --link-to-house, --disconnect-all-apps, --forget-same-server) with their verbs and exit codes,
# The move of the owner's sign-in to the house: --move-* in the app that gives, --owner-import and --owner-handover in the house; all
# in tables of its own database. Its secrets start with "kcsecret-", so the dry run finds one that reached a log.
# Settings that make it misbehave: Test__Fail, Test__Hang and Test__Later name a verb that fails, never ends (like an app version that does
# not know the command and starts as a service) or asks for another run after the first start; Test__State is a state nobody knows;
# Test__BreakOn is a host with which the service does not start; Test__Busy is a file whose removal is the one time separate fails; Test__Own makes
# the connection the owner's own for separate. Test__Fail=owner-import-late stores the sign-in and fails; reset-after-handover resets the house
# right after it answered received; Test__Slow is a verb that waits while its pipe is open; Test__Catch makes a hanging verb answer SIGTERM
# with exit code 0; Test__Closed is what the closed /connect answers instead of 403; Test__Lie is a verb that only says it is done; with Test__BreakOnSpeech the service does not start while it has the
# address of a speech service. With Alpha__Frame__Enabled=true it serves the house's window on a second socket, which passes
# /apps/<name>/<path> on to that app's socket, and it does not start without Alpha__Frame__ServerPreview=true.

import datetime
import hashlib
import http.client
import http.server
import json
import os
import pwd
import secrets
import signal
import socket
import socketserver
import ssl
import stat
import subprocess
import sys
import threading
import time
import urllib.error
import urllib.request
import uuid

MARK = "cogiart-app-token:"
PAIRING_MARK = "cogiart-pairing-code:"
PAIRING = ("--pair-offer", "--link-to-house", "--disconnect-all-apps", "--forget-same-server")
APPS = ("kcalpha", "kcbeta", "kcown")
NAME = pwd.getpwuid(os.geteuid()).pw_name
# install-release asks the new release before it switches to it.
if sys.argv[1:] == ["--check-key-ring"]:
    answer = os.environ.get("Test__Ring", "yes")
    print(answer)
    sys.exit({"yes": 0, "no": 1, "empty": 2, "lost": 3}.get(answer, 4))

# The emergency link itself goes to a terminal only; the stand-in says what it sees.
if sys.argv[1:] == ["--emergency-link"]:
    if not sys.stdout.isatty():
        sys.exit(2)
    print("the output is a terminal")
    sys.exit(0)
# Before an older release: which release was asked to end the emergency links.
if sys.argv[1:] == ["--emergency-link", "revoke-all"]:
    if os.environ.get("Test__Fail") == "emergency-link":
        sys.exit(1)
    with open(f"/var/lib/{pwd.getpwuid(os.geteuid()).pw_name}/emergency-ended", "w") as ended:
        ended.write(os.path.basename(os.path.dirname(os.getcwd())))
    # 9: an app that has not that side; the script goes on.
    sys.exit(9 if os.environ.get("Test__Fail") == "emergency-link-none" else 0)
if sys.argv[1:] == ["--setup-link"]:
    print("https://setup.invalid/#code=test")
    sys.exit(0)

TABLES = (
    "SET client_min_messages = warning;"
    "CREATE TABLE IF NOT EXISTS app_token(app text PRIMARY KEY, id text, hash text, waiting text, used boolean, revoked boolean, expires timestamptz);"
    "CREATE TABLE IF NOT EXISTS app_refusal(app text PRIMARY KEY);"
    "CREATE TABLE IF NOT EXISTS app_connection(app text PRIMARY KEY, secret text, address text, expires timestamptz);"
    "CREATE TABLE IF NOT EXISTS app_link(app text PRIMARY KEY, revoked boolean, origin text, waiting text, hash text);"
    "CREATE TABLE IF NOT EXISTS house_link(secret text, address text, attested boolean);"
    "ALTER TABLE house_link ADD COLUMN IF NOT EXISTS unfinished boolean NOT NULL DEFAULT false;"
    "CREATE TABLE IF NOT EXISTS app_owner(origin text);"
    "CREATE TABLE IF NOT EXISTS app_move(number text, done boolean);"
    "CREATE TABLE IF NOT EXISTS house_account(number text, material text);"
    "CREATE TABLE IF NOT EXISTS house_closed(number text);"
)


def query(sql, tables=TABLES):
    # Over the standard input, so a secret is in no argument of a process.
    command = ["psql", "-X", "-q", "-t", "-A", "-v", "ON_ERROR_STOP=1", "-h", "/var/run/postgresql", "-d", NAME, "-f", "-"]
    result = subprocess.run(command, input=tables + sql, capture_output=True, text=True)
    if result.returncode != 0:
        print(result.stderr, file=sys.stderr)
        sys.exit(1)
    return result.stdout.strip()


def say(code, text):
    print(text, file=sys.stderr)
    sys.exit(code)


def digest(secret):
    return hashlib.sha256(secret.encode()).hexdigest()


def later(days):
    moment = datetime.datetime.now(datetime.timezone.utc) + datetime.timedelta(days=days)
    return moment.strftime("%Y-%m-%dT%H:%M:%SZ")


def misbehave(verb):
    # A command that did nothing and answers 0, as systemd-run reports one that a signal ended.
    if os.environ.get("Test__Silent") == verb:
        sys.exit(0)
    # One that says it did its work and did not.
    if os.environ.get("Test__Lie") == verb:
        print(f"{verb}=done")
        sys.exit(0)
    if os.environ.get("Test__Fail") == verb:
        say(1, "The command failed.")
    if os.environ.get("Test__Hang") == verb:
        # Like a host that shuts down cleanly on SIGTERM: the command would answer 0 without having done its work.
        if os.environ.get("Test__Catch") == verb:
            signal.signal(signal.SIGTERM, lambda number, frame: sys.exit(0))
        # The unit of this command, so the dry run can stop it.
        with open(f"/var/lib/{NAME}/hanging", "w") as hanging, open("/proc/self/cgroup") as group:
            hanging.write(group.read().strip().rsplit("/", 1)[-1])
        time.sleep(600)
    if verb in ("revoke-all", "separate-all"):
        old = query("SELECT to_regclass('app_token') IS NULL;", tables="") == "t"
        if old or os.environ.get("Test__Later") == verb:
            say(8, "The database is older than the connections; run this again after the first start.")
    if verb == "status" and "Test__State" in os.environ:
        print("state=" + os.environ["Test__State"])
        sys.exit(0)


def missing(table):
    return query(f"SELECT to_regclass('{table}') IS NULL;", tables="") == "t"


# The pairing: --pair-offer <app> --return-origin <origin> and --disconnect-all-apps at the house, --link-to-house (the code on the
# standard input) and --forget-same-server in the app.
def pairing_command(arguments):
    verb = arguments[0][2:]
    misbehave(verb)
    if verb == "pair-offer":
        if len(arguments) != 4 or arguments[2] != "--return-origin":
            say(2, "Usage")
        if not stat.S_ISFIFO(os.fstat(1).st_mode):
            say(2, "The code is written into a pipe only.")
        app, origin = arguments[1], arguments[3]
        if query(f"SELECT 1 FROM app_link WHERE origin = '{origin}' AND app <> '{app}' AND NOT revoked;") == "1":
            say(1, "Another connected app uses that return origin.")
        secret = "kcsecret-" + secrets.token_hex(24)
        # The link of the app as before holds until the code is used.
        query(
            f"INSERT INTO app_link VALUES ('{app}', true, '{origin}', '{digest(secret)}', NULL) "
            "ON CONFLICT (app) DO UPDATE SET origin = excluded.origin, waiting = excluded.waiting;"
        )
        print(PAIRING_MARK + os.environ["APP_PUBLIC_HOST"] + " " + secret, flush=True)
        say(0, "A pairing code went into the pipe.")
    if verb == "link-to-house":
        codes = [line[len(PAIRING_MARK):] for line in sys.stdin.read().splitlines() if line.startswith(PAIRING_MARK)]
        if len(codes) != 1:
            say(5, "No code came in.")
        host, secret = codes[0].split(" ")
        # The name of the house has to lead to this machine for this command too.
        if socket.gethostbyname(host) != "127.0.0.1":
            say(1, "The name of the house leads elsewhere.")
        address = f"https://{host}/connect"
        answer = accepted(address + "/pair", secret)
        if not answer:
            say(4 if answer is None else 1, "The house did not take the code.")
        # The house has stored the link, this app has not.
        if os.environ.get("Test__Fail") == "link-to-house-late":
            sys.exit(1)
        # Ends with the link stored: before it was taken over, or before the owner was marked.
        ends = os.environ.get("Test__Fail", "")
        unfinished = "true" if ends == "link-to-house-unfinished" else "false"
        query(f"DELETE FROM house_link; INSERT INTO house_link VALUES ('{secret}', '{address}', true, {unfinished});")
        # The settings of the house could not be taken over: the new link is removed again.
        if ends == "link-to-house-dropped":
            query("DELETE FROM house_link;")
            sys.exit(1)
        if ends in ("link-to-house-unfinished", "link-to-house-unmarked"):
            sys.exit(1)
        if signs_in_at_house():
            query("DELETE FROM app_owner; INSERT INTO app_owner VALUES ('house');")
        say(0, "Paired with the house.")
    if verb == "disconnect-all-apps":
        if not missing("app_link"):
            query("UPDATE app_link SET revoked = true;", tables="")
        say(0, "Every app has to be paired again.")
    if not missing("house_link"):
        query("UPDATE house_link SET attested = false;", tables="")
    say(0, "The link no longer counts as one of this server.")


def signs_in_at_house():
    return os.environ.get("House__SignIn", "").lower() == "true"


# --way-back [--ask-house | --confirm]: what it says about this app, and with --confirm a mark that it ran. Test__Old is a release that
# says no more than its setting.
def way_back_command(arguments):
    print("house-setting=" + ("on" if signs_in_at_house() else "off"))
    if arguments == ["--confirm"]:
        misbehave("way-back")
        query("DELETE FROM app_owner; DELETE FROM house_link;")
        open(f"/var/lib/{NAME}/way-back-ran", "w").close()
        # Ends after the row is gone and before the script turns the setting off.
        if os.environ.get("Test__Fail") == "way-back-late":
            sys.exit(1)
    elif os.environ.get("Test__Old") != "way-back":
        print("owner=" + (query("SELECT origin FROM app_owner;") or "none"))
        row = query("SELECT secret, address, attested, unfinished FROM house_link;")
        secret, address, attested, unfinished = row.split("|") if row else ("", "", "f", "f")
        print("house-link=" + ("paired" if attested == "t" and unfinished == "f" else "none"))
        print("app-name=" + NAME)
        if arguments == ["--ask-house"]:
            if os.environ.get("Test__Old") != "house-link-held":
                print("house-link-held=" + ("yes" if attested == "t" else "no"))
            answer = accepted(address + "/link", secret) if row else "none"
            print("house-answer=" + {True: "holds", False: "ended", None: "unreachable"}.get(answer, "none"))
    sys.exit(0)


# The issuing side: --app-token issue <app> [--again] | renew <app> | deny <app> | status <app> | revoke-all.
def token_command(verb, app, again):
    misbehave(verb)
    if verb == "revoke-all":
        for other in APPS:
            if other != NAME:
                query(
                    f"INSERT INTO app_token VALUES ('{other}', '{uuid.uuid4()}', '', NULL, false, true, now()) "
                    "ON CONFLICT (app) DO UPDATE SET revoked = true, waiting = NULL;"
                )
        say(0, "Every app needs a new yes.")
    if app == NAME or app not in APPS:
        say(2, "This app issues no token for an app of that name.")
    row = query(f"SELECT CASE WHEN revoked THEN 'revoked' WHEN expires <= now() THEN 'expired' ELSE 'active' END, used, id FROM app_token WHERE app = '{app}';")
    state, used, token_id = row.split("|") if row else ("none", "f", "")
    if verb == "status":
        print(f"state={state}")
        sys.exit(0)
    if verb == "deny":
        query(f"INSERT INTO app_token VALUES ('{app}', '{uuid.uuid4()}', '', NULL, false, true, now()) ON CONFLICT (app) DO UPDATE SET revoked = true, waiting = NULL;")
        say(0, f"'{app}' has no access.")
    if not stat.S_ISFIFO(os.fstat(1).st_mode):
        say(2, "The token is written only into a pipe.")
    secret = "kcsecret-" + secrets.token_hex(24)
    expires = later(90)
    if verb == "issue":
        if state == "active" and used == "t":
            say(4, f"'{app}' has an active token already.")
        if state == "revoked" and not again:
            say(7, "The owner said no; nothing was issued.")
        token_id = str(uuid.uuid4())
        query(f"DELETE FROM app_token WHERE app = '{app}'; INSERT INTO app_token VALUES ('{app}', '{token_id}', '{digest(secret)}', NULL, false, false, '{expires}');")
    elif verb == "renew":
        if state != "active":
            say(5, f"'{app}' has no active token to renew.")
        query(f"UPDATE app_token SET waiting = '{digest(secret)}' WHERE app = '{app}';")
    else:
        say(2, "Usage")
    print(MARK + json.dumps({"id": token_id, "token": secret, "expiresUtc": expires}), flush=True)
    sys.exit(0)


def accepted(address, secret):
    context = ssl._create_unverified_context()  # the dry run's Caddy has a certificate of its own authority
    request = urllib.request.Request(address, headers={"Authorization": "Bearer " + secret})
    try:
        with urllib.request.urlopen(request, context=context, timeout=10) as answer:
            return answer.status == 200
    except urllib.error.HTTPError as error:
        return False if error.code == 401 else None
    except OSError:
        return None


# The receiving side: --app-connection pair <app> <address> [--again] | due|renew|status|separate <app> | separate-all.
def connection_command(verb, app, address, again):
    misbehave(verb)
    if verb == "separate-all":
        for other in APPS:
            if other != NAME:
                query(f"DELETE FROM app_connection; INSERT INTO app_refusal VALUES ('{other}') ON CONFLICT DO NOTHING;")
        say(0, "Every app needs a new yes.")
    if app == NAME or app not in APPS:
        say(2, "This app connects to no app of that name.")
    if verb == "separate":
        if os.path.exists(os.environ.get("Test__Busy", "")):
            os.remove(os.environ["Test__Busy"])
            say(1, "The connection was changed meanwhile.")
        if "Test__Own" in os.environ:
            say(3, "The connection is the owner's own.")
        query(f"DELETE FROM app_connection WHERE app = '{app}'; INSERT INTO app_refusal VALUES ('{app}') ON CONFLICT DO NOTHING;")
        say(0, "The secret is gone.")
    row = query(f"SELECT secret, address, expires > now() + interval '30 days' FROM app_connection WHERE app = '{app}';")
    if verb == "status":
        refused = query(f"SELECT 1 FROM app_refusal WHERE app = '{app}';") == "1"
        print("state=paired" if row else "state=refused" if refused else "state=none")
        sys.exit(0)
    if verb == "due":
        if not row:
            say(4, "There is no connection.")
        secret, address, far = row.split("|")
        answer = accepted(address, secret)
        if answer is False:
            say(0, "The secret is refused: renew now.")
        if far == "t":
            say(6, "No renewal is due.")
        say(0, "Renew now.") if answer else say(4, "The secret ends soon, but the app does not answer.")
    if verb not in ("pair", "renew"):
        say(2, "Usage")
    lines = [line for line in sys.stdin.read().splitlines() if line.startswith(MARK)]
    if verb == "renew" and not row:
        say(4, "There is no connection.")
    if len(lines) != 1:
        say(5, "No secret came in.")
    content = json.loads(lines[0][len(MARK):])
    if verb == "renew":
        address = row.split("|")[1]
    else:
        host = address.split("/")[2]
        if host not in [value for name, value in os.environ.items() if name.startswith("Beta__Hosting__SameMachineHosts__")]:
            say(1, "The settings do not allow this host.")
        if query(f"SELECT 1 FROM app_refusal WHERE app = '{app}';") == "1" and not again:
            say(7, "The owner said no.")
        query(f"DELETE FROM app_refusal WHERE app = '{app}';")
    query(
        f"INSERT INTO app_connection VALUES ('{app}', '{content['token']}', '{address}', '{content['expiresUtc']}') "
        "ON CONFLICT (app) DO UPDATE SET secret = excluded.secret, address = excluded.address, expires = excluded.expires;"
    )
    if accepted(address, content["token"]):
        say(0, "The connection is ready.")
    say(4, "The secret is stored, but the app could not be asked.")


HEADER = "cogiart-owner-handover 1"


# The app that gives: --move-state [--ask-house] | --move-begin | --move-export | --move-commit <number> | --move-abort <number>.
def move_command(verb, number):
    misbehave(verb)
    row = query("SELECT number, done FROM app_move;")
    stored, done = row.split("|") if row else ("", "f")
    root_file = f"/etc/{NAME}/sign-in-at-house"
    written = open(root_file).read().strip() if os.path.exists(root_file) else None
    if verb == "move-state":
        print("state=" + ("none" if not stored else "moved" if done == "t" else "running"))
        if stored:
            print("handover=" + stored)
        if number == "--ask-house":
            link = query("SELECT secret, address, attested FROM house_link;")
            secret, address, attested = link.split("|") if link else ("", "", "f")
            print("house-link=" + ("paired" if attested == "t" else "none"))
            answer = accepted(address + "/link", secret) if link else "none"
            print("house-answer=" + {True: "holds", False: "ended", None: "unreachable"}.get(answer, "none"))
        sys.exit(0)
    if verb == "move-begin":
        if done == "t":
            say(7, "Moved already.")
        if not stored:
            stored = str(uuid.uuid4())
            query(f"INSERT INTO app_move VALUES ('{stored}', false);")
        print("handover=" + stored)
        sys.exit(0)
    if verb == "move-export":
        if not stat.S_ISFIFO(os.fstat(1).st_mode):
            say(2, "The message is written into a pipe only.")
        if not stored or done == "t":
            say(7, "No move is running.")
        material = "kcsecret-move-" + secrets.token_hex(24)
        print(HEADER + "\n" + json.dumps({"handover": stored, "secret": material}) + "\nend " + stored, flush=True)
        sys.exit(0)
    if verb == "move-commit":
        if number != stored or (done != "t" and written != number):
            say(7, "No such move, or root's file does not name it.")
        query("UPDATE app_move SET done = true;")
        print("move-commit=done")
        sys.exit(0)
    if verb == "move-abort":
        if stored and (done == "t" or number != stored or written is not None):
            say(7, "Not opened.")
        query("DELETE FROM app_move;")
        print("move-abort=done")
        sys.exit(0)
    say(2, "Usage")


# The house: --owner-import [--check] with the message on the standard input, --owner-handover <number>.
def house_command(verb, argument):
    account = query("SELECT number FROM house_account;")
    if verb == "owner-import" and argument == "--check":
        # 4a alone: the check of a house that has the account.
        misbehave("owner-import-check-4a" if account else "owner-import-check")
        print("account=present" if account else "account=none", flush=True)
        if account:
            # As the house says it, for a person who asks by hand.
            print("The house has an account already. Nothing was changed.", file=sys.stderr)
        sys.exit(6 if account else 0)
    misbehave(verb)
    if verb == "owner-handover":
        if account == argument:
            if os.environ.get("Test__Fail") == "reset-after-handover":
                query(f"DELETE FROM house_account; INSERT INTO house_closed VALUES ('{argument}');")
            print("handover=received")
            sys.exit(0)
        query(f"INSERT INTO house_closed VALUES ('{argument}');")
        print("handover=not-received")
        sys.exit(3)
    if not stat.S_ISFIFO(os.fstat(0).st_mode):
        say(2, "The message is read from a pipe only.")
    lines = sys.stdin.read().split("\n")
    if os.environ.get("Test__Slow") == verb:
        time.sleep(3)
    if len(lines) != 4 or lines[0] != HEADER or lines[3]:
        say(5, "The message is not valid.")
    content = json.loads(lines[1])
    number = content["handover"]
    if lines[2] != "end " + number:
        say(5, "The message is not valid.")
    if query(f"SELECT 1 FROM house_closed WHERE number = '{number}';"):
        say(7, "This number is closed.")
    if account and account != number:
        say(6, "The house has an account.")
    if not account:
        query(f"INSERT INTO house_account VALUES ('{number}', '{content['secret']}');")
    if os.environ.get("Test__Fail") == "owner-import-late":
        say(1, "The answer got lost.")
    print("handover=" + number)
    sys.exit(0)


# The owner command: run with the settings file only, so before anything that needs the environment of the unit.
# Beside --reset-owner, a command every release has: how it runs, for the dry run alone.
if sys.argv[1:3] == ["--reset-owner", "--resolve"]:
    print(socket.gethostbyname(sys.argv[3]))
    sys.exit(0)
if sys.argv[1:] == ["--reset-owner", "--whoami"]:
    print(NAME)
    sys.exit(0)
if sys.argv[1:] and sys.argv[1].startswith("--move-"):
    move_command(sys.argv[1][2:], sys.argv[2] if len(sys.argv) > 2 else "")
if sys.argv[1:] and sys.argv[1] in ("--owner-import", "--owner-handover"):
    house_command(sys.argv[1][2:], sys.argv[2] if len(sys.argv) > 2 else "")
if sys.argv[1:2] == ["--way-back"]:
    way_back_command(sys.argv[2:])
if sys.argv[1:] == ["--reset-owner"]:
    print("owner=" + (query("SELECT origin FROM app_owner;") or "none"))
    sys.exit(0)
if sys.argv[1:2] == ["--app-token"]:
    token_command(sys.argv[2], sys.argv[3] if len(sys.argv) > 3 else "", sys.argv[4:] == ["--again"])
if sys.argv[1:] and sys.argv[1] in PAIRING:
    pairing_command(sys.argv[1:])
if sys.argv[1:2] == ["--app-connection"]:
    connection_command(sys.argv[2], sys.argv[3] if len(sys.argv) > 3 else "", sys.argv[4] if len(sys.argv) > 4 else "", sys.argv[5:] == ["--again"])

here = os.path.dirname(os.path.abspath(__file__))
database = os.path.basename(os.environ["HOME"])
path = os.environ["Urls"].split("unix:", 1)[1]


def psql(*arguments):
    command = ["psql", "-X", "-q", "-v", "ON_ERROR_STOP=1", "-h", "/var/run/postgresql", "-d", database, *arguments]
    return subprocess.run(command, stdout=subprocess.DEVNULL).returncode


def signed_in(header):
    presented = digest(header.removeprefix("Bearer "))
    # A waiting secret takes the place of the first one when it signs in.
    query(f"UPDATE app_token SET hash = waiting, waiting = NULL, expires = now() + interval '90 days' WHERE waiting = '{presented}' AND NOT revoked;")
    return query(f"UPDATE app_token SET used = true WHERE hash = '{presented}' AND NOT revoked AND expires > now() RETURNING 1;") == "1"


# The house's side of a link: /connect/pair uses up a code, in the place of the app's earlier link; /connect/link says whether it holds.
def house_knows(route, header):
    presented = digest(header.removeprefix("Bearer "))
    if route == "/connect/pair":
        return query(f"UPDATE app_link SET hash = waiting, waiting = NULL, revoked = false WHERE waiting = '{presented}' RETURNING 1;") == "1"
    return query(f"SELECT 1 FROM app_link WHERE hash = '{presented}' AND NOT revoked;") == "1"


# What the speech service of this server answers to the app, asked from inside its unit with the key of its settings file.
def speech_service():
    address = os.environ.get("Speech__LocalSttUrl", "")
    if not address:
        return "none"
    request = urllib.request.Request(address + "v1/models", headers={"Authorization": "Bearer " + os.environ.get("Speech__ApiKey", "")})
    try:
        with urllib.request.build_opener(urllib.request.ProxyHandler({})).open(request, timeout=5) as answer:
            return str(answer.status)
    except urllib.error.HTTPError as error:
        return str(error.code)
    except OSError:
        return "unreachable"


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
        elif self.path == "/speech":
            self.answer(200, speech_service())
        elif self.path in ("/connect/pair", "/connect/link"):
            self.answer(200 if house_knows(self.path, self.headers.get("Authorization", "")) else 401, "the house")
        elif self.path == "/connect" and os.environ.get("Alpha__Mcp__AllowFromSameMachine") != "true":
            self.answer(int(os.environ.get("Test__Closed", "403")), "closed")
        elif self.path == "/connect":
            ok = signed_in(self.headers.get("Authorization", ""))
            self.answer(200 if ok else 401, "signed in" if ok else "not signed in")
        else:
            self.answer(200, "reached " + self.path)

    def do_POST(self):
        self.rfile.read(int(self.headers.get("Content-Length", 0)))
        self.answer(200, "received")

    def address_string(self):
        return "socket"


class Window(Handler):
    def do_GET(self):
        parts = self.path.split("/", 3)
        if len(parts) < 4 or parts[1] != "apps":
            self.answer(200, "the window")
            return
        connection = http.client.HTTPConnection("app", timeout=5)
        try:
            connection.sock = socket.socket(socket.AF_UNIX)
            connection.sock.connect(os.environ[f"Alpha__Frame__Apps__{parts[2]}__Socket"])
            connection.request("GET", "/" + parts[3])
            answer = connection.getresponse()
            self.answer(answer.status, answer.read().decode())
        except (KeyError, OSError):
            self.answer(502, "no way to the app")
        finally:
            connection.close()


def listen(address, handler):
    if os.path.exists(address):
        os.remove(address)
    listening = socketserver.ThreadingUnixStreamServer(address, handler)
    os.chmod(address, 0o660)
    return listening


window = os.environ.get("Alpha__Frame__Enabled") == "true"
if window and os.environ.get("Alpha__Frame__ServerPreview") != "true":
    print("The frame is not ready for the server mode.", file=sys.stderr)
    sys.exit(1)
query("")
if os.environ.get("Test__BreakOnSpeech") and os.environ.get("Speech__LocalSttUrl"):
    sys.exit(1)
if os.environ.get("Test__BreakOn") in [value for name, value in os.environ.items() if name.startswith("Beta__Hosting__SameMachineHosts__")]:
    sys.exit(1)
if psql("-f", os.path.join(here, "migrate.sql")) != 0 or os.path.exists(os.path.join(here, "BROKEN")):
    sys.exit(1)
# Root's file there and no move in the database (a backup from before the move): the switch is done before the app serves.
if os.path.exists(f"/etc/{NAME}/sign-in-at-house") and not query("SELECT 1 FROM app_move;"):
    with open(f"/etc/{NAME}/sign-in-at-house") as written:
        query(f"INSERT INTO app_move VALUES ('{written.read().strip()}', true);")
if window:
    frame = listen(os.environ["Alpha__Frame__Socket"], Window)
    threading.Thread(target=frame.serve_forever, daemon=True).start()
listen(path, Handler).serve_forever()

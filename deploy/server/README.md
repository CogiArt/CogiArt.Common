# Server scripts for CogiArt apps

One set of scripts for every app that runs as a service on a Debian/Ubuntu server behind Caddy, with its own PostgreSQL database.
An app brings only its configuration file and an example of its settings; every name (user, database, folders, socket, units) follows
from `APP`. Apps on one server do not share a database, a user, a socket or a settings file.

The dry run of CI (`test/run.sh`, workflow "Server deploy scripts") installs stand-in apps on a throwaway machine, upgrades,
installs broken releases, fails backups and restores on purpose, connects one of them to the other, and gives three of them, one with an
underscore in its name, client keys of a stand-in speech service. It has not been run with a real app, a real speech service or on a real server.

## What an app brings

`deploy/app.conf` (read line by line, never executed) and the settings example it names, next to it. Example:

```
APP=notes
EXEC=/usr/bin/dotnet /opt/@APP@/current/api/Notes.Api.dll
SERVICE_ARGS=--Logging:LogLevel:Microsoft.EntityFrameworkCore=Warning
ENTRY=api/Notes.Api.dll
HEALTH_PATH=/health
ENV_EXAMPLE=notes.env.example
BODY_LIMIT=55MB
MEMORY_MAX=1536M
APT_PACKAGES=libreoffice-writer-nogui libreoffice-calc-nogui libreoffice-impress-nogui fonts-crosextra-carlito tzdata
BLOCKED_PATHS=/mcp
BACKUP_EXCLUDE=upload-temp
KEYRING_CERTIFICATE=yes
RETENTION_DAYS=14
```

- `APP`: not `auditus`, `distill`, `atrium`, `cogiart`, `postgres`, `root`, `backup` or `caddy`.
- `EXEC`: the program without arguments; `<app>-owner` runs exactly this with its own arguments. `SERVICE_ARGS`: arguments of the
  service only.
- `ENV_EXAMPLE`: becomes `/etc/<app>/<app>.env` once; the literal text `<public-host>` in it is replaced. It is never overwritten.
- `KEYRING_CERTIFICATE=yes`: a certificate for ASP.NET data protection is created and named in the settings
  (`Security__KeyRingCertificatePath` / `...Password`). Leave it out of the example then.
- `BODY_LIMIT`: the largest request the app accepts (the app's server documentation says how much that is).
- `BLOCKED_PATHS`: paths the proxy answers with 403 even for allowed addresses.
- `SAME_SERVER_PATHS`: paths only programs of this server reach (connection from `127.0.0.0/8` or `::1`), without an entry in the
  allowlist; everybody else gets 403. Empty as delivered here; a path cannot be in both lists. The app has to check it as well: the
  proxy is one of two locks. A program calls `https://<public-host>/...` and has to resolve that name to `127.0.0.1`, for itself
  alone: the calling app sets `PRIVATE_HOSTS=yes`, not a line in the server's `/etc/hosts`.
  "This server" includes every local user and process and whatever relays outside traffic over loopback (an SSH port forward, a
  tunnel, another local proxy).
- `PRIVATE_HOSTS=yes`: the unit gets a hosts file of its own, `/etc/<app>/hosts` (the server's `/etc/hosts` plus `127.0.0.1` for
  every name in `/etc/<app>/same-server-names`; the server's other names of the same lines stay). The administrator writes the names
  there, one per line, runs setup again and restarts the unit; the other services of the server resolve as before. `<app>-owner` sees
  the same file. Setup refuses unless the `hosts:` line of `nsswitch.conf` begins with `files`. An app calls such a name on port 443
  only. The neighbour app is a connection like any other: from the second call after foreign text the calling app asks the owner,
  until the owner switches off "can pass things on" for that connection.
- `DB_CONNECTION_LIMIT`: the most connections the app's database role may hold; unset leaves the role as it is. Set
  `Maximum Pool Size` in the connection string of the env file below it (backups use the same role): without, the app meets refused
  connections under load. Setup warns when the line is missing.
- `DB_EXTENSIONS`: PostgreSQL extensions only the superuser can create, from a fixed list; today it holds `vector` (pgvector) alone.
  Setup creates them as `postgres` in the app's database, also in one that exists, and brings them to the installed version after a
  package update; the app's role gets no right for it, so **the app itself must never create or update one**. Name the package in
  `APT_PACKAGES`: it carries the number of the PostgreSQL that runs, for example `postgresql-17-pgvector`. See "Extensions".
- `BACKUP_EXCLUDE`: names directly in `/var/lib/<app>` that are not backed up.
- `CONNECTS_TO`: the apps of this server this app may connect to, as `<app>=<path of its MCP server>`, several separated by
  spaces, for example `CONNECTS_TO=calendar=/mcp`. See "Connections between apps".
- `CONNECT_QUESTION_<app>`: the question `<app>-connect` asks before it connects to that app; one line for every app of
  `CONNECTS_TO`, any printable text, for example `CONNECT_QUESTION_calendar=May Notes read your calendar, asking you each time?`
  When the app lists tools that run without asking (`AllowedTools`), the question names what it reads without asking, what asks every
  time, and that the read text goes to the language model chosen in the app. Change question and list in the same release. After an
  update that changes either, run `setup.sh` of the new release first: it writes the new question, and only then may `<app>-connect` ask.
- `SAME_MACHINE_HOSTS_SETTING`, on the app that connects: the name of its setting that lists the public hosts of this server it may call,
  as in the env file and without the number, for example `Notes__Hosting__SameMachineHosts`.
- `FRAME_SETTINGS` (the house only), `FRAME_NAME` and `FRAME_ORIGIN_SETTING` (the apps in it): see "The window of the house".
- `SPEECH_APP`: the app of this server that brings the speech service, for example `SPEECH_APP=auditus`. Setup then adds `<app>-speech`.
  `APP` may hold underscores then; without them it must be a lower-case letter, then letters or digits. See "The speech service of
  another app".
- Set the keys for connections only with a release of the app that has the commands `--app-token` and `--app-connection`: a restore
  calls them and keeps the app closed when they fail.
- `SAME_MACHINE_SWITCH`, on the app it connects to: the name of its setting that lets programs of this server in, for example
  `Calendar__Mcp__AllowFromSameMachine`. With this key a restore also ends every access the app issued.

The app listens on the unix socket it gets as `Urls` (`/run/<app>/api.sock`) and makes it readable and writable for its group
(mode 0660): the proxy's user reaches it through an access list on that folder. Only the socket belongs in `/run/<app>`: the
access list opens whatever else is created there to the proxy's user too.

A release is `<app>-<version>.tar.gz` with the one top folder `<app>-<version>/`, plain files and folders only. The published app is
in its folder `api/` (the working folder of the service), and `ENTRY` names a file of it. The build run reports the archive's SHA-256.

## Building a release

`build-release.sh <app checkout> <out folder>` builds `<app>-<version>.tar.gz` from a clean checkout: UI, API (`ENTRY` names the
project), `deploy/` and the server scripts of the pinned submodule commit, with LF line ends; it prints the SHA-256. An app's own
`deploy/build-release.sh` only calls it. The build runs in a fresh clone of the two commits, so ignored files of the checkout stay
out. A web UI with a `src/build-info.ts` gets version and commit of the release in it.
`<app>-install-release` says when the release's `deploy/app.conf` or server scripts differ from the last setup.

## Getting the scripts to the server

Copy `deploy/server` of the CogiArt.Common commit the app is built with, together with the app's `deploy/app.conf` and settings
example, to a folder under `/root`, and the release archive into a folder only root can write to (not directly into `/tmp`).

When the scripts come out of the release archive, check it **before** unpacking anything, because they run as root:
`echo "<sha256>  <archive>" | sha256sum --check`, with the sum the build run reported, not one that lies beside the archive.

## On the server, as root

Before the first run: take a snapshot of the server, run with `--check`, and work inside `tmux` so that a lost connection does not
matter. A reload of Caddy by setup also takes over changes to the Caddyfile that were made by hand and not loaded yet.

Updating two apps from an older version and connecting them, step by step: `docs/deploy/update-and-connect.md`.

Setup never restarts Caddy, so sites that are served already stay up. When Caddy does not take the new configuration (for example
because another program holds port 443), it runs as before, the app's site file is put back and setup names who listens.
`<public-host>` is a name with at least two labels and not below `.localhost`, the apps' own rule.

```
./setup.sh ../app.conf <public-host> --check     # what would change
./setup.sh ../app.conf <public-host>
<app>-install-release <archive.tar.gz> <sha256>  # --check
<app>-install-release --rollback
<app>-backup                                     # also every night by a timer
<app>-restore <backup.dump.age> --identity <key> [--files | --database-only]
<app>-restore --finish [--files-checked]         # after a restore that says so
<app>-owner <arguments of the app's command line>
<app>-connect <other app>                        # [--answer yes|no] [--again], only with CONNECTS_TO
<app>-speech                                     # [--remove] [--check], only with SPEECH_APP
<app>-frame --on <host> <app>... | --off         # [--check], only with FRAME_SETTINGS
```

Then add your address to `/etc/caddy/<app>-allowlist.caddy` (empty means 403 for everybody) and reload Caddy.

Setup stops before the first change when a user, group, database, unit, site, folder or command of the app's name exists that it did
not create (its mark is `/etc/<app>/server.conf`). PostgreSQL must be running for that look.

Only one of install, backup and restore runs per app at a time; a nightly backup waits, the others stop with a message.

## Moving an owner's sign-in to the house

For an app that already has an owner with a password of their own, while the house has no account: the sign-in of the app becomes the one
of the house. (When the house has an account, `join-house --replace-own-sign-in` is the way, see "Pairing with the house".)

```
notes-move-sign-in --check     # is everything ready, and what will be different? changes nothing
notes-move-sign-in
```

The app gives, the house takes, and root only connects the two: `notes-owner --move-export` writes the owner's sign-in into a pipe
that `<house>-owner --owner-import` reads. Both apps need `owner-handover` in `RELEASE_COMMANDS`, the release the app would roll back to
`owner-mark`; the two are paired (the app says so with `--move-state --ask-house`) and the house has no account. The order: a backup of both, `--move-begin`
(the app takes no sign-in from here on), the pipe, the question `--owner-handover <number>` whose answer decides, root's file
`/etc/<app>/sign-in-at-house`, `--move-commit`, a backup of the house. The app is opened again only when the house says it has not
taken the sign-in over or has no account. After any interruption, run the same command again.
Success is only reported after the app says so itself (`--move-state`), and the house's answer to `--owner-import --check` counts
only with its word `account=none` or `account=present`. While a move runs, `<app>-install-release` refuses to install and to roll back;
afterwards it takes releases that list `owner-mark` only.
If root's file is there although the app shows no move (a backup of the app from before the move), keep the file: start the app once,
it completes the switch by itself.

An app that these scripts did not set up can give as well. It needs `<app>-owner`, `<app>-backup` (run with `pre-deploy`), its release
in `/opt/<app>/current` with `deploy/app.conf`, the lock `/run/kc/<app>.lock` for its installs, and a file of two lines:

```
APP=auditus
HOUSE_APP=notes_home
```

The script comes with the house's installation: `bash /usr/local/lib/kc-server/notes_home/move-sign-in.sh <that file> [--check]`.

## Interrupted runs

Every command of an app that a script or `<app>-owner` starts runs in a unit named `kc-command-<app>-...`. A script that is interrupted
(Ctrl-C, SIGTERM, a lost session) stops the commands of the apps it holds locked and waits for them before it undoes anything; an app with
a wrapper of its own gives its commands the same names. So an installation, a restore and a move also end a command
`<app>-owner` that was started by hand. A rename of a database counts by what the server shows afterwards. While a restore
is unfinished no backup is made or deleted.

## Connections between apps

Two apps of one server: one uses the other's tools. Both have the commands of CogiArt.Common (`--app-token` and
`--app-connection`), each names the other in its program under the other's `APP`, which therefore is a lower-case letter, then up to
11 letters or digits.

For an app `notes` with `CONNECTS_TO=calendar=/mcp`, the `app.conf` of `calendar` needs `SAME_SERVER_PATHS` with `/mcp` (so `/mcp` is
not in `BLOCKED_PATHS`) and `SAME_MACHINE_SWITCH`; the one of `notes` needs `PRIVATE_HOSTS=yes` and `SAME_MACHINE_HOSTS_SETTING`. When
one is missing, the command names it and changes nothing. Both apps need an installed release that has started once. Then, as root:

```
notes-connect calendar                 # asks the question of app.conf, yes or no
notes-connect calendar --answer yes    # for an installer without a terminal
```

Without a terminal and without `--answer` it does nothing. On a **yes** it does, each step only when needed:

1. checks that `https://<host>/mcp` is closed for other computers: the site Caddy took over holds the rule for the path, and the server's
   own outward addresses (IPv4 and, where there is one, IPv6) get 403. Any other answer, or none, stops it before anything changes;
2. sets the switch of `calendar` to `true` in `/etc/calendar/calendar.env` and restarts `calendar`;
3. adds the host of `calendar` (from `/etc/calendar/host`) to `/etc/notes/same-server-names` and the unit's hosts file, and under the next
   free number to the hosts setting in `/etc/notes/notes.env`, and restarts `notes`;
4. lets `calendar` issue a secret that goes through a pipe into `notes`, never into an argument, a file or a log.

A changed env file changes place as a whole, with owner and mode as before. The files as before lie beside it as `<file>.before-connect`
until both apps run with the new ones; when an app does not get healthy, its files come back and the message names what stays. A switch the
run itself turned on goes off again, with a restart of `calendar`, when the run fails or is interrupted before `calendar` issued a secret,
or when `calendar` refuses one. Running the
command again stores a new secret and changes no file; it restarts an app whose env or hosts file is newer than its last start, for
example after a run that ended early. On a **no** no file changes; `calendar` keeps the no (and revokes an access that exists), and
`notes` drops the secret it holds: a later yes is refused until `--again` is given as well. The same holds after the owner deleted the connection in `notes`. A connection the owner made in the
settings of `notes` is left alone.

`notes-connections.timer` looks once a day: it asks whether a secret is due and renews it then. It never issues a first secret and
never connects. Asking waits until no other job of `notes` runs; renewing takes the locks of both apps, in the order of their names, and waits up to ten
minutes for a backup, install or restore of either. A failure with one app does not stop the others; the unit then ends as failed
(`systemctl --failed`, `journalctl -u notes-connections`). That is also so when the other app revoked the access.

The other app may be one that these scripts did not set up. It needs `<app>-owner` with `--app-token`, its release in
`/opt/<app>/current` with `connections` in `RELEASE_COMMANDS` of `deploy/app.conf`, the lock `/run/kc/<app>.lock` for its own scripts, its
settings in `/etc/<app>/<app>.env`, its socket at `/run/<app>/api.sock`, `/etc/<app>/host`, and the file `/etc/<app>/frame.conf`
("The window of the house") with `APP`, `UNIT`, `HEALTH_PATH` and two more lines:

```
SAME_SERVER_PATHS=/mcp
SAME_MACHINE_SWITCH=Auditus__Mcp__AllowFromSameMachine
```

`<app>-owner --app-token` must not take that lock, because the command holds it. The app's site has to answer other computers with 404
on the path, before any allowlist. Its text is not read; instead the answer is asked before the first change and once more after
connecting, and when it is not 404 then, the access is ended and a switch this run set goes off again. Its own restore has to end the access itself.

**Pairing with the house.** One app of a server is the house: it says who may sign in and hands the others their settings. The house
has `IS_HOUSE=yes`, an app that pairs with it `HOUSE_APP=<APP of the house>` and `PRIVATE_HOSTS=yes`. Set these keys only with a release
that has the pairing commands (`KcPairingCommandLine`): a restore calls them. Setup of the app adds the house's host to
`/etc/<app>/same-server-names`, so the service and `<app>-owner` reach the house on this server; set up the house first. The house lets
this server reach its link routes, for example `SAME_SERVER_PATHS=/api/app-link/exchange /api/app-link/link /api/app-link/sections
/api/app-link/sign-in/collect /api/app-link/sign-in/status /api/app-link/sign-in/sign-off` (other computers are then refused on them).
Both apps need a release that has started once. Then, as root:

```
notes-join-house
```

It needs `HOUSE_SIGN_IN_SETTING` in the `app.conf` of `notes` (the name of its `Auth:SignInAtHouse` setting in the env file) and `pairing way-back`
in the `RELEASE_COMMANDS` of its release; run setup again after adding them. That setting belongs in the env file only, never in
`SERVICE_ARGS` or a systemd drop-in, because the command that tells the state reads the env file alone. The order keeps the app closed until the house answers for it:

1. The app says its state (`--way-back --ask-house`). An owner with a password of their own ends the command (exit code 3), and nothing changed
   (see below). A release that does not say all of it ends it too.
2. The service stops, the state is asked again, the setting becomes `true`, the service starts. From here on the app takes no password
   and no setup.
3. The house's code goes through a pipe into the app. The house ends an earlier link of the same app, also one the app never got to
   store, and refuses when another app uses the address.
4. The house is asked whether the link holds. Only then the command reports success. A house without an owner is no failure: the command says
   so and asks for one more run after the house is set up or taken over, because a house may end every link when it gets its owner.

When a step after the setting fails, the app stays closed: solve the cause and run the command again, or `notes-way-back`. On a joined app
it changes nothing while the house confirms the link; a link the house ended is paired anew, and without an answer nothing changes.

**An app whose owner has a password of its own** joins only when root says so:

```
notes-join-house --replace-own-sign-in
```

The house must have an account already (`owner=own` in the answer of `<house>-owner --reset-owner`, which changes nothing without
`--confirm`). Without one the command refuses with exit code 3: the app that was set up first sets the password for all, so the one of
`notes` must not go; when the release of `notes` lists `owner-handover`, the command also names `notes-move-sign-in`. From the pairing on
only the house signs in: the password, authenticator and recovery codes of `notes` no longer count, and a release that knows this removes
them with the first unrestricted sign-in from the house. The AI access (tokens), paired devices and connected apps of `notes` stay; check
them in its settings.

When the run fails or is interrupted before the app says that its owner comes from the house, the link it made no longer signs in
(`--forget-same-server`; settings taken over from the house stay), the setting is turned off again and the password holds as before;
sessions may have ended. When the link cannot be taken back, or root had linked `notes` before and the pairing had begun, `notes` stays
closed and the command says how to go on. When the earlier link is gone or no longer counts as one of this server, `notes` opens its door
and root reads what is left. A run that was killed cannot do that, so `/etc/notes/own-door-closed` lies there from the stop of the service
until the join is done, or until a run has opened the door and started the service: run the command again, it joins the app or opens its
door. An app that was already closed by the setting before the first run (a backup from before the house) stays closed when a run fails.

The switch needs a release whose `--way-back --ask-house` says `house-link-held=yes|no`. With an older one the command changes nothing, also
after a run that was killed, and asks for the new version of `notes` first; installing it is possible while `notes` is closed. When it was
installed before and rolled back, `notes-install-release --rollback` goes to it.

While the setting is on, `<app>-install-release` installs and rolls back only to releases that list `way-back`: another one would not know
the setting and would open the app's own door.

To connect an app that keeps its own sign-in (the setting off), the two commands by hand, in one line:

```
home-owner --pair-offer <name of the app> --return-origin https://<host of the app> | notes-owner --link-to-house
```

The name is the app's own (`AppLink.AppName`), and the app needs `AppLink.ReturnOrigin` (in the server mode the public origin stands
in). Look at the exit code of both sides (`set -o pipefail`). An AI provider the app holds as its own is not replaced: the command names it, and the
owner agrees on the card "Settings from another app" in the app.

**After a restore** the database may hold an access that was ended since. `<app>-restore` therefore ends, before the app starts, every
access the app issued to others and every secret it holds from others, and prints how to connect anew: `notes-connect calendar --again`,
which asks again. It also ends the pairings: a house disconnects every app (`--disconnect-all-apps`), an app no longer counts its link
as one of this server (`--forget-same-server`); both are then paired again (`<app>-join-house`). A restore and a rollback
run these two only when the installed release says it has them: `pairing` in `RELEASE_COMMANDS` of the `deploy/app.conf` **of the release**
(a release without them would start as a server instead). A release without the line is started as it is, and root is told that the
pairings were not ended. An app adds the line in the version that runs `KcPairingCommandLine`, before its migration and start.

A backup from before an app was joined holds the owner's password of that time. Without the setting for the sign-in at the house, for
example on a new server, that password counts after the restore. The restore says so (with `way-back` in `RELEASE_COMMANDS`) and names
`<app>-join-house --replace-own-sign-in`.

A restore runs both pairing commands whatever `server.conf` says; an app without that side answers with exit code 9, which is no
failure. What a release could not run stays in `/etc/<app>/not-ended` until a release with the commands ran it; `setup.sh` reports it.

The commands of the access between apps follow the same rule with `connections` in the same entry: without
the line a restore or rollback does not end the access, says so, and names what root runs. A release that has the commands but not the
line yet (one installed before this change) is ended by hand: `<app>-owner --app-token revoke-all` and `<app>-owner --app-connection
separate-all`.

From before the databases change places until that is done, `/etc/<app>/restore-unfinished` lies there and the service does
not start, also not after a reboot. When it fails, the app stays stopped: solve what the message names, then run `<app>-restore --finish`.
**The way back from the house.** `<app>-way-back` takes an app's sign-in back, also when the house is gone: it needs `way-back` in the
release's `RELEASE_COMMANDS` and `HOUSE_SIGN_IN_SETTING=<name of the Auth:SignInAtHouse setting in the env file>` in `app.conf`. It
stops the service, runs `--way-back --confirm` (link, owner row with its mark, sessions, MCP tokens and paired devices go; content, AI
providers and history stay), sets the setting to `false`, starts the service and shows the setup link (on a terminal only; otherwise it names
`<app>-owner --setup-link`). Each step closes rather than
opens, and running it again finishes it. Afterwards disconnect the app at the house and run `<app>-connect <other app> --again` where
needed.

The AI keys inherited from the house stay. If the house was taken over by someone else, replace them at the providers; after a new
pairing the inherited providers wait on the source card for the owner's consent. Waiting connection codes go; the app's connections to other apps and the apps taking their AI keys from it stay. An app in the local
mode without `Auth:RequireSetupCode` has its setup open to anyone who reaches the local address until the new password is chosen.

**Emergency links before an older release.** An older release would take the session of an emergency link for a normal one. `--rollback`
therefore stops the service and runs `--emergency-link revoke-all` with the release that runs now, when it lists `emergency-link` in its
`RELEASE_COMMANDS`; only exit code 0, 8 (its database has no links yet) or 9 (the app has no sign-in at a house) lets the switch go on.
List it only in an app that signs in at a house.

**One entry per release** says which commands it has, for example `RELEASE_COMMANDS=pairing connections key-ring-check` in its
`deploy/app.conf`. With `KEYRING_CERTIFICATE=yes` and `key-ring-check` listed, `<app>-install-release` asks the new release
`--check-key-ring` before it switches: only `yes` goes on, and `empty` for a first installation (the printed word counts, not the
exit code). `<app>-connect` and the daily renewal run a command of an app only when its installed release lists `connections`; otherwise nothing
is run and they say which app needs a newer release. A connection of such a release is not renewed until then and ends with its secret.
`owner-handover` says that the release has its commands of the
move of the owner's sign-in to the house, `owner-mark` that it knows the mark of a moved sign-in (enough for a release to roll back
to). The app builds both; no script here reads them.
An app guards the entry with a test: `KcReleaseCommandList.Problems(<app.conf text>, <source texts>)` is empty.
An app with a key ring is restored with `--files`; `--database-only`
puts back the database alone and says what may have to be entered anew.

A run with `--files` that was cut off between the databases and the folders (power loss) also stays closed: `--finish` then names the
databases and folders that are there and goes on only with `--files-checked`, after you made sure that both in use are of one moment.
The same applies when the database could not be renamed in such a run: the mark stays even though both may still be as before.
When the command fails because the installed release needs a newer database than the backup has, install the release the backup is from,
finish the restore with it, then upgrade.
Without an installed release the first one does it before it starts. A backup from before the connections has no place for the no yet: the
app starts, the no is written right after, and until that worked (`/etc/<app>/connections-to-end`) nothing is connected or renewed.

An app taken out of `CONNECTS_TO` stays connected until its secret ends; setup names the two commands that end it at once.

`<app>-owner` hands on only the commands of CogiArt.Common and of the move of a sign-in, and only those the installed release lists in
`RELEASE_COMMANDS` (`--reset-owner` and `--setup-link` need no word). Anything else ends with exit code 2 and the list of what it takes,
and nothing starts. Of `connections` and `owner-handover` it takes the side the app has by its `app.conf` (`SAME_MACHINE_SWITCH` or
`SAME_SERVER_PATHS`: `--app-token`; `CONNECTS_TO`: `--app-connection`; `IS_HOUSE`: `--owner-*`; `HOUSE_APP`: `--move-*`), because a program that is asked a switch it does not handle starts as a second server. The list is in `owner-command.sh`.
It stops a command after 15 minutes (`KC_COMMAND_SECONDS`), the scripts stop theirs after two.

## The speech service of another app

One app of the server brings a speech service (unit `<speech app>-stt`, `http://127.0.0.1:5095/`); others use it with a client key of
their own. For an app `notes` with `SPEECH_APP=auditus`, as root:

```
notes-speech --check     # what would change
notes-speech
notes-speech --remove
```

It expects of the app that brings the service: `/etc/auditus`, the group and unit `auditus-stt`, a line `stt X.Y.Z` in
`/opt/auditus/current/RELEASE` with 1.2.0 or later (older ones know no client keys), and a key of its own for the service. When one of
these is missing, nothing is changed. Without the unit the command says so and ends with exit code 0: the app works without speech.

What it does, each step only when needed:

1. writes a new key as `Speech__ApiKey` into `/etc/notes/notes.env` (owner and mode as before);
2. writes `notes <SHA-256 of the key>` into `/etc/auditus/stt-clients/clients` (`root:auditus-stt` 0640, folder 0750). The whole file is
   checked and changes place in one move, because one bad line shuts out every app. The service takes letters and digits only, so an
   app `my_notes` is `mynotes` there, and only there;
3. names that file to the service by the drop-in `/etc/systemd/system/auditus-stt.service.d/clients.conf` and restarts `auditus-stt`. That
   happens for the first app only and ends a dictation that runs at that moment; `auditus` itself is not restarted;
4. asks the service with the key (200), with a wrong one (401), and whether the key opens more than a client's routes (it must not);
5. sets `Speech__LocalSttUrl=http://127.0.0.1:5095/`, restarts `notes` and waits until it is healthy.

- The key is in the settings file of `notes` only, never in an output, an argument or a log. The administrator's key of the service is
  not read, and an app that holds it gets a key of its own instead.
- When `notes` does not get healthy, its settings file comes back as before, and the hash of a new key goes. When `auditus-stt` does not
  start with the drop-in, the drop-in goes and it runs as before.
- Do not edit the settings file while the command runs: its way back puts the file back as it was at the start.
- A run that ended early is made up by the next one. The key in the settings file is the one that counts: after a lost or broken
  client file, or on a new server with the old settings file, run the command again for every app. Restores, rollbacks and new
  releases touch neither the settings file nor the client file, so key and hash stay together.
- It holds the locks of both apps, in the order of their names.
- Two apps set up on the server whose names differ in underscores only (`my_notes` and `mynotes`) would be one app to the service. The
  command refuses both, whether the other one uses the service or not, and changes nothing. `--remove` still works; it takes the line out
  only when it is the one of the key in the app's own settings file, else it says so and leaves it.
- With a client key an app lists models, transcribes and speaks. It cannot install a model: that is done in `auditus` only.
- The app has to start with an empty `Speech__LocalSttUrl`: that is what `--remove` leaves.
- `--remove` empties the address, takes the key out, restarts `notes`, then takes its line out of the client file; the service refuses the key
  about a second later. The drop-in stays. An address that names another service is left alone.
- When the service is down later, only dictation and voice of `notes` are; `notes` stays healthy. After a rollback of `auditus` to a
  release with a service before 1.2.0 the keys are refused until a newer one is back; nothing has to be run again.
- The unit of `notes` needs no change: it denies link-local addresses only (`IPAddressDeny=link-local`), so `127.0.0.1` is open to it.

## The window of the house

The house's program can serve a second web server under a host name of its own, which passes requests on to the apps over their
sockets. The `app.conf` of the house has `FRAME_SETTINGS=Home__Frame` (the prefix of its settings for it), the one of each app in the
window `FRAME_NAME=Notes` (its name under `Home__Frame__Apps`) and `FRAME_ORIGIN_SETTING=Notes__Hosting__FrameOrigins__0` (its
setting that lets the window show it). Run setup again after adding them. The apps are joined to the house (`<app>-join-house`), the
host has a DNS entry for this server, and as root:

```
home-frame --on window.example.org notes calendar --check     # what would change
home-frame --on window.example.org notes calendar
home-frame --off
```

**What this gives:** the house's user gets to the socket of each named app by an access list on `/run/<app>`, as the proxy's user
does, set by a drop-in of the app's unit (never by group membership). The house's program can then reach **every route** of that app
and name any client address to it.

- `--on` also sets the window's address in each app and `Enabled`, `Origin`, the sockets and the addresses in the house's env file,
  and adds `/etc/caddy/sites/<house>.window.caddy`, then restarts the apps and the house. The house's allowlist says who reaches the
  window; its `BLOCKED_PATHS` stay blocked there, and `SAME_SERVER_PATHS` stay closed to other computers. The largest `BODY_LIMIT` counts.
- It sets no preview switch of the house. A house that does not start with the window says why; the command shows that and takes
  everything back, as after any other failure.
- `--off` also finishes a half done run. To change the host or the apps, or after a new `BODY_LIMIT` or host name of one of them,
  switch off and on again.
- Releases, rollbacks, restores and setup leave the window as it is. `<app>-way-back` takes the app's access and window address away;
  the house lists the app until the window is switched off and on without it.

An app that these scripts did not set up can stand in the window as well. It needs what "Moving an owner's sign-in to the house" asks of
it, its sign-in moved to the house, its settings in `/etc/<app>/<app>.env`, its socket at `/run/<app>/api.sock` in a `RuntimeDirectory`
of its unit, the unit running as the owner of that folder, and two files that belong to root alone: `/etc/<app>/host` with its public
host name, and `/etc/<app>/frame.conf`:

```
APP=auditus
HOUSE_APP=notes_home
UNIT=auditus-api
HEALTH_PATH=/api/session
FRAME_NAME=Auditus
FRAME_ORIGIN_SETTING=Auditus__Hosting__FrameOrigins__0
```

`UNIT` is the name of its unit without `.service`; `BODY_LIMIT` is 16MB when it is left out. Never write a `server.conf` for such an
app: that file says that these scripts set it up. Keep `frame.conf` as long as the window is on. A way back of its own does not take the
app out of the window: run `<house>-frame --off` before it.

## Extensions

- Every new database of the app (first setup, trial restore, restore, way back) gets the extensions of `DB_EXTENSIONS` before a dump is
  loaded. The dump is loaded as the app's role as always, without the entries that create or comment these extensions.
- A dump that needs an extension of the list which `DB_EXTENSIONS` does not name is refused, with the key to add. So is a restore on a
  server without the package; the message names it, and the app keeps running. Other extensions are left as they are: one the role
  may create itself loads as before, any other fails.
- After setup added an extension to a database in use, restart the app: it may read the types of the database only when it connects.
- Taking the key away removes nothing from the database. Setup says so, and backups fail until the key is back.
- Before the server moves to another major version of PostgreSQL, install the package for the new one and change `APT_PACKAGES`.

## Going back

- A release that does not get healthy during an upgrade is taken out: the previous one comes back with the database as it was before,
  and the migrated database stays as `<app>_failed_<time>`. If even that restore fails, the service stays stopped and the message
  names the folder with the unencrypted dump.
  To bring the database back by hand then (as root; `XXXXXX` is the folder the message names):

  ```
  runuser -u postgres -- createdb -O <app> -T template0 -E UTF8 <app>_recover
  runuser -u postgres -- psql -c 'REVOKE CONNECT ON DATABASE <app>_recover FROM PUBLIC'
  # only with DB_EXTENSIONS=vector: add --no-comments to pg_restore below, and first
  runuser -u postgres -- psql -d <app>_recover -c 'CREATE EXTENSION vector SCHEMA public'
  runuser -u <app> -- pg_restore -h /var/run/postgresql --no-owner --no-privileges --exit-on-error \
    --dbname=<app>_recover < /var/backups/kc/<app>/.rollback-XXXXXX/dump
  runuser -u postgres -- psql -c "BEGIN; ALTER DATABASE <app> RENAME TO <app>_failed_$(date -u +%Y%m%d%H%M%S); ALTER DATABASE <app>_recover RENAME TO <app>; COMMIT;"
  systemctl start <app>
  rm -r /var/backups/kc/<app>/.rollback-XXXXXX
  ```

  A way back that did not get to its end keeps the app closed; `<app>-restore --finish` then names the installed release, the one
  before, the dump and what is to do, and `<app>-restore --finish --files-checked` takes the place of `systemctl start` above.

- `--rollback` switches to the release that ran before and **leaves the database as it is**: the older release must cope with it.
- `<app>-restore` puts a backup in place of the database. Add `--files` when the files must be of the same moment, for example after
  files were lost or changed wrongly, or on a new server; without it the files stay as they are.
- Back after a restore: the database as before is `<app>_before_<time>`, the folder `/var/lib/<app>.before-<time>`. Stop the service,
  swap the names (`ALTER DATABASE ... RENAME TO ...` as `postgres`, `mv` for the folder) and start it.
- The rollback of an upgrade does not undo changes the new release made to files in the data folder.
- The automatic way back after a failed upgrade turns the database back to the dump taken before it, so what happened while the new
  release was tried is undone: a sign-out of that time is lost, and an emergency link used then works again until its 10 minutes are
  over. If that matters, and only when the previous release lists `emergency-link`: `<app>-owner --emergency-link revoke-all`.
- `--rollback` refuses when the release that runs now cannot end its emergency links. When it never will, root does it by hand, with
  the service stopped. In an app with the sessions of CogiArt.Common:

  ```
  systemctl stop <app>
  runuser -u postgres -- psql -d <app> -v ON_ERROR_STOP=1 -c 'BEGIN;
    UPDATE owner_session SET revoked_utc = now() WHERE revoked_utc IS NULL AND auth_method = 5;
    UPDATE emergency_link SET invalidated_utc = now() WHERE invalidated_utc IS NULL; COMMIT;'
  ```

  An app with sessions of its own keeps them in its own tables: end those of the sessions `emergency_link.session_id` names there.
  Then delete the word `emergency-link` from `RELEASE_COMMANDS` in `/opt/<app>/current/deploy/app.conf` and run
  `<app>-install-release --rollback`.

## A new server

The backups hold the database and the data folder, **not** `/etc/<app>/<app>.env` and **not** the key ring certificate. Keep copies
of both and of the private backup key outside the server. To rebuild: run setup, put the old certificate to
`/etc/<app>/keyring-certificate.pfx` (root:<app> 0640) and its password and your other settings into `<app>.env`, install the
release, then restore with `--files`. The key ring in the backup cannot be read with another certificate.

## Backups

A nightly backup that failed shows in `systemctl --failed` and `journalctl -u <app>-backup`; nothing sends a message. Backups stay
on the server: copy them elsewhere. Databases and dump folders kept from earlier restores are listed at the end of each run; delete
them by hand when they are no longer needed.

`KC_HEALTH_ATTEMPTS` (default 60, two seconds apart) is how long a start may take; `KC_SPACE_RESERVE_KB` (default 102400) is the
free space kept beyond what a backup or restore needs.

## Limits

- A local model service is shared with a linked app only when source and app run under the same user account. Run under different
  accounts (system services, for example Windows services) it is never shared.

- The packages come from the distribution's own sources. `aspnetcore-runtime-10.0` and a current Caddy may need the Microsoft or Caddy
  package source added first; the dry run installs neither .NET nor PostgreSQL (its app is a Python stand-in, the runner has PostgreSQL).
- Tried on Ubuntu only. The check over IPv6 ran only with an address of the machine's own dummy device, not with a real IPv6 network.
- An existing Caddyfile is never changed; setup says when it lacks `import /etc/caddy/sites/*.caddy`.
- Rights on other databases are only reported.
- PostgreSQL extensions the app's role may not create work only when `DB_EXTENSIONS` knows them; that is `vector` alone.

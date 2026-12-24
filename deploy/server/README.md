# Server scripts for CogiArt apps

One set of scripts for every app that runs as a service on a Debian/Ubuntu server behind Caddy, with its own PostgreSQL database.
An app brings only its configuration file and an example of its settings; every name (user, database, folders, socket, units) follows
from `APP`. Apps on one server do not share a database, a user, a socket or a settings file.

The dry run of CI (`test/run.sh`, workflow "Server deploy scripts") installs two stand-in apps on a throwaway machine, upgrades,
installs broken releases, fails backups and restores on purpose. It has not been run with a real app or on a real server.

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
- `BACKUP_EXCLUDE`: names directly in `/var/lib/<app>` that are not backed up.

The app listens on the unix socket it gets as `Urls` (`/run/<app>/api.sock`) and makes it readable and writable for its group
(mode 0660): the proxy's user reaches it through an access list on that folder. Only the socket belongs in `/run/<app>`: the
access list opens whatever else is created there to the proxy's user too.

A release is `<app>-<version>.tar.gz` with the one top folder `<app>-<version>/`, plain files and folders only. The published app is
in its folder `api/` (the working folder of the service), and `ENTRY` names a file of it. The build run reports the archive's SHA-256.

## Building a release

`build-release.sh <app checkout> <out folder>` builds `<app>-<version>.tar.gz` from a clean checkout: UI, API (`ENTRY` names the
project), `deploy/` and the server scripts of the pinned submodule commit, with LF line ends; it prints the SHA-256. An app's own
`deploy/build-release.sh` only calls it. The build runs in a fresh clone of the two commits, so ignored files of the checkout stay
out. `<app>-install-release` says when the release's `deploy/app.conf` or server scripts differ from the last setup.

## Getting the scripts to the server

Copy `deploy/server` of the CogiArt.Common commit the app is built with, together with the app's `deploy/app.conf` and settings
example, to a folder under `/root`, and the release archive into a folder only root can write to (not directly into `/tmp`).

When the scripts come out of the release archive, check it **before** unpacking anything, because they run as root:
`echo "<sha256>  <archive>" | sha256sum --check`, with the sum the build run reported, not one that lies beside the archive.

## On the server, as root

Before the first run: take a snapshot of the server, run with `--check`, and work inside `tmux` so that a lost connection does not
matter. A reload of Caddy by setup also takes over changes to the Caddyfile that were made by hand and not loaded yet.

Setup never restarts Caddy, so sites that are served already stay up. When Caddy does not take the new configuration (for example
because another program holds port 443), it runs as before, the app's site file is put back and setup names who listens.
`<public-host>` is a name with at least two labels and not below `.localhost`, the apps' own rule.

```
./setup.sh ../app.conf <public-host> --check     # what would change
./setup.sh ../app.conf <public-host>
<app>-install-release <archive.tar.gz> <sha256>  # --check
<app>-install-release --rollback
<app>-backup                                     # also every night by a timer
<app>-restore <backup.dump.age> --identity <key> [--files]
<app>-owner <arguments of the app's command line>
```

Then add your address to `/etc/caddy/<app>-allowlist.caddy` (empty means 403 for everybody) and reload Caddy.

Setup stops before the first change when a user, group, database, unit, site, folder or command of the app's name exists that it did
not create (its mark is `/etc/<app>/server.conf`). PostgreSQL must be running for that look.

Only one of install, backup and restore runs per app at a time; a nightly backup waits, the others stop with a message.

## Going back

- A release that does not get healthy during an upgrade is taken out: the previous one comes back with the database as it was before,
  and the migrated database stays as `<app>_failed_<time>`. If even that restore fails, the service stays stopped and the message
  names the folder with the unencrypted dump.
  To bring the database back by hand then (as root; `XXXXXX` is the folder the message names):

  ```
  runuser -u postgres -- createdb -O <app> -T template0 -E UTF8 <app>_recover
  runuser -u postgres -- psql -c 'REVOKE CONNECT ON DATABASE <app>_recover FROM PUBLIC'
  runuser -u <app> -- pg_restore -h /var/run/postgresql --no-owner --no-privileges --exit-on-error \
    --dbname=<app>_recover < /var/backups/kc/<app>/.rollback-XXXXXX/dump
  runuser -u postgres -- psql -c 'BEGIN; ALTER DATABASE <app> RENAME TO <app>_failed_manual; ALTER DATABASE <app>_recover RENAME TO <app>; COMMIT;'
  systemctl start <app>
  rm -r /var/backups/kc/<app>/.rollback-XXXXXX
  ```

- `--rollback` switches to the release that ran before and **leaves the database as it is**: the older release must cope with it.
- `<app>-restore` puts a backup in place of the database. Add `--files` when the files must be of the same moment, for example after
  files were lost or changed wrongly, or on a new server; without it the files stay as they are.
- Back after a restore: the database as before is `<app>_before_<time>`, the folder `/var/lib/<app>.before-<time>`. Stop the service,
  swap the names (`ALTER DATABASE ... RENAME TO ...` as `postgres`, `mv` for the folder) and start it.
- The rollback of an upgrade does not undo changes the new release made to files in the data folder.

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
- Tried on Ubuntu only.
- An existing Caddyfile is never changed; setup says when it lacks `import /etc/caddy/sites/*.caddy`.
- Rights on other databases are only reported.
- PostgreSQL extensions the app's role may not create (for example `vector`) do not work yet: the migration, the nightly backup and
  every upgrade fail. The way there: name them in a key `DB_EXTENSIONS`, create them as `postgres` in every new database of the app
  and restore with `pg_restore --no-comments`.

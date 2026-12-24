# Server scripts for CogiArt apps

One set of scripts for every app that runs as a service on a Debian/Ubuntu server behind Caddy, with its own PostgreSQL database.
An app brings only its configuration file and an example of its settings; every name (user, database, folders, socket, units) follows
from `APP`. Apps on one server do not share a database, a user, a socket or a settings file.

The dry run of CI (`test/run.sh`, workflow "Server deploy scripts") installs two stand-in apps on a throwaway machine, upgrades one,
installs a broken release, backs up and restores. It has not been run with a real app or on a real server.

## What an app brings

`deploy/app.conf` (read line by line, never executed) and the settings example it names, next to it:

```
APP=dictor
EXEC=/usr/bin/dotnet /opt/@APP@/current/api/CogiArt.Dictor.Api.dll
ENTRY=api/CogiArt.Dictor.Api.dll
HEALTH_PATH=/health
ENV_EXAMPLE=dictor.env.example
BODY_LIMIT=16MB
MEMORY_MAX=1536M
APT_PACKAGES=libreoffice-writer-nogui
BLOCKED_PATHS=/mcp
BACKUP_EXCLUDE=upload-temp
KEYRING_CERTIFICATE=yes
RETENTION_DAYS=14
```

- `ENV_EXAMPLE`: becomes `/etc/<app>/<app>.env` once; the literal text `<public-host>` in it is replaced. It is never overwritten.
- `EXEC` may carry arguments, e.g. a log level.
- `KEYRING_CERTIFICATE=yes`: a certificate for ASP.NET data protection is created and named in the settings
  (`Security__KeyRingCertificatePath` / `...Password`). Leave it out of the example then.
- `BLOCKED_PATHS`: paths the proxy answers with 403 even for allowed addresses.
- `BACKUP_EXCLUDE`: names directly in `/var/lib/<app>` that are not backed up.

The app listens on the unix socket it gets as `Urls` (`/run/<app>/api.sock`) and makes it readable and writable for its group.
A release is `<app>-<version>.tar.gz` with the one top folder `<app>-<version>/` and `<archive>.sha256` next to it, without links.

## On the server, as root

```
./setup.sh ../app.conf <public-host> --check     # what would change
./setup.sh ../app.conf <public-host>             # --restart-caddy when it asks for it (every site pauses for a moment)
<app>-install-release <archive.tar.gz>           # --check, --rollback
<app>-backup                                     # also every night by a timer
<app>-restore <backup.dump.age> --identity <key> [--files]
<app>-owner <arguments of the app's command line>
```

Then add your address to `/etc/caddy/<app>-allowlist.caddy` (empty means 403 for everybody) and reload Caddy.

## Limits

- The packages come from the distribution's own sources. `aspnetcore-runtime-10.0` and a current Caddy may need the Microsoft or Caddy
  package source added first; the dry run installs neither .NET nor PostgreSQL (its app is a Python stand-in, the runner has PostgreSQL).
- Tried on Ubuntu only.
- A database with PostgreSQL extensions that the app's role may not create cannot be restored by these scripts.
- An existing Caddyfile is never changed; setup says when it lacks `import /etc/caddy/sites/*.caddy`.
- Rights on other databases are only reported.
- A failed upgrade restores the database into a new one and keeps the migrated one as `<app>_failed_<time>`; restores keep
  `<app>_before_<time>`. Delete them by hand when they are no longer needed.
- The rollback does not undo changes the new release made to files in the data folder.
- Backups stay on the server. Copy them, the private backup key and the key ring certificate with its password elsewhere.

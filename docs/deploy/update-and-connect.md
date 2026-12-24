# Update two apps on a server, then connect them

For a server that already runs an app `notes` and an app `calendar` with an older version of these scripts. Afterwards both run the new
release and `notes` may use the tools of `calendar`. The names stand for your apps; `<...>` is a value you put in. Details of every
command: `deploy/server/README.md`.

The order is fixed, for each app: **first `setup.sh` of the new version, then the release.** The new release needs what the new setup
prepares, and the old scripts stop at keys of the new `app.conf` they do not know. The app that is asked (`calendar`) goes first.

## 0. Before you start

- [ ] Take a snapshot of the server at the provider. It is the way back when everything else fails.
- [ ] Have the two release archives and their SHA-256 at hand, the sums **from the build run**, not from a file beside the archive.
- [ ] Sign in as root and work inside `tmux`, so that a lost connection does not matter.
- [ ] Copies of `/etc/<app>/<app>.env`, of the key ring certificate and of the private backup key lie outside the server.
- [ ] `systemctl --failed` lists nothing of the two apps.
- [ ] The `deploy/app.conf` in each new archive lists `connections` in `RELEASE_COMMANDS`. Without it step 4 refuses to connect.
- [ ] Make a backup of each app now: `calendar-backup`, then `notes-backup`. Each has to end with `Trial restore passed.` and
      `Backup written: ...`.

## 1. Setup of the new version, for `calendar`

Put the archive into a folder only root can write to. Check it **before** unpacking, because its scripts run as root:

```
install -d -m 700 /root/update && cd /root/update
echo "<sha256>  calendar-<version>.tar.gz" | sha256sum --check
tar -xzf calendar-<version>.tar.gz
cd calendar-<version>/deploy/server
./setup.sh ../app.conf "$(cat /etc/calendar/host)" --check
```

`--check` changes nothing. Every line `would: ...` is a change the real run makes. Read them; expected are the scripts and units, the
site of the proxy and new keys of `app.conf`. **Stop** when it wants to create a user, a database or a certificate: these exist, so the
app or the host name is not the one you mean.

Then the same for real:

```
./setup.sh ../app.conf "$(cat /etc/calendar/host)"
```

It ends with `Done. Next: calendar-install-release ...`. Setup overwrites neither the settings file nor the allowlist. A `note:` that a
unit changed and still runs as before needs no restart now: the next step does it.

## 2. The release, for `calendar`

```
calendar-install-release /root/update/calendar-<version>.tar.gz <sha256> --check
calendar-install-release /root/update/calendar-<version>.tar.gz <sha256>
```

It stops the app, keeps the database as it is, starts the new release (which migrates the database) and waits until it is healthy:
`Installed calendar-<version>.` The app is away for that time. Open it in the browser and look at your data before you go on.

An app with a key ring may be asked first whether the new release can open it. `... cannot open the key ring of calendar` means that nothing
was switched and the old release runs on: solve that first, never by deleting keys.

## 3. The same for `notes`

Steps 1 and 2 with `notes` in place of `calendar`. Setup then also names the next command:
`To connect notes with calendar, once both have a release: notes-connect calendar`.

## 4. Connect

```
notes-connect calendar
```

It asks one question and waits for `yes` or `no`. After a yes it prints a line `change: ...` for each thing it changes, restarts the
apps where needed and ends with `notes is connected to calendar.` Look into the settings of `notes`: the connection is there, and its
tools ask before they run.

- On a `no` nothing is connected and the no is kept. To decide anew: `notes-connect calendar --again`.
- `Nothing was done: there is no terminal to ask at.` In a script, add `--answer yes` or `--answer no`.
- `... cannot be connected on this server yet. Nothing was changed.` The lines after it name what is missing in which `app.conf`.
- `The installed release of ... does not list connections in RELEASE_COMMANDS ...` Nothing was changed. That app needs a newer release
  (steps 1 and 2).
- Any other message says whether something was changed. Running the command again is safe.

## 5. The owner's sign-in: wait for the pairing

There is **one setup and one password for all apps**, at the house. An app that belongs to a house gets no setup link of its own: do
not run the setup-link command for it and set no password in it. Until it is paired with the house, leave it as it is and **wait for the
pairing**; it then takes over the sign-in of the house. An app that already has an owner goes on with that sign-in until then. The pairing
is a step of its own, after this guide: "Pairing with the house" in the server README.

**The app's own AI keys stay.** An AI provider the owner entered in the app is not replaced by the pairing, also when the house has the
same one: the app goes on with its own key, and the version of the house waits. The pairing command names what waits. To agree, the
owner opens the AI settings of the app, card "Settings from another app", chooses "Show preview" and confirms with "Use these". All
other providers of the house are there at once.

**The app's own default model stays too**, when the owner chose it: a key of their own is stored at its provider, also a switched-off one,
or the provider needs no key and is switched on. The command names the open question; the owner answers it on the same card: "Use it" or
"Keep the current one" ("Choose myself" when the own model cannot be used at the moment). Until then the default model of the house does
not take its place, so with a switched-off provider everything that uses the default model waits for the answer. An app without a default
model, or with one at a provider that lacks its key, uses the one of the house at once.

## 6. Afterwards

- [ ] `systemctl --failed` lists nothing of the two apps.
- [ ] `systemctl list-timers` shows `notes-backup`, `calendar-backup` and `notes-connections`.
- [ ] From a computer that is not in the allowlist, both sites answer 403.
- [ ] Make a backup of each app again. The ones from before the update belong to the old release.
- [ ] Remove `/root/update`. Remove the snapshot after a few days without trouble.

## When something goes wrong

| What you see | What to do |
|---|---|
| Setup stops | The message names the reason; the parts already done stay and do no harm. Solve it and run setup again. |
| `Back on notes-<old> with the database as before the install` | The new release did not get healthy, the old one runs with the old data. Read `journalctl -u notes`; do not try again before the reason is known. |
| `... stays stopped; the dump as before stays in ...` | Do not start the app. Go on with "Going back" in the server README, or go back to the snapshot. |
| The new release runs, but you want the old one | `notes-install-release --rollback` changes the program only, **the database stays migrated**. When the old release cannot read it, restore the backup of step 0 with `notes-restore <backup> --identity <key> --files`: what was entered since then is gone from the app; the database as it was lies in `notes_before_<time>`. An app with a key ring refuses a restore without `--files`, because its keys lie with the files. |
| `NOT ENDED: ...` after a restore or a rollback | The installed release lacks a command that ends old access. Do what the message says. Do not run the command it warns about: an old release would start as a second server. |
| After a restore | The connection has ended on purpose, and so has a pairing with the house. Connect anew: `notes-connect calendar --again`. Pair anew with the line the restore prints. |
| The connection does harm | In the settings of `notes`, delete it. Or as root: `notes-connect calendar --answer no`. |

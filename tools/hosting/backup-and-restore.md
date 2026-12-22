# Backup and restore

Part of the [operations guide](./README.md), whose conventions apply to every command here.

## Backup

`Backup-VitalSync.ps1` dumps every application database of the running PostgreSQL server except the
key store into a new folder `vitalsync-<timestamp>` below `-Destination`: one custom-format dump per
database, the server's roles in `globals.sql`, and a `manifest.json` that lists the databases and
their table counts. Each dump is read back once before it is kept. The folder only receives its final
name once everything is complete, so an interrupted run never looks like a backup. After a successful
run, every backup older than 30 days is removed, however few backups there are, so personal data
erased from the running system survives in a backup for at most 30 days. The age is taken from the
timestamp in the folder name. The script runs every night, as described under
[The schedule](#the-schedule).

The dumps are uncompressed. The server copies the newest backups offsite with restic, which
compresses and deduplicates them itself. In a compressed dump far more changes from night to night
than the rows that did, so restic would store almost every dump in full. In return, the dumps in the
backup folders take several times the space. Backups with compressed dumps, as older ones have, are
checked and restored the same way.

Right after the data, the key store `vitalsync-keys` is backed up the same way into a folder
`vitalsync-keys-<timestamp>` below `-KeyDestination`, and those backups are removed after 7 days.
`-KeyDestination` is required and must neither be the folder of `-Destination` nor lie in or around
it, so the key store can never be restored together with the data. As long as the server has no key
store yet, before People is deployed for the first time, the script backs up only the data and warns
that the key store is missing.

Right after the key store, a snapshot of OpenBao's storage goes into a folder
`vitalsync-openbao-<timestamp>` below `-OpenBaoDestination`, together with a `manifest.json`, and
those backups are removed after 7 days. The script signs in as `vitalsync-backup` with the file
named by `-OpenBaoLogin`, described under [Setting up OpenBao](./openbao.md#setting-up-openbao), and hands the
secret id to OpenBao only through its input, never on a command line. `-OpenBaoDestination` and
`-OpenBaoLogin` come together, and while OpenBao runs the script takes no backup without them. The
three destinations each lie apart from the others. A snapshot is opened only with the seal key,
which is never kept beside it.

```bash
pwsh ./tools/hosting/Backup-VitalSync.ps1 -Destination ~/backups/vitalsync -KeyDestination ~/backups/vitalsync-keys -OpenBaoDestination ~/backups/vitalsync-openbao -OpenBaoLogin ~/.vitalsync/openbao-backup.json
```

`Rotate-OpenBaoAuditLog.ps1` moves OpenBao's audit log aside under its timestamp, tells OpenBao to
open a new one and removes rotated logs older than 30 days. It warns when OpenBao has written
nothing since the last rotation. It runs every night as well. It sends OpenBao the signal from
inside the container: a signal sent with `docker kill` marks the container as stopped by hand, and
Docker then no longer starts it again when the server restarts.

```bash
pwsh ./tools/hosting/Rotate-OpenBaoAuditLog.ps1
```

### The schedule

A systemd service runs the backup script from the runner's checkout, and a timer starts it every
night at 02:00, before the server's automatic updates. A run the server missed while it was off
follows at the next start.

```bash
sudo tee /etc/systemd/system/vitalsync-backup.service > /dev/null <<EOF
[Unit]
Description=VitalSync backup
Requires=docker.service
After=docker.service

[Service]
Type=oneshot
User=$USER
ExecStart=/usr/bin/pwsh -NoProfile -File $HOME/actions-runner/_work/VitalSync/VitalSync/tools/hosting/Backup-VitalSync.ps1 -Destination $HOME/backups/vitalsync -KeyDestination $HOME/backups/vitalsync-keys -OpenBaoDestination $HOME/backups/vitalsync-openbao -OpenBaoLogin $HOME/.vitalsync/openbao-backup.json
EOF
```

```bash
sudo tee /etc/systemd/system/vitalsync-backup.timer > /dev/null <<'EOF'
[Unit]
Description=VitalSync backup every night

[Timer]
OnCalendar=*-*-* 02:00
Persistent=true

[Install]
WantedBy=timers.target
EOF
```

```bash
sudo systemctl daemon-reload
```

```bash
sudo systemctl enable --now vitalsync-backup.timer
```

Run it once by hand and read its output:

```bash
sudo systemctl start vitalsync-backup.service
```

```bash
journalctl -u vitalsync-backup.service --no-pager -n 30
```

```bash
systemctl list-timers vitalsync-backup.timer
```

The same way, a second service runs `Rotate-OpenBaoAuditLog.ps1`, and a timer starts it every
night at 02:30, after the backup.

```bash
sudo tee /etc/systemd/system/vitalsync-openbao-audit.service > /dev/null <<EOF
[Unit]
Description=VitalSync rotation of the OpenBao audit log
Requires=docker.service
After=docker.service

[Service]
Type=oneshot
User=$USER
ExecStart=/usr/bin/pwsh -NoProfile -File $HOME/actions-runner/_work/VitalSync/VitalSync/tools/hosting/Rotate-OpenBaoAuditLog.ps1
EOF
```

```bash
sudo tee /etc/systemd/system/vitalsync-openbao-audit.timer > /dev/null <<'EOF'
[Unit]
Description=VitalSync rotation of the OpenBao audit log every night

[Timer]
OnCalendar=*-*-* 02:30
Persistent=true

[Install]
WantedBy=timers.target
EOF
```

```bash
sudo systemctl daemon-reload
```

```bash
sudo systemctl enable --now vitalsync-openbao-audit.timer
```

Run it once by hand and read its output. It names the rotated log, or warns that OpenBao has
written nothing since the last rotation:

```bash
sudo systemctl start vitalsync-openbao-audit.service
```

```bash
journalctl -u vitalsync-openbao-audit.service --no-pager -n 30
```

```bash
systemctl list-timers vitalsync-openbao-audit.timer
```

Check that OpenBao writes to the new file: after any request to OpenBao, such as the next backup,
`audit.log` is listed again next to the rotated one.

```bash
docker compose -p <project> exec openbao ls -l /openbao/logs
```

## Restore

`Restore-VitalSync.ps1` restores the data, the key store, or both. With `-Destination` it takes the
newest data backup below it, or the one named with `-Backup`. With `-KeyDestination` it takes the
newest backup of the key store below it, or the one named with `-KeyBackup`. A data backup that
still holds the key store, as older ones do, is restored without it, with a warning.

Without further switches it only checks the backups. It restores into a throwaway PostgreSQL
container, checks that every role of the backup exists, compares every database with the manifest
and removes the container again. The running system is not touched, so this can run as often as
wanted.

Before it touches anything, it checks every database name in the manifest and stops if one holds
anything but lowercase letters, digits and hyphens. It then creates the roles from `globals.sql`
that the server does not have yet, before any database, so that every object finds its owner. Roles
the server already has, `postgres` always among them, stay exactly as they are: a restore never
replaces a password the running system uses, including the new ones chosen on another computer.

```bash
pwsh ./tools/hosting/Restore-VitalSync.ps1 -Destination ~/backups/vitalsync
```

With `-IntoRunningSystem` it replaces the databases of the running system. It asks for
confirmation first, stops every service that uses the databases, creates the missing roles,
recreates each database from the backup, checks it against the manifest and starts the services
again. Everything written since the backup is lost. At its next start People removes every restored
person that was erased since the backup.

```bash
pwsh ./tools/hosting/Restore-VitalSync.ps1 -Destination ~/backups/vitalsync -IntoRunningSystem
```

The key store is restored into the running system only when it is lost: the script stops, before
it stops any service, if `vitalsync-keys` exists and holds any row. There is no switch to override
this. The erasures since the newest backup of the key store are lost with it.

```bash
pwsh ./tools/hosting/Restore-VitalSync.ps1 -KeyDestination ~/backups/vitalsync-keys -IntoRunningSystem
```

With `-OpenBaoDestination` and `-OpenBaoLogin` it checks the newest snapshot of OpenBao below it, or
the one named with `-OpenBaoBackup`. It starts a throwaway OpenBao with the seal key from
`vitalsync-openbao-seal`, restores the snapshot into it, signs in as `vitalsync-backup` and checks
that the master key is there and as hardened as it has to be. The running system is not touched.
The script never restores OpenBao into the running system.

```bash
pwsh ./tools/hosting/Restore-VitalSync.ps1 -OpenBaoDestination ~/backups/vitalsync-openbao -OpenBaoLogin ~/.vitalsync/openbao-backup.json
```

### Restoring OpenBao

OpenBao is restored by hand, and only when its storage is lost: OpenBao stays unhealthy and
`bao status` shows `Initialized false`. Everything changed in OpenBao since the snapshot is lost,
such as a rotation of the master key. The seal key on `vitalsync-openbao-seal` has to be the one the
snapshot was taken with.

1. If the storage is damaged rather than empty, stop OpenBao, empty its volume and start it again:

```bash
docker compose -p <project> stop openbao
```

```bash
docker run --rm -v vitalsync-openbao-data:/data alpine:3.25 find /data -mindepth 1 -delete
```

```bash
docker compose -p <project> start openbao
```

2. Initialize the empty storage. The recovery key and root token it prints are thrown away with
   the restore and are kept nowhere; the root token is needed only for step 4.

```bash
docker compose -p <project> exec openbao bao operator init -recovery-shares=1 -recovery-threshold=1
```

3. Copy the snapshot into the container, from the newest backup of OpenBao, and hand it to
   OpenBao's user. The copy keeps the owner and the mode `0600` of the backup, so OpenBao could not
   read it otherwise:

```bash
docker compose -p <project> cp <backup>/openbao.snap openbao:/tmp/openbao.snap
```

```bash
docker compose -p <project> exec -u root openbao chown openbao /tmp/openbao.snap
```

4. Restore it, signed in with the root token of step 2, which `bao login` asks for:

```bash
docker compose -p <project> exec openbao sh
```

```sh
bao login
```

```sh
bao operator raft snapshot restore -force /tmp/openbao.snap
```

```sh
exit
```

5. Remove the copy and restart People's service. OpenBao holds the master key, the roles and the
   recovery key of the snapshot again, and the root token of step 2 is void.

```bash
docker compose -p <project> exec -u root openbao rm /tmp/openbao.snap
```

```bash
docker compose -p <project> restart people-service
```

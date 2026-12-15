# Moving to another server

Part of the [operations guide](./README.md), whose conventions apply to every command here.

The system is not tied to one server. Moving it means preparing the new one, deploying there and
restoring the newest backup into it. Every command runs on the server it names, from the root of
its runner's checkout.

`old` and `new` stand for SSH aliases of the two servers on the management computer, each set up
like `home-server` under [SSH alias](./management-computer.md#ssh-alias), with the server's address
in the home network. `old` can point to the same address as `home-server`. The new server needs the
key of the management computer, registered as for
[the first management computer](./management-computer.md#ssh-key).

1. On the old server, stop the runner's service, so that from now on the pipeline runs only on the
   new one.

```bash
cd ~/actions-runner && sudo ./svc.sh stop
```

2. Set up the new server as described under [Setting up the server](./server.md),
   signed in to the same tailnet and with a runner of its own.
3. Carry OpenBao over from the newest snapshot of the old server, instead of setting it up anew,
   so that the master key and every role come along. From now on, the master key is not rotated on
   the old server.
   - Copy the newest backup of OpenBao from the old server to the new one. On the management
     computer, with `<openbao-backup>` the newest folder below `~/backups/vitalsync-openbao`:

```powershell
ssh new "mkdir -p ~/backups/vitalsync-openbao"
```

```powershell
scp -3 -r old:backups/vitalsync-openbao/<openbao-backup> new:backups/vitalsync-openbao/
```

   - On the new server, create the volumes:

```bash
pwsh ./tools/hosting/New-VitalSyncVolumes.ps1
```

   - Put the old seal key back. The command asks for it, checks that it is 32 bytes and stops if
     the volume holds a seal key already.

```bash
read -rsp 'Seal key: ' key; echo; printf '%s' "$key" | docker run --rm -i -v vitalsync-openbao-seal:/seal alpine:3.25 sh -c 'test ! -e /seal/seal-1.key || { echo The seal key exists already. >&2; exit 1; }; base64 -d > /tmp/seal.key && test $(wc -c < /tmp/seal.key) -eq 32 || { echo This is not a seal key. >&2; exit 1; }; install -o 100 -g 1000 -m 0400 /tmp/seal.key /seal/seal-1.key && echo The seal key is back.'; unset key
```

   - Create the backup's login with the old credentials of `vitalsync-backup`, as in step 7 under
     [Setting up OpenBao](./openbao.md#setting-up-openbao).
   - Check the snapshot in a throwaway OpenBao, as under [Restore](./backup-and-restore.md#restore). This shows that the
     seal key opens it and that the master key is in it:

```bash
pwsh ./tools/hosting/Restore-VitalSync.ps1 -OpenBaoDestination ~/backups/vitalsync-openbao -OpenBaoLogin ~/.vitalsync/openbao-backup.json
```

   - Create a new CA and certificate, with steps 2 and 3 under
     [Setting up OpenBao](./openbao.md#setting-up-openbao). The new CA key replaces the old one in the password
     manager.
   - Start OpenBao on its own, with step 4 there.
   - Restore the snapshot into it, as under [Restoring OpenBao](./backup-and-restore.md#restoring-openbao) from step 2 on,
     with `vitalsync-openbao-setup` as the project and without restarting People's service.
     Afterwards `bao status` shows `Initialized true` and `Sealed false`.
   - Remove the setup project, with step 8 under [Setting up OpenBao](./openbao.md#setting-up-openbao).
4. Deploy as described under [First deployment](./deploying.md#first-deployment), without setting up OpenBao
   again. Take the parameters from the password manager. People's pseudonym secrets and the
   credentials of its OpenBao roles have to be the old ones, or every person's sign-in is lost and
   People cannot reach its master key. The system starts with empty databases.
5. On the old server, stop every service except PostgreSQL and OpenBao, because the backup reads
   from both. Then take a last backup there and stop the rest of the old system. Nothing written
   afterwards is carried over.

```bash
docker compose -p <project> stop web-frontend backend-for-frontend people-service nutrition-service fitness-service health-analytics-service
```

```bash
pwsh ./tools/hosting/Backup-VitalSync.ps1 -Destination ~/backups/vitalsync -KeyDestination ~/backups/vitalsync-keys -OpenBaoDestination ~/backups/vitalsync-openbao -OpenBaoLogin ~/.vitalsync/openbao-backup.json
```

```bash
docker compose -p <project> stop
```

6. Copy the newest backups of the data and of the key store to the new server, the same way as
   OpenBao's under step 3, into `~/backups/vitalsync` and `~/backups/vitalsync-keys`. On the new
   server, check them, then restore them. The new system's key store is still empty at this point,
   so it may be replaced.

```bash
pwsh ./tools/hosting/Restore-VitalSync.ps1 -Destination ~/backups/vitalsync -KeyDestination ~/backups/vitalsync-keys
```

```bash
pwsh ./tools/hosting/Restore-VitalSync.ps1 -Destination ~/backups/vitalsync -KeyDestination ~/backups/vitalsync-keys -IntoRunningSystem
```

7. On the old server, remove the Serve mappings with `tailscale serve reset`. Remove the old server
   from the tailnet, give the new one its name so the addresses stay the same, and create the
   [Serve mappings](./access.md#tailscale-serve) on the new one.
8. [Check access](./access.md#checking-access) from outside and from the home network, and restart the new
   server once to see the system come back on its own.
9. Set up the [schedule](./backup-and-restore.md#the-schedule) on the new server, and switch it off on the old one:

```bash
sudo systemctl disable --now vitalsync-backup.timer vitalsync-openbao-audit.timer
```

10. Only then, on the old server, remove the Compose project with `docker compose -p <project> down`,
    the volumes, the backups below `~/backups` and the backup's login in `~/.vitalsync`. A backup that
    no scheduled run cleans up keeps erased personal data longer than 30 days. Remove its runner
    with `sudo ./svc.sh uninstall` and then the removal command shown under **Actions → Runners**,
    both in `~/actions-runner`.
11. On every management computer, point `home-server` to the new server's address in the home
    network and remove the aliases `old` and `new` from `~\.ssh\config`. If the new server took
    over the old one's address, remove the old server's fingerprint with
    `ssh-keygen -R <home network address>` and confirm the new one at the next `ssh home-server`.

Only the databases and OpenBao's storage are carried over. What is left behind is either recreated
or not worth keeping:

- **Data Protection keys** — the web frontend creates new ones, so open browser sessions have to
  reload.
- **Broker** — messages not yet delivered are lost. After a clean stop the queues are normally
  empty.
- **OpenBao's audit log** — the new server starts a new one. The old one goes with the old server's
  volumes.
- **pgAdmin** — the server `postgres` is registered again.

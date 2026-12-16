# Troubleshooting

Part of the [operations guide](./README.md), whose conventions apply to every command here.

- **`aspire deploy` stops because an external volume is missing** — run
  `New-VitalSyncVolumes.ps1`, then deploy again.
- **`openbao` stays unhealthy and People's service does not start** — `bao status` and the log of
  `openbao` show why. `Sealed true` and `failed to unseal core` in the log: the seal key on
  `vitalsync-openbao-seal` is missing or not the one the storage was created with. Remove a wrong
  key with
  `docker run --rm -v vitalsync-openbao-seal:/seal alpine:3.25 rm -f /seal/seal-1.key`, put back
  the one from the password manager with the command under
  [Moving to another server](./moving-to-another-server.md), then
  `docker compose -p <project> restart openbao`; it reads the key only when it starts.
  `Initialized false`: the storage is lost; see
  [Restoring OpenBao](./backup-and-restore.md#restoring-openbao). `bao status` fails because the certificate has expired:
  [renew it](./openbao.md#renewing-the-certificate).

```bash
docker compose -p <project> exec openbao bao status
```

```bash
docker compose -p <project> logs --tail 50 openbao
```

- **The backup refuses because OpenBao runs** — pass `-OpenBaoDestination` and `-OpenBaoLogin`, as
  under [Backup](./backup-and-restore.md#backup).
- **A nightly run failed** — `systemctl list-timers 'vitalsync-*'` shows when each timer ran last,
  and `journalctl -u vitalsync-backup.service` or `journalctl -u vitalsync-openbao-audit.service`
  shows its output.
- **The deployment fails because a network's address range overlaps** — the project
  `vitalsync-openbao-setup` still runs; remove it with
  `docker compose -p vitalsync-openbao-setup down`.
- **Nothing answers after a restart, and Docker is stopped** — Docker starts only once the data SSD
  is mounted at `/srv`. `findmnt /srv` shows whether it is; `systemctl status docker` shows why
  Docker did not start.
- **The dashboard rejects the token** — the container has restarted since the token was read; read
  it from the log again.
- **The browser warns that a dashboard address is not secure, or Tailscale answers 400** — the
  address uses `http`. Every tailnet address uses `https`.
- **The dashboard warns that its endpoint is unsecured** — this concerns the telemetry endpoint,
  which accepts telemetry without a key. It is not published and is reachable only inside the
  container network.
- **The deployment job waits for a runner** — the server is off or the runner's service is stopped.
  The build and tests of `main` wait with it, since they run on the same runner. Pull requests are
  not affected. `systemctl status 'actions.runner.*'` shows the service; the run starts once it is
  back.
- **A job fails within seconds, still at Set up job, with no log** — the job-started hook refused
  the run and ended the job before its first step; `journalctl -t vitalsync-job-started` on the
  server says why. The run was started by hand on a branch other than `main`, or a workflow asks
  for the server's runner on another event. Start it again on `main`; a branch is built and tested
  through its pull request, on GitHub's machines.
- **The pipeline does not find `dotnet`, `aspire`, `pwsh` or `docker`** — the runner keeps the
  `PATH` from when it was configured. Add the missing folder to the `.path` file in
  `~/actions-runner`, then restart the service with `sudo ./svc.sh stop` and `sudo ./svc.sh start`
  there.
- **The deployment fails because a port is already allocated** — a second Compose project runs next
  to the hosted one, usually from `aspire deploy` in another checkout. `docker compose ls` shows it;
  remove it with `docker compose -p <project> down`. The volumes are external and stay.

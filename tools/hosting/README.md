# Operating the hosted system

How to set up, deploy, reach and maintain the hosted system described in
[Hosting](../../docs/hosting.md). Where hosting goes next is in the
[Hosting roadmap](../../docs/hosting-roadmap.md).

The system runs on a server with Debian 13 and no desktop, which the owner manages over SSH from a
[management computer](./management-computer.md). Every command in these guides runs on the server,
in an SSH session as the owner's account, unless it says it runs on the management computer.
Commands for the server are written for `bash`, those for the management computer for PowerShell.

The scripts in this folder run in PowerShell 7 (`pwsh`), need only Docker, and find the Compose
project that `aspire deploy` created on their own. If there is more than one, pass `-Project`. They
run from the root of the runner's checkout, `~/actions-runner/_work/VitalSync/VitalSync`, and
`aspire deploy` runs only there, as described under [First deployment](./deploying.md#first-deployment).

## Guides

- [Setting up the server](./server.md) — the base setup of the server, the tools the deployment
  needs, Tailscale and the pipeline's runner. Done once per server.
- [Management computer](./management-computer.md) — setting up the computer the server is managed
  from, and retiring one.
- [Deploying](./deploying.md) — the first deployment, redeploying, changing a parameter,
  rebuilding People's read models, and stopping and starting the system.
- [OpenBao](./openbao.md) — setting up the secret store once per server, during the first
  deployment, and the rare tasks that need its root token: rotating the master key and renewing its
  certificate.
- [Access](./access.md) — the Tailscale Serve mappings, the addresses of the system and its tools,
  signing in, and checking who can reach what.
- [Backup and restore](./backup-and-restore.md) — the nightly backup, its schedule, and restoring
  the data, the key store and OpenBao.
- [Moving to another server](./moving-to-another-server.md) — carrying the system and its data
  over to a new server.
- [Troubleshooting](./troubleshooting.md) — known failures and what each one means.

A new server is set up in the order of this list: the server, a management computer, the first
deployment with OpenBao, the [Tailscale Serve mappings](./access.md#tailscale-serve), and last the
[schedule](./backup-and-restore.md#the-schedule) of the backup.

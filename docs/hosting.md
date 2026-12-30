# Hosting

This document describes how VitalSync is hosted today: where it runs, what runs there, how the
owner reaches it and how its data is kept safe. It states what exists and why, not how to operate
it.

- **Where hosting goes next** — the later stages are described in the
  [Hosting roadmap](./hosting-roadmap.md).
- **How to operate it** — setting up the server and its pipeline runner, setting up OpenBao,
  deploying, the addresses, backups, moving to another server and setting up a management computer
  are in the [operations guide](../tools/hosting/README.md).
- **How the system is composed** — see [Architecture](./architecture.md#runtime-composition), and
  [Technologies](./technologies.md#net-aspire) for how the hosted composition differs from
  development.

## Where it runs

**VitalSync runs on the owner's own, always-on Linux server, at no running cost.** It is the first
of the stages described in the roadmap: private, reachable only through Tailscale. The server runs
Debian without a desktop and hosts more than VitalSync.

- **As containers** — `aspire deploy` turns the same AppHost that runs the development system into a
  Docker Compose project and starts it. The images are built on the server itself, so no container
  registry is involved.
- **After a restart** — Docker runs as a system service and starts with the server, and every
  long-running container restarts on its own once Docker is running. Nobody has to sign in, so the
  system comes back on its own.
- **Updates** — the server installs updates on its own every night, Docker and PowerShell among
  them, after the nightly backup, and restarts when an update needs it. Docker keeps the containers
  running while it is updated itself.
- **Two disks** — the server has a system SSD and a data SSD. Docker keeps its volumes on the data
  SSD, while the backups lie on the system SSD, so a failed SSD leaves either the data or its backup.
  Docker starts only once the data SSD is mounted: without it, Docker stays stopped rather than
  starting on empty volumes, while the server itself still starts and stays reachable. Images and
  container layers stay on the system SSD; they can be built or downloaded again.
- **No firewall openings** — the server's firewall admits SSH and what arrives through Tailscale.
  Every port Docker publishes is bound to the loopback address, the hosted system's and, while a
  build runs, those of the tests' containers as well, so none of them needs a rule of its own.
- **Not tied to the server** — moving the system to another server means deploying it there and
  restoring the newest backup. Nothing in the repository names the server.

## How a change reaches it

**Every push to `main` is built, tested and, when it changes more than Markdown, deployed on the
server itself.** A GitHub Actions runner is installed there as a system service under the owner's
account. GitHub announces the run, the runner fetches the jobs and runs them locally, the build and
tests in bash and the deployment in PowerShell 7. The runner only connects out to GitHub, so this
opens nothing on the server.

- **What triggers it** — every push to `main` is built and tested, but deployed only when at least
  one file that is not Markdown differs from the commit of the last successful deployment. A push
  that changes only `*.md` files, wherever they are, is therefore tested and then stops: the
  Markdown is checked too, for comments in prose and code examples. Comparing with the last
  successful deployment rather than the previous push means that a change is never skipped, and
  that a push after a failed deployment deploys again. When there is no successful deployment to
  compare with, the change is deployed. The pipeline can also be started by hand, on `main` only,
  and then always deploys: for the first deployment on a server, or to deploy again after the
  server was rebuilt.
- **Tests first, on the server** — the same Release build and tests as for a pull request, run by
  the runner on the server. They start containers of their own, so the pipeline starts only
  containers it can tell from the hosted system's and removes only those; it never prints anything
  of the hosted system and never touches a volume. Containers that Testcontainers starts remove
  themselves, so the pipeline leaves them alone as well, and with them those of another
  repository's run on the same server. The system is deployed only once all tests have
  passed; otherwise the running system stays as it is.
- **The deployment** — creates any volume a change has added, runs `aspire deploy` without asking
  anything, and then checks each hosted project's health endpoint from inside the container network.
  Once all of them answer, it removes every image no container uses, since each deployment builds
  new ones; images that the tests need again are simply downloaded again by the next run. Volumes
  are never touched.
- **One at a time** — a run is never cancelled midway. Pushes that arrive meanwhile wait, and of
  those only the newest is built, tested and deployed.
- **From one checkout** — the Compose project's name and the kept parameters follow the path of the
  AppHost, as described in [Technologies](./technologies.md#net-aspire). The system is therefore
  deployed only from the runner's checkout, never from a development checkout. That path contains
  the repository's name but not its owner, so the repository can move to another account but is
  never renamed.
- **Only while the server runs** — while the server is off, nothing is built or deployed: the run
  waits for the runner, just as the system itself is offline.
- **Pull requests** — are built and tested on GitHub's own machines and never reach the server, so
  no code from outside the repository runs there. They are never deployed.
- **Only `main` on the server** — a hook on the server's runner starts a job only for a push to
  `main` or a run started by hand on `main`. On any other branch, however it was started, the hook
  ends the job before its first step, even the steps a workflow marks to run always, so no
  unreviewed code runs on the computer that hosts the system. The
  hook lives on the server, outside the repository, because a condition in a workflow lives in the
  very file a branch can change. `build.yml` can still be started by hand on its own, on any
  branch: it then runs on GitHub's own machines, which is the one way to build while the server is
  off.
- **A second runner** — Thessera's builds of `main` and its releases run on a runner of their own
  on the same server. The two repositories' runs are not serialised: they share Docker, the CPU and
  the memory, and each leaves the other's containers alone. Their test containers publish their
  ports on the loopback address too, so the home network reaches nothing while a build runs.
- **No shared build processes** — MSBuild and the C# compiler otherwise leave processes running
  that the next build of the same user takes over, and a runner ends what its own job started once
  that job is over. So that no run loses a process to the other runner's clean-up, `build.yml` and
  `deploy.yml` switch off this reuse, at the price of somewhat slower builds.

## What runs

- **The application** — the four services, the BFF and the web frontend. Each restarts unless it
  was stopped deliberately.
- **The migration workers** — one per bounded context. Each runs once per deployment, creates its
  context's two databases if they are missing, brings them to the current schema, and exits.
  People's worker also provisions the broker's topology and reaches OpenBao with a role of its own.
- **The infrastructure** — PostgreSQL, RabbitMQ and OpenBao, which holds the master key of the key
  store. RabbitMQ reports itself healthy once its ports accept connections, and every container
  that uses the broker starts only then when the system is deployed. After a restart of the
  server Docker starts every container at once, without that order: a service that finds the
  broker not yet ready may stop and is restarted until it does.
- **The tools** — pgAdmin and the Aspire dashboard, each as a container of its own.

Inside the container network the hosted projects speak plain HTTP. Each listens on an application
port and on a separate management port for its health endpoints. The management port is never
published, so the health endpoints answer only inside that network.

A service the BFF calls over gRPC accepts only HTTP/2 on its application port. Without TLS a client
and a server cannot agree on HTTP/2 during the connection, so a port that offered both versions
would fall back to HTTP/1.1, which gRPC cannot use; the client therefore speaks HTTP/2 from the first
byte. The management port stays on HTTP/1.1, so Docker and anyone checking by hand reach the health
endpoints with an ordinary request. Both ports are set as named Kestrel endpoints in the service's
environment. The list of plain ports that Aspire and the .NET container image otherwise pass to
every project is set empty for such a service, because Kestrel would otherwise warn at each start
that its endpoints override those ports. People's service is the first of them. Because plain HTTP is
allowed in the container network, the BFF addresses such a service over `http` there, and over
`https` during development.

### OpenBao

**OpenBao keeps the master key of the key store, and the key never leaves it.** It is set up once
per server, before the first deployment, and from then on starts with the rest of the system.

- **Unseals itself** — OpenBao starts sealed and opens its storage with a seal key that lies on a
  volume of its own. It therefore comes back after a restart without the owner.
- **Only TLS** — it speaks TLS 1.3 only, with a certificate from a CA of the system's own. The
  certificate is valid for a year and renewed by hand; the CA's private key is kept only in the
  password manager.
- **A role for each client** — People's service, its migration worker and the backup each have an
  AppRole of their own, allowed only what they need and only from their own addresses. None of
  them may rotate or change the master key.
- **No standing administrator** — the root token handed out at initialization is revoked once
  OpenBao is set up. Whoever administers OpenBao later generates a new one for that task and revokes
  it again. That takes two secrets together: the recovery key and the credentials of an AppRole
  `vitalsync-admin`, which may do nothing but start that generation, only from inside OpenBao's
  container. OpenBao no longer generates a root token from the recovery key alone.
- **Audited** — every request and its answer is written twice: to a file on its audit volume,
  rotated daily and kept for 30 days, and to the container's log, which Docker caps in size. Secret
  values appear in both only as hashes.
- **Rotated in place** — rotating the master key adds a version to it in OpenBao; the personal data
  is never touched. The stored keys stay wrapped under the version they were wrapped with, which
  keeps unwrapping them, until VitalSync re-wraps them under the newest one.

### Data

The data lives on nine Docker volumes with fixed names, which survive tearing the Compose project
down and do not depend on the name `aspire deploy` gives the project:

- **`vitalsync-postgres-data`** — every database of every bounded context.
- **`vitalsync-messaging-data`** — the broker's queues.
- **`vitalsync-pgadmin-data`** — pgAdmin's settings and its server registration.
- **`vitalsync-web-keys`** — the web frontend's Data Protection keys, so browser sessions survive a
  restart of its container.
- **`vitalsync-openbao-data`** — OpenBao's storage, which holds the master key of the key store.
- **`vitalsync-openbao-seal`** — the seal key with which OpenBao opens that storage.
- **`vitalsync-openbao-tls`** — OpenBao's certificate and its private key.
- **`vitalsync-openbao-ca`** — only the certificate of the CA that issued it, which People's service
  and its migration worker trust.
- **`vitalsync-openbao-audit`** — OpenBao's audit log.

### Secrets

The hosted system has passwords of its own, separate from those of the development run. They are
chosen when deploying for the first time. `aspire deploy` keeps them on the server, readable only
by the owner's account, because every redeployment needs them, and the owner keeps them in
a password manager as well. They are never committed and never copied into a backup.

People's secret for the [pseudonyms of authenticated identities](./domains/people.md#authenticated-identity)
is one of them. Losing it loses every person's sign-in, so it is kept as carefully as OpenBao's
seal key. It is at least 32 random bytes, written in Base64, and used for nothing else. Each secret
has a version number; replacing it adds a secret under the next version, which becomes current, and
keeps the old one until the transition ends.

The credentials of People's two OpenBao roles, the role id and the secret id of its service and of
its migration worker, are four more. The master key
of the key store is not among the parameters: it is created inside OpenBao and never handed out, so
no parameter, backup or password manager holds it.

OpenBao's own secrets are kept only in the password manager, never on the server outside OpenBao's
volumes: its seal key, the recovery key it hands out at initialization, the private key of its CA
and the credentials of the AppRole `vitalsync-admin`. The seal key is the most precious of them.
Together with a snapshot of OpenBao it is the master key, and without it no snapshot can be opened,
so losing it together with OpenBao's storage makes every encrypted personal field unreadable for
good. The credentials of the backup's AppRole are the one exception: the scheduled backup needs
them, so they lie in a file on the server, readable only by the owner's account, and in
the password manager.

## How the owner reaches it

**Every published port is bound to the server's loopback address, and Tailscale is the only way
in from another device.** The server and the owner's devices form a private Tailscale network.
Tailscale Serve terminates HTTPS on the server with a certificate for its name in that network and
forwards each address to a loopback port.

- **Nothing is public** — no port is opened on the home router, and Tailscale Funnel, which would
  publish an address to the internet, is not used.
- **At home as well** — a device in the home network that is not part of the Tailscale network
  cannot reach the system. On the server itself the loopback ports work directly.
- **A stable address** — the address is the server's name in the Tailscale network, which does not
  change between restarts.
- **A public name** — the certificate makes the server's full name in the Tailscale network
  visible in the public Certificate Transparency logs, so that name is chosen with that in mind,
  before the first certificate is issued.

The application has the default HTTPS port; the dashboard, pgAdmin and the RabbitMQ management
interface each have a port of their own. The addresses are listed in the
[operations guide](../tools/hosting/access.md#addresses).

## How the owner manages it

**The owner manages the server over SSH from a management computer, which is also the development
computer.**

- **Two ways in** — SSH answers in the home network and through Tailscale, so the server can be
  managed from anywhere the tailnet reaches. SSH is not published on the home router either.
- **A key per computer** — every management computer signs in with an SSH key of its own, registered
  on the server. Retiring a computer removes its key and leaves every other one untouched.
- **Keys only** — SSH accepts no password and no sign-in as 
oot, so a guessed or leaked password
  does not open the server. The password of the owner's account signs in only at the server's
  console, which stays the way in if every key is lost.
- **Replaceable** — the server depends on no particular management computer, and the management
  computer holds nothing the hosted system needs: the parameters are kept on the server and in the
  password manager, the code on GitHub. Setting one up and retiring one are described in the
  [operations guide](../tools/hosting/management-computer.md).
- **No deployments from it** — the system is still deployed only through the pipeline, on the
  server's runner. The management computer's checkout is for development.

## Who can reach what

**The more a surface can do, the smaller the circle that can reach it.** This rule holds in every
stage; how each surface is reached in the later stages is described in the
[roadmap](./hosting-roadmap.md#who-can-reach-what-in-each-stage).

- **The application** — the Blazor frontend is the only part of VitalSync that is ever meant to be
  public. Today it is private: the Tailscale network is its access control, so it has no login.
- **Administration** — pgAdmin and the RabbitMQ management interface can change and delete data.
  They are reachable only through Tailscale and each asks for a login of its own on top.
- **Monitoring** — the dashboard only reads. It is reachable through Tailscale and asks for its
  login token.
- **OpenBao** — it publishes no port and sits on an internal network of its own, which only
  People's service shares with it. It is administered only from a shell inside its container, and
  only with a token that is revoked again afterwards.
- **Health endpoints** — the health, liveness and dead-letter endpoints stay on the internal
  management port.

## Backups

**The databases are backed up as dumps, outside Docker, and every backup is proven restorable
before it counts.**

- **What** — one dump per database, the server's roles, and a manifest listing every database and
  its table counts. Each dump is read back once before it is kept, and an interrupted run never
  leaves something that looks like a backup.
- **Uncompressed** — the dumps are not compressed, because a compressed dump differs from the
  previous night's far beyond the rows that changed, and the offsite copy could hardly deduplicate
  them. The dumps on the system SSD are several times larger in return.
- **Where** — in a folder outside the Docker volumes, on the server's system SSD while the volumes
  lie on its data SSD, so losing a volume or the data SSD does not lose its backups.
- **How long** — a backup is removed once it is older than 30 days, regardless of how many backups
  exist. Personal data that was [erased](./patterns.md#erasing-personal-data) therefore survives in
  a backup for at most 30 days, in the offsite copy as well.
- **Offsite** — every night the server uploads the newest data backup with restic to Backblaze B2.
  restic compresses and deduplicates the dumps itself and keeps each backup for 23 days. B2 keeps
  what restic deletes as a hidden version for another 7 days, and the two together are the same 30
  days as on the server, so neither may be lengthened without shortening the other. The backups of
  the key store and of OpenBao go to repositories of their own, where restic keeps them for 7 days.
  The offsite copy is part of the server's own setup, not of this repository.
- **Dead letters** — a message that keeps failing is kept as a dead letter in its service's
  database, with its full payload. Thessera removes a dead letter once it is 30 days old, so
  personal data in it lives no longer than in a backup. The dead-letter endpoint reports it until
  then; one nobody looks at in time is gone without having been handled. The retention stays at
  Thessera's default and would change only through `CustomizeWolverine`.
- **Checking** — a backup can be restored into a throwaway PostgreSQL container and compared with
  its manifest and its roles, without touching the running system.
- **Restoring** — a restore into the running system stops every service that uses the databases,
  creates the roles the server does not have yet, recreates each database from the backup, checks
  it against the manifest and starts the services again. Roles that already exist are left as they
  are, so a restore never replaces a password the running system uses.
- **Erasures after a restore** — a restore must not bring back personal data that was
  [erased](./patterns.md#erasing-personal-data) after the backup was taken. Personal data that is
  encrypted stays unreadable, because its key is gone and the key store is never restored with the
  data. Plaintext comes back with its database, so a restore always replaces every database of every
  context together, never a single one. At its next start People removes every restored person
  that was erased since, and publishes the removal again, so every context erases its restored data
  again. No context keeps a list of erasures of its own.
- **The key store** — `vitalsync-keys` is backed up on its own, right after the data, into a
  folder of its own that never lies in or around the folder of the data backups. A backup of it is
  removed once it is older than 7 days, because a lost key store is noticed at once and only its
  newest backup is ever needed. It is not restored with the data, because the keys of erased
  persons would come back with it. It is restored only when it is lost itself, so a restore of it
  refuses to replace a key store that still holds anything; the erasures since its newest backup
  are then lost with it. Its master key stays in OpenBao, so a backup of the key store can be read
  only together with one of OpenBao. Before People is deployed for the first time there is no key
  store yet, and only the data is backed up.
- **OpenBao** — right after the key store, a snapshot of OpenBao's storage is taken into a third
  folder of its own, apart from both others, and removed once it is older than 7 days. The backup
  signs in with an AppRole of its own, which may read only the snapshot and the configuration of
  the master key. While OpenBao runs, no backup is taken without its snapshot. A snapshot is opened
  only with the seal key, which is never kept beside it. A snapshot is checked in a throwaway
  OpenBao, which opens it with the seal key and finds the master key in it, as hardened as it has to
  be. It is restored into the running system only by hand, and only when OpenBao's storage is lost.
- **The broker** — its volume is not backed up. Integration events leave a service through its
  outbox, which lives in that service's database, so the databases are what has to survive. This
  is to be confirmed once real messages flow.
- **Schedule** — a systemd timer on the server runs the backup every night, before the server's
  automatic updates, and a second one rotates OpenBao's audit log right after it. A run the server
  missed while it was off follows when it starts again.

## Monitoring

**The services emit logs, traces and metrics through OpenTelemetry, and the Aspire dashboard
displays them.** When hosted, the dashboard runs as a standalone container at a released version of
the same major and minor version as the AppHost's Aspire packages.

- **Login** — the dashboard asks for a browser token, which it creates anew whenever its container
  starts.
- **Telemetry endpoint** — the endpoint the services send their telemetry to accepts it without a
  key. It is not published and is reachable only inside the container network. The dashboard
  displays a warning about it.
- **History** — the dashboard keeps telemetry in memory only, so a restart clears it. That is enough
  while the owner watches the system live. Telemetry stays self-hosted: logs can carry personal
  health data, so it is never sent to a hosted service, and the dashboard's own usage telemetry is
  switched off.
- **Outages** — the dashboard runs on the server it watches, so it cannot report that the server
  itself is down. There is deliberately no check from outside: it would bring in another provider
  for little gain while the owner is the only user.

## Decisions taken

- **Deployment through `aspire deploy`** — Aspire's Docker Compose deployment is still labelled a
  preview. That is acceptable while the owner is the only user, and `aspire publish` followed by
  `docker compose up` remains a fallback that needs no change to the AppHost.
- **Plain HTTP inside the container network** — HTTPS ends at the entry point in front of the
  system, and the containers talk to each other only inside the container network.
- **Volumes with fixed names** — the reason is described in
  [Technologies](./technologies.md#net-aspire).
- **OpenBao on the same server** — as a container in the same Compose project, it keeps the master
  key out of every dump and backup of the key store, though not from whoever takes over the server
  itself.
- **A seal key on a volume** — OpenBao unseals itself with a static seal key, so the system comes
  back after a restart without the owner. Whoever can read the server's volumes therefore holds
  the master key as well; a snapshot on its own, as in a backup, does not.
- **No swap** — the server runs without swap, so nothing OpenBao holds in memory is written to
  disk. OpenBao no longer locks its memory itself.
- **No container registry** — the images are built where they run.
- **A runner on the server itself** — GitHub's own machines could only deploy if the server were
  reachable from the internet. A runner on the server deploys without that, and it is free. It
  builds and tests `main` as well, so that one machine builds, tests and deploys a commit. The cost
  is that the tests' containers share Docker and the ports with the hosted system, which the
  pipeline guards against as described above, and that without a running server there is no CI for
  `main`. Only `main` runs on the server, enforced on the server itself, so neither foreign nor
  unreviewed code reaches it.
- **A public repository** — a pull request from a fork could otherwise change a workflow so that it
  runs on the server. Workflows of outside contributors therefore wait for the owner's approval,
  and the `production` environment accepts deployments from `main` only. The pipeline's logs are
  public as well, so it never prints anything of the hosted system: no container logs and no
  parameters.
- **No external uptime check** and **no durable telemetry** yet — see [Monitoring](#monitoring).
  When durable storage becomes necessary, a self-hosted, OpenTelemetry-native stack is the
  candidate, for example the `grafana/otel-lgtm` container.

# Operating the hosted system

How to set up, deploy, reach and maintain the hosted system described in
[Hosting](../../docs/hosting.md). Where hosting goes next is in the
[Hosting roadmap](../../docs/hosting-roadmap.md).

The scripts in this folder run in Windows PowerShell 5.1 and in PowerShell 7, need only Docker, and
find the Compose project that `aspire deploy` created on their own. If there is more than one, pass
`-Project`. Every command below runs from the root of a checkout. `aspire deploy` runs only in the
runner's checkout, as described under [First deployment](#first-deployment).

## Setting up a computer

### Windows and Docker

- **Docker Desktop** is installed and starts when the owner signs in to Windows.
- **The computer does not sleep.**
- **Windows Update active hours** are set, so Windows asks before restarting instead of restarting
  on its own. Automatic sign-in stays off; after a restart the system comes back once the owner
  signs in.
- **No swap**, so nothing OpenBao holds in memory is written to disk. Docker Desktop runs its
  containers in WSL, whose swap is turned off in `%USERPROFILE%\.wslconfig`:

```text
[wsl2]
swap=0
```

  Then stop WSL, start Docker Desktop again and check that the swap line shows `0`:

```powershell
wsl --shutdown
```

```powershell
docker run --rm alpine:3.25 free
```

### Tools

- **The .NET SDK** pinned in `global.json`.
- **The Aspire CLI** at the major and minor Aspire version in `Directory.Packages.props`. A patch
  release of the packages does not require a newer CLI.
- **Git** and a checkout of the repository.
- **PowerShell scripts allowed** for the owner's account. Windows blocks them by default, and both
  the scripts in this folder and every step of the deployment job are PowerShell scripts.

```powershell
Set-ExecutionPolicy -Scope CurrentUser -ExecutionPolicy RemoteSigned
```

### Tailscale

1. Create a Tailscale account, signing in with an existing account of an identity provider. The
   account owns the whole tailnet, so it is one that is kept long-term and protected with a second
   factor.
2. Install Tailscale on the computer from tailscale.com and sign in. Check with `tailscale status`.
3. In the admin console:
   - **Name the computer** under Machines. The name becomes the address, and with the first
     certificate it appears in the public Certificate Transparency logs, so it is chosen before the
     first Serve mapping is created.
   - **Disable key expiry** for the computer, so it does not drop out of the tailnet after a few
     months.
   - **Enable MagicDNS and HTTPS certificates** under DNS.
4. In the Tailscale menu on the computer, under Preferences, turn on **Run unattended**, so the
   computer stays in the tailnet while nobody is signed in.
5. Install Tailscale on every device that is to reach the system and sign in with the same account.

### The pipeline

The pipeline in `.github/workflows/deploy.yml` first builds and tests on GitHub's own machines, then
runs its deployment job on a GitHub Actions runner on this computer. What it does and when is
described in [Hosting](../../docs/hosting.md#how-a-change-reaches-it).

1. In the repository's settings on GitHub, before the runner exists — every step below closes a way
   for someone else's code to reach this computer:
   - **Actions → General** — under the approval for fork pull request workflows, choose
     **Require approval for all external contributors**. A pull request can change a workflow to
     run on this runner, so it must never run without approval.
   - **Actions → General** — allow only actions created by GitHub, and keep the workflow
     permissions at reading the repository contents.
   - **Environments** — create the environment `production`. Under deployment branches choose
     **Selected branches and tags** and add `main`. Create it before the first run; a run that
     names a missing environment creates it without that restriction.
2. Under **Actions → Runners → New self-hosted runner**, choose Windows x64 and follow the download
   steps shown there into `C:\actions-runner`. Run them in a PowerShell window in which `dotnet`,
   `aspire`, `docker` and `git` are found, because the runner keeps that window's `PATH`.
3. Configure the runner with the token shown on that page, then answer its questions:

```powershell
.\config.cmd --url https://github.com/gaweCodes/VitalSync --token <token>
```

   - **Additional labels** — `vitalsync`. The pipeline runs only on a runner with this label.
   - **Work folder** — keep `_work`. The runner checks the repository out into
     `C:\actions-runner\_work\VitalSync\VitalSync`, and the deployment depends on that path.
   - **Run as service** — yes, under the owner's Windows account and its password, not the proposed
     `NETWORK SERVICE`. Docker Desktop and the kept parameters belong to that account.
4. Check that the runner appears as **Idle** under **Actions → Runners**, and that its service runs:

```powershell
Get-Service actions.runner.*
```

## First deployment

The first deployment on a computer runs by hand, because it asks for the parameters; every later one
runs in the pipeline. It runs in the runner's checkout, since the Compose project's name and the
kept parameters depend on the checkout's path.

1. Clone the repository into the runner's checkout. The runner reuses this clone for its jobs. If
   the runner has already run a job, the folder exists and only the `Set-Location` is needed.

```powershell
git clone https://github.com/gaweCodes/VitalSync.git C:\actions-runner\_work\VitalSync\VitalSync
```

```powershell
Set-Location C:\actions-runner\_work\VitalSync\VitalSync
```

2. Create the volumes. The script creates the missing ones and leaves existing ones alone, so it is
   safe to run before every deployment.

```powershell
.\tools\hosting\New-VitalSyncVolumes.ps1
```

3. Set up OpenBao, once per computer, as described under [Setting up OpenBao](#setting-up-openbao).
4. Deploy. On the first run `aspire deploy` asks for the parameters of the hosted system and keeps
   them for every later run.

```powershell
aspire deploy
```

The parameters:

- **`hosted-postgres-password`** — the password of the PostgreSQL user `postgres`.
- **`hosted-messaging-password`** — the password of the RabbitMQ user `guest`.
- **`pgadmin-email`** and **`pgadmin-password`** — the login of pgAdmin.
- **`people-service-openbao-role-id`** and **`people-service-openbao-secret-id`** — the credentials
  of People's OpenBao role `people-service`, as [Setting up OpenBao](#setting-up-openbao) shows
  them.
- **`people-migration-service-openbao-role-id`** and **`people-migration-service-openbao-secret-id`**
  — the credentials of the role `people-migration-service` of People's migration worker, from the
  same place.
- **`people-pseudonym-secret-version`** and **`people-pseudonym-secret-1`** — People's secret for
  the pseudonyms of signed-in identities and its version: `1`, and 32 random bytes in Base64, used
  for nothing else. Losing the secret loses every person's sign-in.

The random values come from this command, run once for each of them:

```powershell
$bytes = New-Object byte[] 32; [Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($bytes); [Convert]::ToBase64String($bytes)
```

Keep all of them in a password manager as well. `aspire deploy` stores them in plain text in
`src/Aspire/VitalSync.AppHost/aspire-output/.env.Production`, which Git ignores, and below
`%USERPROFILE%\.aspire\deployments\`.

5. Check that the containers run. The four migration workers have exited, which is expected; every
   other container is `Up`. `messaging` and `openbao` have a health check and show `healthy`; the
   containers that use them start only once they are.

```powershell
docker ps --format "table {{.Names}}\t{{.Status}}"
```

6. Check the health endpoints from inside the container network, since the management port is not
   published. The network is the one ending in `_aspire`.

```powershell
docker network ls --filter name=aspire-vitalsync
```

```powershell
foreach ($service in 'web-frontend', 'backend-for-frontend', 'people-service', 'nutrition-service', 'fitness-service', 'health-analytics-service') { docker run --rm --network <network> curlimages/curl:8.17.0 -sS "http://${service}:8081/health" }
```

Each answers `Healthy`.

7. Start the pipeline once by hand and check that all of its jobs pass: `ci` and `changes` on
   GitHub's machines, then `deploy` on this computer. From then on every push to `main` that changes
   more than Markdown deploys on its own.

```powershell
gh workflow run deploy.yml --ref main
```

## Setting up OpenBao

OpenBao keeps the master key of the key store, as described in
[Hosting](../../docs/hosting.md#openbao). It is set up once per computer, after the volumes are
created and before the first deployment, in a Compose project of its own,
`vitalsync-openbao-setup`, that is removed again afterwards. Its secrets appear on the screen once
each; put every one into the password manager as it appears, and nowhere else. Everything runs in
the runner's checkout, in one PowerShell window. When the system moves to another computer, OpenBao
is not set up anew but carried over, as described under
[Moving to another computer](#moving-to-another-computer).

1. **The seal key** — 32 random bytes on `vitalsync-openbao-seal`, readable only by the image's user
   `openbao`. The command stops if the volume holds a seal key already. It prints the new key in
   Base64: keep it as OpenBao's seal key.

```powershell
docker run --rm -v vitalsync-openbao-seal:/seal alpine:3.25 sh -c 'test ! -e /seal/seal-1.key || { echo The seal key exists already. >&2; exit 1; }; head -c 32 /dev/urandom > /seal/seal-1.key && chown 100:1000 /seal/seal-1.key && chmod 0400 /seal/seal-1.key && base64 -w 0 /seal/seal-1.key'
```

2. **The CA** — its certificate goes onto `vitalsync-openbao-ca` and is valid for ten years. Its
   private key never touches a volume: the command prints it in Base64; keep it as OpenBao's CA key.
   The command stops if the volume holds a CA already.

```powershell
docker run --rm -v vitalsync-openbao-ca:/ca alpine:3.25 sh -c 'test ! -e /ca/ca.crt || { echo The CA exists already. >&2; exit 1; }; apk add -q --no-cache openssl && cd /tmp && openssl genpkey -algorithm EC -pkeyopt ec_paramgen_curve:P-256 -out ca.key && openssl req -x509 -new -key ca.key -subj /CN=VitalSync-OpenBao-CA -days 3650 -addext keyUsage=critical,keyCertSign,cRLSign -out /ca/ca.crt && chmod 0444 /ca/ca.crt && base64 -w 0 ca.key && echo'
```

3. **OpenBao's certificate** — issued by the CA onto `vitalsync-openbao-tls`, for the names
   `openbao` and `127.0.0.1`, and valid for a year. Copy the CA key from the password manager; the
   command reads it from the clipboard without showing it. Clear the clipboard afterwards.

```powershell
Get-Clipboard | docker run --rm -i -v vitalsync-openbao-ca:/ca:ro -v vitalsync-openbao-tls:/tls alpine:3.25 sh -c 'apk add -q --no-cache openssl && cd /tmp && tr -d ''\r\n'' | base64 -d > ca.key && openssl genpkey -algorithm EC -pkeyopt ec_paramgen_curve:P-256 -out openbao.key && openssl req -new -key openbao.key -subj /CN=openbao -addext subjectAltName=DNS:openbao,IP:127.0.0.1 -addext extendedKeyUsage=serverAuth -out openbao.csr && openssl x509 -req -in openbao.csr -CA /ca/ca.crt -CAkey ca.key -copy_extensions copyall -days 365 -out openbao.crt && install -o 100 -g 1000 -m 0400 openbao.key /tls/openbao.key.new && install -o 100 -g 1000 -m 0444 openbao.crt /tls/openbao.crt.new && mv -f /tls/openbao.key.new /tls/openbao.key && mv -f /tls/openbao.crt.new /tls/openbao.crt && openssl x509 -in /tls/openbao.crt -noout -enddate'
```

```powershell
Set-Clipboard -Value $null
```

4. **OpenBao on its own** — publish the Compose project into a temporary folder and start only
   OpenBao from it. The published `.env` leaves the image of every service empty, and Compose
   refuses such a file even to start a single service, so the empty images get a placeholder that is
   never pulled.

```powershell
$out = Join-Path $env:TEMP 'vitalsync-openbao-setup'
```

```powershell
aspire publish --apphost src\Aspire\VitalSync.AppHost --output-path $out --non-interactive
```

```powershell
(Get-Content "$out\.env") -replace '_IMAGE=$', '_IMAGE=unused' | Set-Content "$out\.env"
```

```powershell
docker compose -p vitalsync-openbao-setup -f "$out\docker-compose.yaml" up -d openbao
```

5. **Initialize** — OpenBao prints a recovery key and an initial root token. Keep the recovery key.
   The root token is needed only until the end of the setup, when it is revoked. OpenBao then
   unseals itself; `bao status` shows `Initialized true` and `Sealed false`.

```powershell
docker compose -p vitalsync-openbao-setup exec openbao bao operator init -recovery-shares=1 -recovery-threshold=1
```

```powershell
docker compose -p vitalsync-openbao-setup exec openbao bao status
```

6. **Configure** — open a shell in the container and sign in with the root token, which
   `bao login` asks for. The commands from here to the end of this step run in that shell.

```powershell
docker compose -p vitalsync-openbao-setup exec openbao sh
```

```sh
bao login
```

   The master key `vitalsync-people`. `bao read` shows it with `derived` true, and `exportable`,
   `allow_plaintext_backup` and `deletion_allowed` false.

```sh
bao secrets enable transit
bao write -f transit/keys/vitalsync-people type=aes256-gcm96 derived=true
bao read transit/keys/vitalsync-people
```

   A policy for each role, allowing only what the role needs:

```sh
bao policy write people-service - <<'EOF'
path "transit/datakey/plaintext/vitalsync-people" { capabilities = ["update"] }
path "transit/decrypt/vitalsync-people" { capabilities = ["update"] }
path "transit/rewrap/vitalsync-people" { capabilities = ["update"] }
path "transit/keys/vitalsync-people" { capabilities = ["read"] }
EOF
```

```sh
bao policy write people-migration-service - <<'EOF'
path "transit/decrypt/vitalsync-people" { capabilities = ["update"] }
path "transit/keys/vitalsync-people" { capabilities = ["read"] }
EOF
```

```sh
bao policy write vitalsync-backup - <<'EOF'
path "sys/storage/raft/snapshot" { capabilities = ["read"] }
path "transit/keys/vitalsync-people" { capabilities = ["read"] }
EOF
```

```sh
bao policy write vitalsync-admin - <<'EOF'
path "sys/generate-root-token/*" { capabilities = ["create", "read", "update", "delete"] }
EOF
```

   The roles, each bound to the addresses it signs in from: People's service and its migration
   worker from OpenBao's network, the backup and the administrator from inside OpenBao's container.

```sh
bao auth enable approle
bao write auth/approle/role/people-service token_policies=people-service token_ttl=1h token_max_ttl=4h secret_id_bound_cidrs=10.48.0.0/28 token_bound_cidrs=10.48.0.0/28
bao write auth/approle/role/people-migration-service token_policies=people-migration-service token_ttl=1h token_max_ttl=4h secret_id_bound_cidrs=10.48.0.0/28 token_bound_cidrs=10.48.0.0/28
bao write auth/approle/role/vitalsync-backup token_policies=vitalsync-backup token_ttl=1h token_max_ttl=4h secret_id_bound_cidrs=127.0.0.1/32 token_bound_cidrs=127.0.0.1/32
bao write auth/approle/role/vitalsync-admin token_policies=vitalsync-admin token_ttl=15m token_max_ttl=15m secret_id_bound_cidrs=127.0.0.1/32 token_bound_cidrs=127.0.0.1/32
```

   The credentials of each role. Keep every role id and secret id. Those of `people-service` and
   `people-migration-service` are the parameters `people-service-openbao-role-id`,
   `people-service-openbao-secret-id`, `people-migration-service-openbao-role-id` and
   `people-migration-service-openbao-secret-id` of the first deployment.
   Each run issues a further secret id, so run it once.

```sh
for role in people-service people-migration-service vitalsync-backup vitalsync-admin; do echo "$role"; echo "  role id:   $(bao read -field=role_id auth/approle/role/$role/role-id)"; echo "  secret id: $(bao write -f -field=secret_id auth/approle/role/$role/secret-id)"; done
```

   Check that both audit devices are on: `bao audit list` shows `audit-file/` and `audit-stdout/`.
   Then revoke the root token and leave the shell.

```sh
bao audit list
```

```sh
bao token revoke -self
```

```sh
exit
```

7. **The backup's login** — a file with the credentials of `vitalsync-backup`, which the scheduled
   backup reads and only the owner's Windows account may read. To replace it, delete it with the
   command below, which first gives the file back its usual permissions, and create it again.

```powershell
New-Item -ItemType Directory -Force "$env:USERPROFILE\.vitalsync" | Out-Null
```

```powershell
Set-Content "$env:USERPROFILE\.vitalsync\openbao-backup.json" '{"roleId": "<role id>", "secretId": "<secret id>"}'
```

```powershell
icacls "$env:USERPROFILE\.vitalsync\openbao-backup.json" /inheritance:r /grant:r "${env:USERDOMAIN}\${env:USERNAME}:R"
```

```powershell
icacls "$env:USERPROFILE\.vitalsync\openbao-backup.json" /reset; Remove-Item "$env:USERPROFILE\.vitalsync\openbao-backup.json"
```

8. **Removing the setup project** — it uses the same network addresses as the system, so it has to
   be gone before the deployment. The volumes stay.

```powershell
docker compose -p vitalsync-openbao-setup down
```

```powershell
Remove-Item -Recurse -Force $out
```

## Administering OpenBao

Nobody holds a standing token for OpenBao. Every change after the setup needs a root token, which
is generated for the task and revoked right after it. That takes the credentials of
`vitalsync-admin` and the recovery key, both from the password manager. `<project>` is the Compose
project, as `docker compose ls` shows it.

### Getting a root token

1. Open a shell in OpenBao's container. Everything up to the end of the task runs in it.

```powershell
docker compose -p <project> exec openbao sh
```

2. Sign in as `vitalsync-admin`. `read` takes its secret id without showing it, and `<role id>` is
   its role id. The sign-in lasts 15 minutes.

```sh
read -rs SECRET_ID
```

```sh
echo "$SECRET_ID" | bao write -field=token auth/approle/login role_id=<role id> secret_id=- | bao login -no-print -
```

```sh
unset SECRET_ID
```

3. Start the generation. It shows a nonce and a one-time password, `OTP`.

```sh
bao operator generate-root -init
```

4. Hand over the recovery key, which it asks for. It shows the encoded token.

```sh
bao operator generate-root -nonce=<nonce>
```

5. Decode the token with the one-time password. That happens only in the shell, and the result is
   the root token.

```sh
bao operator generate-root -decode=<encoded token> -otp=<otp>
```

6. Revoke the token of `vitalsync-admin`, then sign in with the root token, which `bao login` asks
   for.

```sh
bao token revoke -self
```

```sh
bao login
```

After the task, always revoke the root token and leave the shell:

```sh
bao token revoke -self
```

```sh
exit
```

A generation that was started but not finished blocks the next one. Signed in as
`vitalsync-admin`, `bao operator generate-root -cancel` ends it.

### Rotating the master key

With a root token, rotate the key and read it back:

```sh
bao write -f transit/keys/vitalsync-people/rotate
```

```sh
bao read transit/keys/vitalsync-people
```

`latest_version` has gone up by one, and People wraps every new key under it from now on.
`min_decryption_version` stays as it is and is never raised: VitalSync does not re-wrap the stored
keys yet, so they keep needing the version they were wrapped with.

Right after revoking the root token, take a [backup](#backup). A snapshot from before the rotation
lacks the new version, so restoring it would leave every key wrapped since unreadable.

### Renewing the certificate

OpenBao's certificate is valid for a year and renewed before it runs out. This shows when it does:

```powershell
docker run --rm -v vitalsync-openbao-tls:/tls:ro alpine:3.25 sh -c 'apk add -q --no-cache openssl && openssl x509 -in /tls/openbao.crt -noout -enddate'
```

It is renewed with the command of step 3 under [Setting up OpenBao](#setting-up-openbao), with
OpenBao's CA key in the clipboard, while the system runs. OpenBao picks up the new certificate
within about a minute, without a restart, and no root token is needed. Its clients trust the CA,
not the certificate, so nothing else changes.

## Tailscale Serve

Serve maps the computer's tailnet address to the loopback ports. Its mappings belong to the
computer and survive restarts.

```powershell
tailscale serve --bg --https=443 127.0.0.1:8080
```

```powershell
tailscale serve --bg --https=8443 127.0.0.1:18888
```

```powershell
tailscale serve --bg --https=8444 127.0.0.1:5050
```

```powershell
tailscale serve --bg --https=8445 127.0.0.1:15672
```

`tailscale serve status` lists the mappings with their full addresses,
`tailscale serve --https=<port> off` removes one and `tailscale serve reset` removes all of them.
Only `serve` is used, never `funnel`, which would publish the system to the internet.

## Addresses

`<machine>.<tailnet>.ts.net` is the computer's name in the tailnet, as `tailscale serve status`
shows it.

- **Application** — `https://<machine>.<tailnet>.ts.net`, forwarded to `127.0.0.1:8080`.
- **Dashboard** — `https://<machine>.<tailnet>.ts.net:8443`, forwarded to `127.0.0.1:18888`.
- **pgAdmin** — `https://<machine>.<tailnet>.ts.net:8444`, forwarded to `127.0.0.1:5050`.
- **RabbitMQ management** — `https://<machine>.<tailnet>.ts.net:8445`, forwarded to
  `127.0.0.1:15672`.

On the computer itself the loopback addresses work directly, over plain HTTP.

### Signing in

- **Dashboard** — it asks for a browser token, which changes whenever its container starts. Find
  the container, then read the login link from its log:

```powershell
docker ps --filter name=dashboard --format "{{.Names}}"
```

```powershell
docker logs <container> 2>&1 | Select-String "login\?t="
```

  The link in the log names the container's own address. Keep only the part from `/login?t=` on and
  put it behind the dashboard's tailnet address, with `https`. Alternatively, paste the token into
  the field on the login page. The sign-in lasts three days.

- **pgAdmin** — sign in with `pgadmin-email` and `pgadmin-password`. After the first deployment,
  register the server once: host `postgres`, port `5432`, user `postgres`, password
  `hosted-postgres-password`. pgAdmin keeps the registration on its volume.
- **RabbitMQ management** — user `guest`, password `hosted-messaging-password`.

## Checking access

After setting up or changing anything around Tailscale:

- **From outside** — on a phone with Wi-Fi off and Tailscale on, all four addresses open. In the
  application, switching between a few pages shows no reconnection notice.
- **From the home network** — on a phone with Tailscale off, `http://<computer's LAN address>:8080`
  does not load, nor do the other ports.
- **After a restart** — once the owner has signed in, every container, every Serve mapping and the
  pgAdmin registration are back without further steps. The dashboard has a new token and an empty
  history.

## Redeploying

Every push to `main` that changes more than Markdown is deployed by the pipeline. The pipeline takes
no backup first; when a change is risky, take one by hand before pushing.

To deploy without a push, start the pipeline by hand, from the **Actions** tab or with:

```powershell
gh workflow run deploy.yml --ref main
```

`aspire deploy` never runs in a development checkout: from another path it would start a second
Compose project next to the first, on the same ports. If the pipeline cannot run, deploy by hand in
the runner's checkout instead, with the runner's service stopped meanwhile.

```powershell
Set-Location C:\actions-runner\_work\VitalSync\VitalSync
```

```powershell
git pull
```

```powershell
.\tools\hosting\New-VitalSyncVolumes.ps1
```

```powershell
aspire deploy
```

Afterwards check that the containers run and the application opens. The dashboard has a new token.

A change that adds a parameter cannot be deployed by the pipeline: it runs `aspire deploy
--non-interactive`, which stops at a parameter it does not know. Deploy that change once by hand as
above; `aspire deploy` asks for the new parameter and keeps it, and the pipeline deploys every later
change again.

## Rebuilding People's read models

When a change to People's projections needs its read models written again, run People's migration
worker once more, with the request to rebuild. People's service keeps running and answering
meanwhile; the read models are swapped in once they are complete.

```powershell
docker compose -p <project> run --rm --no-deps -e People__RebuildReadModels=true people-migration-service
```

The command ends with the worker; exit code `0` means the rebuild is in place. A rebuild that fails
leaves the old read models serving, and can simply be run again.

## Stopping and starting

`docker compose ls` lists the Compose project. A stopped project stays stopped across restarts.

```powershell
docker compose -p <project> stop
```

```powershell
docker compose -p <project> start
```

## Backup

`Backup-VitalSync.ps1` dumps every application database of the running PostgreSQL server except the
key store into a new folder `vitalsync-<timestamp>` below `-Destination`: one custom-format dump per
database, the server's roles in `globals.sql`, and a `manifest.json` that lists the databases and
their table counts. Each dump is read back once before it is kept. The folder only receives its final
name once everything is complete, so an interrupted run never looks like a backup. After a successful
run, every backup older than 30 days is removed, however few backups there are, so personal data
erased from the running system survives in a backup for at most 30 days. The age is taken from the
timestamp in the folder name. The script is meant to run once a day.

Right after the data, the key store `vitalsync-keys` is backed up the same way into a folder
`vitalsync-keys-<timestamp>` below `-KeyDestination`, and those backups are removed after 7 days.
`-KeyDestination` is required and must neither be the folder of `-Destination` nor lie in or around
it, so the key store can never be restored together with the data. As long as the server has no key
store yet, before People is deployed for the first time, the script backs up only the data and warns
that the key store is missing.

Right after the key store, a snapshot of OpenBao's storage goes into a folder
`vitalsync-openbao-<timestamp>` below `-OpenBaoDestination`, together with a `manifest.json`, and
those backups are removed after 7 days. The script signs in as `vitalsync-backup` with the file
named by `-OpenBaoLogin`, described under [Setting up OpenBao](#setting-up-openbao), and hands the
secret id to OpenBao only through its input, never on a command line. `-OpenBaoDestination` and
`-OpenBaoLogin` come together, and while OpenBao runs the script takes no backup without them. The
three destinations each lie apart from the others. A snapshot is opened only with the seal key,
which is never kept beside it.

```powershell
.\tools\hosting\Backup-VitalSync.ps1 -Destination "$env:USERPROFILE\Documents\Backups\VitalSync" -KeyDestination "$env:USERPROFILE\Documents\Backups\VitalSync-Keys" -OpenBaoDestination "$env:USERPROFILE\Documents\Backups\VitalSync-OpenBao" -OpenBaoLogin "$env:USERPROFILE\.vitalsync\openbao-backup.json"
```

`Rotate-OpenBaoAuditLog.ps1` moves OpenBao's audit log aside under its timestamp, tells OpenBao to
open a new one and removes rotated logs older than 30 days. It warns when OpenBao has written
nothing since the last rotation. It is meant to run once a day as well. It sends OpenBao the signal
from inside the container: a signal sent with `docker kill` marks the container as stopped by hand,
and Docker then no longer starts it again when the computer restarts.

```powershell
.\tools\hosting\Rotate-OpenBaoAuditLog.ps1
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

```powershell
.\tools\hosting\Restore-VitalSync.ps1 -Destination "$env:USERPROFILE\Documents\Backups\VitalSync"
```

With `-IntoRunningSystem` it replaces the databases of the running system. It asks for
confirmation first, stops every service that uses the databases, creates the missing roles,
recreates each database from the backup, checks it against the manifest and starts the services
again. Everything written since the backup is lost. At its next start People removes every restored
person that was erased since the backup.

```powershell
.\tools\hosting\Restore-VitalSync.ps1 -Destination "$env:USERPROFILE\Documents\Backups\VitalSync" -IntoRunningSystem
```

The key store is restored into the running system only when it is lost: the script stops, before
it stops any service, if `vitalsync-keys` exists and holds any row. There is no switch to override
this. The erasures since the newest backup of the key store are lost with it.

```powershell
.\tools\hosting\Restore-VitalSync.ps1 -KeyDestination "$env:USERPROFILE\Documents\Backups\VitalSync-Keys" -IntoRunningSystem
```

With `-OpenBaoDestination` and `-OpenBaoLogin` it checks the newest snapshot of OpenBao below it, or
the one named with `-OpenBaoBackup`. It starts a throwaway OpenBao with the seal key from
`vitalsync-openbao-seal`, restores the snapshot into it, signs in as `vitalsync-backup` and checks
that the master key is there and as hardened as it has to be. The running system is not touched.
The script never restores OpenBao into the running system.

```powershell
.\tools\hosting\Restore-VitalSync.ps1 -OpenBaoDestination "$env:USERPROFILE\Documents\Backups\VitalSync-OpenBao" -OpenBaoLogin "$env:USERPROFILE\.vitalsync\openbao-backup.json"
```

### Restoring OpenBao

OpenBao is restored by hand, and only when its storage is lost: OpenBao stays unhealthy and
`bao status` shows `Initialized false`. Everything changed in OpenBao since the snapshot is lost,
such as a rotation of the master key. The seal key on `vitalsync-openbao-seal` has to be the one the
snapshot was taken with.

1. If the storage is damaged rather than empty, stop OpenBao, empty its volume and start it again:

```powershell
docker compose -p <project> stop openbao
```

```powershell
docker run --rm -v vitalsync-openbao-data:/data alpine:3.25 find /data -mindepth 1 -delete
```

```powershell
docker compose -p <project> start openbao
```

2. Initialize the empty storage. The recovery key and root token it prints are thrown away with
   the restore and are kept nowhere; the root token is needed only for step 4.

```powershell
docker compose -p <project> exec openbao bao operator init -recovery-shares=1 -recovery-threshold=1
```

3. Copy the snapshot into the container, from the newest backup of OpenBao, and hand it to
   OpenBao's user. On Linux the copy keeps the owner and the mode `0600` of the backup, so OpenBao
   could not read it otherwise:

```powershell
docker compose -p <project> cp <backup>\openbao.snap openbao:/tmp/openbao.snap
```

```powershell
docker compose -p <project> exec -u root openbao chown openbao /tmp/openbao.snap
```

4. Restore it, signed in with the root token of step 2, which `bao login` asks for:

```powershell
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

```powershell
docker compose -p <project> exec -u root openbao rm /tmp/openbao.snap
```

```powershell
docker compose -p <project> restart people-service
```

## Moving to another computer

The system is not tied to one computer. Moving it means preparing the new one, deploying there and
restoring the newest backup into it.

1. Stop the runner's service on the old computer, so that from now on the pipeline runs only on the
   new one.

```powershell
Stop-Service actions.runner.*
```

2. Set up the new computer as described under [Setting up a computer](#setting-up-a-computer),
   signed in to the same tailnet and with a runner of its own.
3. Carry OpenBao over from the newest snapshot of the old computer, instead of setting it up anew,
   so that the master key and every role come along. From now on, the master key is not rotated on
   the old computer. On the new one, in the runner's checkout:
   - Create the volumes with `New-VitalSyncVolumes.ps1`.
   - Put the old seal key back. Copy it from the password manager; the command reads it from the
     clipboard, checks that it is 32 bytes and stops if the volume holds a seal key already. Clear
     the clipboard afterwards with `Set-Clipboard -Value $null`.

```powershell
Get-Clipboard | docker run --rm -i -v vitalsync-openbao-seal:/seal alpine:3.25 sh -c 'test ! -e /seal/seal-1.key || { echo The seal key exists already. >&2; exit 1; }; tr -d ''\r\n'' | base64 -d > /tmp/seal.key && test $(wc -c < /tmp/seal.key) -eq 32 || { echo This is not a seal key. >&2; exit 1; }; install -o 100 -g 1000 -m 0400 /tmp/seal.key /seal/seal-1.key && echo The seal key is back.'
```

   - Create a new CA and certificate, with steps 2 and 3 under
     [Setting up OpenBao](#setting-up-openbao). The new CA key replaces the old one in the password
     manager.
   - Start OpenBao on its own, with step 4 there.
   - Restore the newest backup of OpenBao, copied from the old computer, into it, as under
     [Restoring OpenBao](#restoring-openbao) from step 2 on, with `vitalsync-openbao-setup` as the
     project and without restarting People's service.
   - Create the backup's login with the old credentials of `vitalsync-backup` and remove the setup
     project, with steps 7 and 8 there.
4. Deploy as described under [First deployment](#first-deployment), without setting up OpenBao
   again. New passwords may be chosen, since the old ones are kept only on the old computer.
   People's pseudonym secrets and the credentials of its OpenBao role are the exception: they are
   the old ones from the password manager, or every person's sign-in is lost and People cannot
   reach its master key. The system starts with empty databases.
5. On the old computer, stop every service except PostgreSQL and OpenBao, because the backup reads
   from both. Then take a last backup there and stop the rest of the old system. Nothing written
   afterwards is carried over.

```powershell
docker compose -p <project> stop web-frontend backend-for-frontend people-service nutrition-service fitness-service health-analytics-service
```

```powershell
.\tools\hosting\Backup-VitalSync.ps1 -Destination "$env:USERPROFILE\Documents\Backups\VitalSync" -KeyDestination "$env:USERPROFILE\Documents\Backups\VitalSync-Keys" -OpenBaoDestination "$env:USERPROFILE\Documents\Backups\VitalSync-OpenBao" -OpenBaoLogin "$env:USERPROFILE\.vitalsync\openbao-backup.json"
```

```powershell
docker compose -p <project> stop
```

6. Copy the backups of the data and of the key store to the new computer, check them together with
   `Restore-VitalSync.ps1`, passing `-Destination` and `-KeyDestination`, then restore them with
   `-IntoRunningSystem`. The new system's key store is still empty at this point, so it may be
   replaced.
7. Remove the old computer from the tailnet, give the new one the old name so the addresses stay
   the same, and create the [Serve mappings](#tailscale-serve) again.
8. [Check access](#checking-access) from outside and from the home network.
9. Move the scheduled backup and the rotation of OpenBao's audit log to the new computer.
10. Only then remove the Compose project, the volumes and the backup's login, deleted as under
    [Setting up OpenBao](#setting-up-openbao), on the old computer, and remove its runner with the
    removal command shown under **Actions → Runners**.

Only the databases and OpenBao's storage are carried over. What is left behind is either recreated
or not worth keeping:

- **Data Protection keys** — the web frontend creates new ones, so open browser sessions have to
  reload.
- **Broker** — messages not yet delivered are lost. After a clean stop the queues are normally
  empty.
- **OpenBao's audit log** — the new computer starts a new one. The old one goes with the old
  computer's volumes.
- **pgAdmin** — the server `postgres` is registered again.

## Troubleshooting

- **`aspire deploy` stops because an external volume is missing** — run
  `New-VitalSyncVolumes.ps1`, then deploy again.
- **`openbao` stays unhealthy and People's service does not start** — `bao status` and the log of
  `openbao` show why. `Sealed true` and `failed to unseal core` in the log: the seal key on
  `vitalsync-openbao-seal` is missing or not the one the storage was created with. Remove a wrong
  key with
  `docker run --rm -v vitalsync-openbao-seal:/seal alpine:3.25 rm -f /seal/seal-1.key`, put back
  the one from the password manager with the command under
  [Moving to another computer](#moving-to-another-computer), then
  `docker compose -p <project> restart openbao`; it reads the key only when it starts.
  `Initialized false`: the storage is lost; see
  [Restoring OpenBao](#restoring-openbao). `bao status` fails because the certificate has expired:
  [renew it](#renewing-the-certificate).

```powershell
docker compose -p <project> exec openbao bao status
```

```powershell
docker compose -p <project> logs --tail 50 openbao
```

- **The backup refuses because OpenBao runs** — pass `-OpenBaoDestination` and `-OpenBaoLogin`, as
  under [Backup](#backup).
- **The deployment fails because a network's address range overlaps** — the project
  `vitalsync-openbao-setup` still runs; remove it with
  `docker compose -p vitalsync-openbao-setup down`.
- **Nothing answers after a restart** — Docker starts only once the owner has signed in to Windows.
- **The dashboard rejects the token** — the container has restarted since the token was read; read
  it from the log again.
- **The browser warns that a dashboard address is not secure, or Tailscale answers 400** — the
  address uses `http`. Every tailnet address uses `https`.
- **The dashboard warns that its endpoint is unsecured** — this concerns the telemetry endpoint,
  which accepts telemetry without a key. It is not published and is reachable only inside the
  container network.
- **The deployment job waits for a runner** — the computer is off, nobody is signed in, or the runner's
  service is stopped. `Get-Service actions.runner.*` shows the service; the run starts once it is
  back.
- **A pipeline step fails because running scripts is disabled** — PowerShell scripts are not allowed
  for the owner's account; see [Tools](#tools).
- **The pipeline does not find `dotnet`, `aspire` or `docker`** — the runner keeps the `PATH` from
  when it was configured. Add the missing folder to the `.path` file in `C:\actions-runner`, then
  restart the service.
- **The runner's service does not start after a password change** — the service still has the old
  password. Enter the new one in the service's properties under **Log On**.
- **The deployment fails because a port is already allocated** — a second Compose project runs next
  to the hosted one, usually from `aspire deploy` in another checkout. `docker compose ls` shows it;
  remove it with `docker compose -p <project> down`. The volumes are external and stay.

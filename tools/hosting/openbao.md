# OpenBao

Part of the [operations guide](./README.md), whose conventions apply to every command here.

## Setting up OpenBao

OpenBao keeps the master key of the key store, as described in
[Hosting](../../docs/hosting.md#openbao). It is set up once per server, after the volumes are
created and before the first deployment, in a Compose project of its own,
`vitalsync-openbao-setup`, that is removed again afterwards. Its secrets appear on the screen once
each; put every one into the password manager as it appears, and nowhere else, then clear the
screen with `clear`. Secrets that are pasted are asked for and not shown. Everything runs in the
runner's checkout, in one SSH session. When the system moves to another server, OpenBao is not set
up anew but carried over, as described under [Moving to another server](./moving-to-another-server.md).

1. **The seal key** — 32 random bytes on `vitalsync-openbao-seal`, readable only by the image's user
   `openbao`. The command stops if the volume holds a seal key already. It prints the new key in
   Base64: keep it as OpenBao's seal key.

```bash
docker run --rm -v vitalsync-openbao-seal:/seal alpine:3.25 sh -c 'test ! -e /seal/seal-1.key || { echo The seal key exists already. >&2; exit 1; }; head -c 32 /dev/urandom > /seal/seal-1.key && chown 100:1000 /seal/seal-1.key && chmod 0400 /seal/seal-1.key && base64 -w 0 /seal/seal-1.key'
```

2. **The CA** — its certificate goes onto `vitalsync-openbao-ca` and is valid for ten years. Its
   private key never touches a volume: the command prints it in Base64; keep it as OpenBao's CA key.
   The command stops if the volume holds a CA already.

```bash
docker run --rm -v vitalsync-openbao-ca:/ca alpine:3.25 sh -c 'test ! -e /ca/ca.crt || { echo The CA exists already. >&2; exit 1; }; apk add -q --no-cache openssl && cd /tmp && openssl genpkey -algorithm EC -pkeyopt ec_paramgen_curve:P-256 -out ca.key && openssl req -x509 -new -key ca.key -subj /CN=VitalSync-OpenBao-CA -days 3650 -addext keyUsage=critical,keyCertSign,cRLSign -out /ca/ca.crt && chmod 0444 /ca/ca.crt && base64 -w 0 ca.key && echo'
```

3. **OpenBao's certificate** — issued by the CA onto `vitalsync-openbao-tls`, for the names
   `openbao` and `127.0.0.1`, and valid for a year. The command asks for the CA key from the
   password manager.

```bash
read -rsp 'CA key: ' key; echo; printf '%s' "$key" | docker run --rm -i -v vitalsync-openbao-ca:/ca:ro -v vitalsync-openbao-tls:/tls alpine:3.25 sh -c 'apk add -q --no-cache openssl && cd /tmp && base64 -d > ca.key && openssl genpkey -algorithm EC -pkeyopt ec_paramgen_curve:P-256 -out openbao.key && openssl req -new -key openbao.key -subj /CN=openbao -addext subjectAltName=DNS:openbao,IP:127.0.0.1 -addext extendedKeyUsage=serverAuth -out openbao.csr && openssl x509 -req -in openbao.csr -CA /ca/ca.crt -CAkey ca.key -copy_extensions copyall -days 365 -out openbao.crt && install -o 100 -g 1000 -m 0400 openbao.key /tls/openbao.key.new && install -o 100 -g 1000 -m 0444 openbao.crt /tls/openbao.crt.new && mv -f /tls/openbao.key.new /tls/openbao.key && mv -f /tls/openbao.crt.new /tls/openbao.crt && openssl x509 -in /tls/openbao.crt -noout -enddate'; unset key
```

4. **OpenBao on its own** — publish the Compose project into a temporary folder and start only
   OpenBao from it. The published `.env` leaves the image of every service empty, and Compose
   refuses such a file even to start a single service, so the empty images get a placeholder that is
   never pulled.

```bash
out="$(mktemp -d)"
```

```bash
aspire publish --apphost src/Aspire/VitalSync.AppHost --output-path "$out" --non-interactive
```

```bash
sed -i 's/_IMAGE=$/_IMAGE=unused/' "$out/.env"
```

```bash
docker compose -p vitalsync-openbao-setup -f "$out/docker-compose.yaml" up -d openbao
```

5. **Initialize** — OpenBao prints a recovery key and an initial root token. Keep the recovery key.
   The root token is needed only until the end of the setup, when it is revoked. OpenBao then
   unseals itself; `bao status` shows `Initialized true` and `Sealed false`.

```bash
docker compose -p vitalsync-openbao-setup exec openbao bao operator init -recovery-shares=1 -recovery-threshold=1
```

```bash
docker compose -p vitalsync-openbao-setup exec openbao bao status
```

6. **Configure** — open a shell in the container and sign in with the root token, which
   `bao login` asks for. The commands from here to the end of this step run in that shell.

```bash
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
   backup reads and only the owner's account may read. The command asks for the role id and the
   secret id. To replace the file, delete it with `rm ~/.vitalsync/openbao-backup.json` and create
   it again.

```bash
mkdir -p ~/.vitalsync && chmod 700 ~/.vitalsync
```

```bash
(umask 077; read -rp 'Role id: ' role; read -rsp 'Secret id: ' secret; echo; printf '{"roleId": "%s", "secretId": "%s"}\n' "$role" "$secret" > ~/.vitalsync/openbao-backup.json)
```

```bash
ls -l ~/.vitalsync/openbao-backup.json
```

   It shows `-rw-------`.

8. **Removing the setup project** — it uses the same network addresses as the system, so it has to
   be gone before the deployment. The volumes stay.

```bash
docker compose -p vitalsync-openbao-setup down
```

```bash
rm -rf "$out"
```

## Administering OpenBao

Nobody holds a standing token for OpenBao. Every change after the setup needs a root token, which
is generated for the task and revoked right after it. That takes the credentials of
`vitalsync-admin` and the recovery key, both from the password manager. `<project>` is the Compose
project, as `docker compose ls` shows it.

### Getting a root token

1. Open a shell in OpenBao's container. Everything up to the end of the task runs in it.

```bash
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

Right after revoking the root token, take a [backup](./backup-and-restore.md#backup). A snapshot from before the rotation
lacks the new version, so restoring it would leave every key wrapped since unreadable.

### Renewing the certificate

OpenBao's certificate is valid for a year and renewed before it runs out. This shows when it does:

```bash
docker run --rm -v vitalsync-openbao-tls:/tls:ro alpine:3.25 sh -c 'apk add -q --no-cache openssl && openssl x509 -in /tls/openbao.crt -noout -enddate'
```

It is renewed with the command of step 3 under [Setting up OpenBao](#setting-up-openbao), with
OpenBao's CA key from the password manager, while the system runs. OpenBao picks up the new
certificate within about a minute, without a restart, and no root token is needed. Its clients
trust the CA, not the certificate, so nothing else changes.

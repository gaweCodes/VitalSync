# Deploying

Part of the [operations guide](./README.md), whose conventions apply to every command here.

## First deployment

The first deployment on a server runs by hand, because it asks for the parameters; every later one
runs in the pipeline. It runs in the runner's checkout, since the Compose project's name and the
kept parameters depend on the checkout's path.

1. Change into the runner's checkout, cloned under [The runner's checkout](./server.md#the-runners-checkout).
   The runner reuses this clone for its jobs.

```bash
cd ~/actions-runner/_work/VitalSync/VitalSync
```

2. Create the volumes. The script creates the missing ones and leaves existing ones alone, so it is
   safe to run before every deployment.

```bash
pwsh ./tools/hosting/New-VitalSyncVolumes.ps1
```

   Check that they lie on the data SSD. This prints a path below `/srv/docker/volumes/`:

```bash
docker volume inspect vitalsync-postgres-data --format '{{.Mountpoint}}'
```

3. Set up OpenBao, once per server, as described under [Setting up OpenBao](./openbao.md#setting-up-openbao).
4. Deploy. On the first run `aspire deploy` asks for the parameters of the hosted system and keeps
   them for every later run.

```bash
aspire deploy
```

The parameters:

- **`hosted-postgres-password`** — the password of the PostgreSQL user `postgres`.
- **`hosted-messaging-password`** — the password of the RabbitMQ user `guest`.
- **`pgadmin-email`** and **`pgadmin-password`** — the login of pgAdmin.
- **`people-service-openbao-role-id`** and **`people-service-openbao-secret-id`** — the credentials
  of People's OpenBao role `people-service`, as [Setting up OpenBao](./openbao.md#setting-up-openbao) shows
  them.
- **`people-migration-service-openbao-role-id`** and **`people-migration-service-openbao-secret-id`**
  — the credentials of the role `people-migration-service` of People's migration worker, from the
  same place.
- **`people-pseudonym-secret-version`** and **`people-pseudonym-secret-1`** — People's secret for
  the pseudonyms of signed-in identities and its version: `1`, and 32 random bytes in Base64, used
  for nothing else. Losing the secret loses every person's sign-in.

The random values come from this command, run once for each of them:

```bash
head -c 32 /dev/urandom | base64
```

`hosted-messaging-password` is the exception: it goes into the RabbitMQ address
`amqp://guest:<password>@messaging:5672` as it is, where `+`, `/` and `=` would break the address.
It takes letters and digits only:

```bash
head -c 32 /dev/urandom | base64 | tr -d '+/='
```

Keep all of them in a password manager as well. `aspire deploy` stores them in plain text in
`src/Aspire/VitalSync.AppHost/aspire-output/.env.Production`, which Git ignores, and below
`~/.aspire/deployments/`.

5. Check that the containers run. The four migration workers have exited, which is expected; every
   other container is `Up`. `messaging` and `openbao` have a health check and show `healthy`; the
   containers that use them start only once they are.

```bash
docker ps --format "table {{.Names}}\t{{.Status}}"
```

6. Check the health endpoints from inside the container network, since the management port is not
   published. The network is the one ending in `_aspire`.

```bash
docker network ls --filter name=aspire-vitalsync
```

```bash
for service in web-frontend backend-for-frontend people-service nutrition-service fitness-service health-analytics-service; do docker run --rm --network <network> curlimages/curl:8.17.0 -sS "http://${service}:8081/health"; echo; done
```

Each answers `Healthy`.

7. On the management computer, start the pipeline once by hand and check that all of its jobs pass:
   `ci`, `changes` and `deploy`, all on the server. From then on every push to
   `main` that changes more than Markdown deploys on its own.

```powershell
gh workflow run deploy.yml --ref main
```

## Redeploying

Every push to `main` that changes more than Markdown is deployed by the pipeline. The pipeline takes
no backup first; when a change is risky, take one by hand before pushing.

To deploy without a push, start the pipeline by hand on `main`, from the **Actions** tab or on the
management computer with the command below. The server's runner refuses a run on any other branch.

```powershell
gh workflow run deploy.yml --ref main
```

`aspire deploy` never runs in a development checkout: from another path it would start a second
Compose project next to the first, on the same ports. If the pipeline cannot run, deploy by hand in
the runner's checkout instead, with the runner's service stopped meanwhile.

```bash
cd ~/actions-runner && sudo ./svc.sh stop
```

```bash
cd ~/actions-runner/_work/VitalSync/VitalSync
```

```bash
git pull
```

```bash
pwsh ./tools/hosting/New-VitalSyncVolumes.ps1
```

```bash
aspire deploy
```

```bash
cd ~/actions-runner && sudo ./svc.sh start
```

Afterwards check that the containers run and the application opens. The dashboard has a new token.

A change that adds a parameter cannot be deployed by the pipeline: it runs `aspire deploy
--non-interactive`, which stops at a parameter it does not know. Deploy that change once by hand as
above; `aspire deploy` asks for the new parameter and keeps it, and the pipeline deploys every later
change again.

## Changing a parameter

`aspire deploy` keeps every parameter in three places. The one that counts is the deployment state,
in the field `CurrentState` of `production.json.migration` below `~/.aspire/deployments/`: each
deploy reads the parameters from there and writes them anew into `production.json` next to it and
into `src/Aspire/VitalSync.AppHost/aspire-output/.env.Production` in the runner's checkout. A value
changed only in the last two is overwritten by the next deploy.

A parameter whose service keeps the value in its own data has to be changed there first, because
the service reads the parameter only when its data is created. For `hosted-postgres-password`,
change the password in PostgreSQL, with the current one from the password manager to sign in:

```bash
docker exec -it <project>-postgres-1 psql -U postgres -h 127.0.0.1 -c "\password postgres"
```

`hosted-messaging-password` is kept the same way in RabbitMQ; the command asks for the new value
without showing it:

```bash
read -rsp 'Value: ' value; echo; printf '%s\n' "$value" | docker exec -i <project>-messaging-1 sh -c 'read -r p; rabbitmqctl change_password guest "$p"'; unset value
```

`pgadmin-password` is kept in pgAdmin: sign in there and change it under **Change Password** in
the user menu.

1. Write the new value into all three places; the command asks for the name of the parameter and
   for the value, without showing it, and stops at a parameter it does not know.

```bash
read -rp 'Parameter: ' name; read -rsp 'Value: ' value; echo
NAME="$name" VALUE="$value" python3 - <<'PY'
import glob, json, os
name = os.environ["NAME"]
value = os.environ["VALUE"]
deployment = glob.glob(os.path.expanduser("~/.aspire/deployments/*/"))[0]
path = os.path.join(deployment, "production.json.migration")
migration = json.load(open(path))
state = json.loads(migration["CurrentState"])
if name not in state["Parameters"]:
    raise SystemExit("unknown parameter " + name)
state["Parameters"][name] = {"": value}
migration["CurrentState"] = json.dumps(state)
json.dump(migration, open(path, "w"), indent=2)
path = os.path.join(deployment, "production.json")
settings = json.load(open(path))
settings["Parameters:" + name] = value
json.dump(settings, open(path, "w"), indent=2)
path = os.path.expanduser("~/actions-runner/_work/VitalSync/VitalSync/src/Aspire/VitalSync.AppHost/aspire-output/.env.Production")
key = name.upper().replace("-", "_") + "="
lines = [key + value if line.startswith(key) else line for line in open(path).read().splitlines()]
open(path, "w").write("\n".join(lines) + "\n")
print("ok")
PY
unset value
```

2. Keep the new value in the password manager.
3. Redeploy, as [Redeploying](#redeploying) shows, and check the health endpoints. The containers
   that receive the parameter are created anew with it; for `hosted-postgres-password` that
   includes `postgres`, whose value the backup signs in with.

## Rebuilding People's read models

When a change to People's projections needs its read models written again, run People's migration
worker once more, with the request to rebuild. People's service keeps running and answering
meanwhile; the read models are swapped in once they are complete.

```bash
docker compose -p <project> run --rm --no-deps -e People__RebuildReadModels=true people-migration-service
```

The command ends with the worker; exit code `0` means the rebuild is in place. A rebuild that fails
leaves the old read models serving, and can simply be run again.

## Stopping and starting

`docker compose ls` lists the Compose project. A stopped project stays stopped across restarts.

```bash
docker compose -p <project> stop
```

```bash
docker compose -p <project> start
```

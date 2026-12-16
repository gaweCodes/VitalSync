# Access

Part of the [operations guide](./README.md), whose conventions apply to every command here.

## Tailscale Serve

Serve maps the server's tailnet address to the loopback ports. Its mappings belong to the
server and survive restarts. The owner's account creates them without `sudo`, as set up under
[Tailscale](./server.md#tailscale).

```bash
tailscale serve --bg --https=443 127.0.0.1:8080
```

```bash
tailscale serve --bg --https=8443 127.0.0.1:18888
```

```bash
tailscale serve --bg --https=8444 127.0.0.1:5050
```

```bash
tailscale serve --bg --https=8445 127.0.0.1:15672
```

`tailscale serve status` lists the mappings with their full addresses,
`tailscale serve --https=<port> off` removes one and `tailscale serve reset` removes all of them.
Only `serve` is used, never `funnel`, which would publish the system to the internet.

## Addresses

`<machine>.<tailnet>.ts.net` is the server's name in the tailnet, as `tailscale serve status`
shows it.

- **Application** — `https://<machine>.<tailnet>.ts.net`, forwarded to `127.0.0.1:8080`.
- **Dashboard** — `https://<machine>.<tailnet>.ts.net:8443`, forwarded to `127.0.0.1:18888`.
- **pgAdmin** — `https://<machine>.<tailnet>.ts.net:8444`, forwarded to `127.0.0.1:5050`.
- **RabbitMQ management** — `https://<machine>.<tailnet>.ts.net:8445`, forwarded to
  `127.0.0.1:15672`.

On the server itself the loopback addresses work directly, over plain HTTP.

### Signing in

- **Dashboard** — it asks for a browser token, which changes whenever its container starts. Find
  the container, then read the login link from its log:

```bash
docker ps --filter name=dashboard --format "{{.Names}}"
```

```bash
docker logs <container> 2>&1 | grep 'login?t='
```

  The link in the log names the container's own address. Keep only the part from `/login?t=` on and
  put it behind the dashboard's tailnet address, with `https`. Alternatively, paste the token into
  the field on the login page. The sign-in lasts three days.

- **pgAdmin** — sign in with `pgadmin-email` and `pgadmin-password`. After the first deployment,
  register the server once, on the server; `<email>` is `pgadmin-email`. pgAdmin keeps the
  registration on its volume. It saves no password and asks for `hosted-postgres-password` when it
  connects.

```bash
printf '%s' '{"Servers":{"1":{"Name":"VitalSync","Group":"Servers","Host":"postgres","Port":5432,"MaintenanceDB":"postgres","Username":"postgres","ConnectionParameters":{"sslmode":"prefer","connect_timeout":10}}}}' | docker exec -i <project>-pgadmin-1 sh -c 'cat > /tmp/servers.json && cd /pgadmin4 && /venv/bin/python3 setup.py load-servers /tmp/servers.json --user <email>; rm -f /tmp/servers.json'
```

  If the registered server is missing under "Servers", check "Filter Objects" in the Object
  Explorer: a tag filter there hides every server without that tag.

- **RabbitMQ management** — user `guest`, password `hosted-messaging-password`.

## The database from a terminal

pgAdmin's object tree carries no accessibility roles, so a screen reader cannot navigate it. `psql`
in the postgres container reaches every database from a terminal, on the server. It asks for
`hosted-postgres-password`:

```bash
docker exec -it <project>-postgres-1 psql -U postgres -h 127.0.0.1
```

`\l` lists the databases, `\c <database>` switches to one, such as `people-write`, `\dn` lists its
schemas, `\dt <schema>.*` the tables in one, and `\q` quits. A database name with a hyphen needs
double quotes inside SQL, but not after `\c`.

## Checking access

After setting up or changing anything around Tailscale:

- **From outside** — on a phone with Wi-Fi off and Tailscale on, all four addresses open. In the
  application, switching between a few pages shows no reconnection notice.
- **From the home network** — on a phone with Tailscale off,
  `http://<server's home network address>:8080` does not load, nor do the other ports. While the
  pipeline runs, the server publishes no port beyond the loopback address either: this lists no
  `0.0.0.0` and no `[::]`.

```bash
docker ps --format '{{.Names}} {{.Ports}}'
```

- **After a restart** — without anyone signing in, every container, every Serve mapping and the
  pgAdmin registration are back. `openbao` is `healthy`, unsealed on its own, and
  `sudo swapon --show` prints nothing. The dashboard has a new token and an empty history.

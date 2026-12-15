# Management computer

Part of the [operations guide](./README.md), whose conventions apply to every command here.

## Setting up a management computer

The management computer runs the server over SSH and is also the development computer. It is
replaceable: the server does not depend on it beyond its SSH key, and it holds nothing the hosted
system needs. Why it exists is described in [Hosting](../../docs/hosting.md#how-the-owner-manages-it).
The commands are for Windows.

### Tools

- **Git** and a checkout of the repository for development, at any path. `aspire deploy` never runs
  there, as described under [Redeploying](./deploying.md#redeploying).
- **The GitHub CLI**, signed in with `gh auth login`, to start the pipeline by hand.
- **The .NET SDK** pinned in `global.json` and **the Aspire CLI** at the major and minor Aspire
  version in `Directory.Packages.props`, for development.
- **Docker Desktop**, because the tests start containers of their own.
- **The OpenSSH client**, which Windows includes. `ssh -V` shows it.
- **Access to the password manager** that holds the parameters of the hosted system.

### Tailscale

Install Tailscale from tailscale.com and sign in with the tailnet's account. The management computer
then reaches the server from anywhere, not only from the home network.

### SSH key

Every management computer has a key of its own, named after the computer, so that it can be removed
on its own later.

```powershell
ssh-keygen -t ed25519 -C "<computer name>"
```

Show the public key and copy it:

```powershell
Get-Content "$env:USERPROFILE\.ssh\id_ed25519.pub"
```

Register it on the server, in one of three ways:

- **The first management computer** — while the server still accepts the password of the owner's
  account, with `<home network address>` the server's address noted when Debian was installed.
  The command asks for the password once:

```powershell
Get-Content "$env:USERPROFILE\.ssh\id_ed25519.pub" | ssh <user>@<home network address> "mkdir -p ~/.ssh && chmod 700 ~/.ssh && tr -d '\r' >> ~/.ssh/authorized_keys && chmod 600 ~/.ssh/authorized_keys"
```

- **From an existing management computer** — with `<public key>` the whole line just copied:

```powershell
ssh home-server "echo '<public key>' >> ~/.ssh/authorized_keys"
```

- **At the server itself** — signed in at its console, run the same `echo` there.

Once the first key signs in, the server stops accepting the password, as described under
[SSH with keys only](./server.md#ssh-with-keys-only).

### SSH alias

One alias, `home-server`, for the server's address in the home network, so that no command depends
on an address. The server hosts more than VitalSync, so the alias is named after the server, not
after the system. `<user>` is the owner's account on the server.

```powershell
New-Item -ItemType Directory -Force "$env:USERPROFILE\.ssh" | Out-Null
```

```powershell
@"

Host home-server
    HostName <home network address>
    User <user>
"@ | Add-Content -Path "$env:USERPROFILE\.ssh\config"
```

The empty first line keeps the entry apart from the last line of an existing config file.
`home-server` works in the home network, with or without Tailscale. On the way, the management
computer reaches the server through Tailscale by its name in the tailnet:
`ssh <user>@<machine>.<tailnet>.ts.net`.

### Checking

- **SSH** — `ssh home-server` signs in without asking for a password. The first time, confirm
  the server's fingerprint.
- **The system** — the containers run:

```powershell
ssh home-server "docker ps --format 'table {{.Names}}\t{{.Status}}'"
```

- **The addresses** — the four [addresses](./access.md#addresses) open in the browser.
- **The pipeline** — `gh auth status` shows the GitHub account.

## Retiring a management computer

Set up the new management computer first and check it. Then, from the new one:

1. Remove the old computer's key on the server. The key's name is the last word of its line.

```powershell
ssh home-server "sed -i '/ <old computer name>\r\?$/d' ~/.ssh/authorized_keys"
```

```powershell
ssh home-server "cat ~/.ssh/authorized_keys"
```

   Only the keys of the computers still in use are left.

2. Remove the old computer from the tailnet in the admin console, under **Machines**.
3. On the old computer, sign out of the GitHub CLI with `gh auth logout`, and remove any backup
   copied there. A backup that no scheduled run cleans up keeps erased personal data longer than 30
   days.

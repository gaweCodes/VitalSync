# Setting up the server

Part of the [operations guide](./README.md), whose conventions apply to every command here.

## The server

The server hosts more than VitalSync, so its base setup may be in place already. Each step below
ends with a check; where the check passes already, the step is skipped, so that no setting and no
firewall rule exists twice.

### Installing Debian

1. Install Debian 13 without a desktop, with only **SSH server** and **standard system utilities**
   among the software to install.
2. Leave the root password empty, so that the owner's account receives `sudo`. Keep the account's
   password in the password manager; it is needed for `sudo` and to sign in at the console.
3. Note the server's address in the home network, shown by `ip -4 addr`, and reserve it for the
   server in the router, so that the SSH alias of the management computer keeps working.

### Tools and time zone

The time zone is `Europe/Zurich`, because the systemd timers of the
[schedule](./backup-and-restore.md#the-schedule) run on local time.

```bash
sudo apt install -y git curl ca-certificates
```

```bash
sudo timedatectl set-timezone Europe/Zurich
```

`timedatectl` shows `Time zone: Europe/Zurich`.

### The home folder

The owner's home folder holds the backups, the backup's login and the kept parameters of
`aspire deploy`, so only the owner's account may read it:

```bash
chmod 700 ~
```

`stat -c %a ~` prints `700`.

### The data SSD

Docker keeps its volumes on a second SSD, mounted at `/srv`. It is mounted with the option `nofail`,
so that the server still starts and stays reachable over SSH if the data SSD fails; Docker then
stays stopped, see [Docker Engine](#docker-engine).

1. Find the SSD. `<disk>` is its name, such as `nvme1n1` or `sdb`, and `<partition>` the name of
   its partition, such as `nvme1n1p1` or `sdb1`:

```bash
lsblk -o NAME,SIZE,MODEL,FSTYPE,MOUNTPOINTS
```

2. A new SSD gets one partition with an `ext4` file system. This erases the SSD, so check the name
   twice:

```bash
sudo parted -s /dev/<disk> mklabel gpt mkpart data ext4 0% 100%
```

```bash
sudo mkfs.ext4 -L data /dev/<partition>
```

3. Mount it at `/srv` by its UUID, now and after every restart:

```bash
echo "UUID=$(sudo blkid -s UUID -o value /dev/<partition>) /srv ext4 defaults,noatime,nofail 0 2" | sudo tee -a /etc/fstab
```

```bash
sudo systemctl daemon-reload
```

```bash
sudo mount /srv
```

`findmnt /srv` shows the partition, and `grep ' /srv ' /etc/fstab` shows the line with `nofail`.

### Automatic updates

`unattended-upgrades` installs the updates at 03:00 and restarts the server at 04:00 when an update
needs it, after the backup at 02:00 and the rotation of the audit log at 02:30.

```bash
sudo apt install -y unattended-upgrades
```

```bash
sudo dpkg-reconfigure -plow unattended-upgrades
```

```bash
sudo tee /etc/apt/apt.conf.d/52unattended-upgrades-reboot > /dev/null <<'EOF'
Unattended-Upgrade::Automatic-Reboot "true";
Unattended-Upgrade::Automatic-Reboot-Time "04:00";
EOF
```

```bash
sudo mkdir -p /etc/systemd/system/apt-daily-upgrade.timer.d
```

```bash
sudo tee /etc/systemd/system/apt-daily-upgrade.timer.d/override.conf > /dev/null <<'EOF'
[Timer]
OnCalendar=
OnCalendar=*-*-* 03:00
RandomizedDelaySec=0
EOF
```

```bash
sudo systemctl daemon-reload
```

`systemctl list-timers apt-daily-upgrade.timer` shows the next run at 03:00. The sections below
add the repositories of Docker and of Microsoft to the updates.

### The firewall

The firewall admits SSH and everything that arrives through Tailscale, which is where Tailscale
Serve receives the requests for the [addresses](./access.md#addresses). Every port Docker
publishes is bound to the loopback address — the hosted system's by the AppHost, every other one,
such as those of the tests' containers, by the default set under [Docker Engine](#docker-engine).
So no port needs a rule of its own, and the ports Docker publishes, which bypass the firewall, are
not reachable from the network either, not even while a build runs. `limit` admits
SSH but turns away an address that opens many connections within a short time.

```bash
sudo apt install -y ufw
```

```bash
sudo ufw default deny incoming
```

```bash
sudo ufw default allow outgoing
```

```bash
sudo ufw limit OpenSSH
```

```bash
sudo ufw allow in on tailscale0
```

```bash
sudo ufw enable
```

`sudo ufw status verbose` shows `deny (incoming)`, `OpenSSH` with `LIMIT IN` and `tailscale0`
with `ALLOW IN`.

### SSH with keys only

SSH accepts only the keys of the management computers. First set up a management computer and
register its key, as described under
[Setting up a management computer](./management-computer.md#setting-up-a-management-computer), and
check that `ssh home-server` signs in without asking for a password. Only then switch off the
password, or the server can be reached only at its console. Besides the password and `root`, the
file turns away a connection after three failed attempts and forwards no graphical programs, which
a server without a desktop does not need:

```bash
sudo tee /etc/ssh/sshd_config.d/20-hardening.conf > /dev/null <<EOF
PasswordAuthentication no
KbdInteractiveAuthentication no
PermitRootLogin no
PubkeyAuthentication yes
MaxAuthTries 3
X11Forwarding no
AllowUsers $USER
EOF
```

`cat /etc/ssh/sshd_config.d/20-hardening.conf` shows these seven lines, with the owner's account
after `AllowUsers`. Where they are there already, this step is skipped.

```bash
sudo sshd -t
```

```bash
sudo systemctl reload ssh
```

Keep the SSH session open and check from the management computer, in a new window, that the key
still signs in and that the password is refused with `Permission denied (publickey)`:

```powershell
ssh home-server "echo ok"
```

```powershell
ssh -o PubkeyAuthentication=no home-server
```

The password of the owner's account still signs in at the server's console.

## ICU

.NET needs the ICU library:

```bash
sudo apt install -y libicu76
```

## No swap

OpenBao holds the master key in memory, so the server runs without swap. Switch it off, and remove
it from `/etc/fstab` so that it stays off after a restart:

```bash
sudo swapoff -a
```

```bash
sudo sed -i '/\sswap\s/d' /etc/fstab
```

```bash
sudo swapon --show
```

It prints nothing.

## Docker Engine

Docker Engine from Docker's own repository, together with the Compose plugin that `aspire deploy`
uses.

```bash
sudo install -m 0755 -d /etc/apt/keyrings
```

```bash
sudo curl -fsSL https://download.docker.com/linux/debian/gpg -o /etc/apt/keyrings/docker.asc
```

```bash
sudo chmod a+r /etc/apt/keyrings/docker.asc
```

```bash
sudo tee /etc/apt/sources.list.d/docker.sources > /dev/null <<'EOF'
Types: deb
URIs: https://download.docker.com/linux/debian
Suites: trixie
Components: stable
Signed-By: /etc/apt/keyrings/docker.asc
EOF
```

```bash
sudo apt update
```

```bash
sudo apt install -y docker-ce docker-ce-cli containerd.io docker-buildx-plugin docker-compose-plugin
```

```bash
sudo usermod -aG docker "$USER"
```

Close the SSH session and open a new one, so the group applies, then check:

```bash
docker run --rm hello-world
```

Keep Docker's data on the data SSD, limit the size of the container logs, publish every port that
names no address on the loopback address, and let the containers keep running while Docker itself
is updated. This has to happen before any volume is created: a volume created earlier stays where it
was. The hosted system binds its ports to the loopback address itself; the containers the tests
start, VitalSync's and those of every other repository built on this server, publish theirs without
an address, and the ports Docker publishes bypass the firewall. Without the loopback address as the
default, those would be reachable from every device in the home network while a build runs. `ip`
sets it for Docker's default network, `default-network-opts` for every network created later, such
as those the tests create.

```bash
sudo tee /etc/docker/daemon.json > /dev/null <<'EOF'
{
  "data-root": "/srv/docker",
  "ip": "127.0.0.1",
  "default-network-opts": {
    "bridge": { "com.docker.network.bridge.host_binding_ipv4": "127.0.0.1" }
  },
  "log-driver": "json-file",
  "log-opts": { "max-size": "10m", "max-file": "3" },
  "live-restore": true
}
EOF
```

Start Docker only once `/srv` is mounted. Otherwise, if the data SSD is missing, Docker would
start on an empty `/srv/docker` on the system SSD, without the volumes:

```bash
sudo mkdir -p /etc/systemd/system/docker.service.d
```

```bash
sudo tee /etc/systemd/system/docker.service.d/srv.conf > /dev/null <<'EOF'
[Unit]
RequiresMountsFor=/srv
EOF
```

```bash
sudo systemctl daemon-reload
```

```bash
sudo systemctl restart docker
```

```bash
systemctl show docker -p RequiresMountsFor
```

It prints `RequiresMountsFor=/srv`.

```bash
docker info --format '{{.DockerRootDir}}'
```

It prints `/srv/docker`. Check that a port published without an address lands on the loopback
address, in Docker's default network and in a network created afterwards:

```bash
docker network create loopback-check
```

```bash
docker run -d -p 80 --name loopback-check-default alpine:3 sleep 300
```

```bash
docker run -d -p 80 --network loopback-check --name loopback-check-created alpine:3 sleep 300
```

```bash
docker port loopback-check-default && docker port loopback-check-created
```

Each prints only `80/tcp -> 127.0.0.1:<port>`, with no `0.0.0.0` and no `[::]`.

```bash
docker rm --force loopback-check-default loopback-check-created && docker network rm loopback-check
```

Docker keeps its default network as it was while containers survive a restart of Docker. A later
change to `ip` takes effect only once the server itself has restarted.

Then remove what `hello-world` left in the old location:

```bash
test "$(docker info --format '{{.DockerRootDir}}')" = /srv/docker && sudo rm -rf /var/lib/docker
```

Include Docker in the server's automatic updates:

```bash
sudo tee /etc/apt/apt.conf.d/53unattended-upgrades-docker > /dev/null <<'EOF'
Unattended-Upgrade::Origins-Pattern {
  "origin=Docker,codename=${distro_codename}";
};
EOF
```

```bash
sudo unattended-upgrade --dry-run --debug 2>&1 | head -n 5
```

The allowed origins now list `origin=Docker` as well.

## The runner's checkout

The tools below read their versions from the repository, so it is cloned first, directly into the
runner's checkout. The runner reuses this clone for its jobs.

```bash
git clone https://github.com/gaweCodes/VitalSync.git ~/actions-runner/_work/VitalSync/VitalSync
```

## .NET SDK

The SDK pinned in `global.json`, installed into the owner's home folder:

```bash
curl -fsSL https://dot.net/v1/dotnet-install.sh -o ~/dotnet-install.sh
```

```bash
bash ~/dotnet-install.sh --jsonfile ~/actions-runner/_work/VitalSync/VitalSync/global.json --install-dir ~/.dotnet
```

Put the SDK and the Aspire CLI on the `PATH` of every session:

```bash
cat >> ~/.bashrc <<'EOF'
export DOTNET_ROOT="$HOME/.dotnet"
export PATH="$PATH:$HOME/.dotnet:$HOME/.dotnet/tools:$HOME/.aspire/bin"
EOF
```

```bash
source ~/.bashrc
```

```bash
dotnet --version
```

When `global.json` moves to a newer SDK, run the same `dotnet-install.sh` command again.

## Aspire CLI

The Aspire CLI at the major and minor Aspire version in `Directory.Packages.props`, from Aspire's
install script, which puts it into `~/.aspire/bin`. A patch release of the packages does not
require a newer CLI. Setting up only the bundle, as the CI pipeline does, is not enough here: it
leaves no `aspire` command for `aspire deploy`.

```bash
cd ~/actions-runner/_work/VitalSync/VitalSync
```

```bash
version="$(sed -n 's/.*Include="Aspire.Hosting.AppHost" Version="\([^"]*\)".*/\1/p' Directory.Packages.props)"
```

```bash
curl -fsSL https://aspire.dev/install.sh | bash -s -- --version "$version" --skip-path
```

```bash
aspire --version
```

`--skip-path` leaves `~/.bashrc` alone, which already puts `~/.aspire/bin` on the `PATH`.

## PowerShell 7

From Microsoft's package repository for Debian 13:

```bash
curl -fsSL https://packages.microsoft.com/config/debian/13/packages-microsoft-prod.deb -o ~/packages-microsoft-prod.deb
```

```bash
sudo dpkg -i ~/packages-microsoft-prod.deb
```

```bash
sudo apt update
```

```bash
sudo apt install -y powershell
```

```bash
pwsh --version
```

Include PowerShell in the server's automatic updates. Microsoft's repository is matched by its
address, because its origin contains a space:

```bash
sudo tee /etc/apt/apt.conf.d/54unattended-upgrades-microsoft > /dev/null <<'EOF'
Unattended-Upgrade::Origins-Pattern {
  "site=packages.microsoft.com,codename=${distro_codename}";
};
EOF
```

```bash
sudo unattended-upgrade --dry-run --debug 2>&1 | grep -m 1 packages.microsoft.com
```

The allowed origins now list `site=packages.microsoft.com` as well.

## Tailscale

1. Create a Tailscale account, signing in with an existing account of an identity provider. The
   account owns the whole tailnet, so it is one that is kept long-term and protected with a second
   factor.
2. Install Tailscale on the server as tailscale.com describes it for Debian, and sign the server in
   to the tailnet. Check with `tailscale status`. Tailscale runs as a system service, so the server
   stays in the tailnet without anyone signed in.
3. In the admin console:
   - **Name the server** under Machines. The server hosts more than VitalSync, so it is named after
     itself, `home-server`, not after the system. The name becomes the address, and with the first
     certificate it appears in the public Certificate Transparency logs, so it is chosen before the
     first Serve mapping is created.
   - **Disable key expiry** for the server, so it does not drop out of the tailnet after a few
     months.
   - **Enable MagicDNS and HTTPS certificates** under DNS.
4. Allow the owner's account to manage Tailscale Serve without `sudo`:

```bash
sudo tailscale set --operator="$USER"
```

5. Install Tailscale on every device that is to reach the system and sign in with the same account.

## The pipeline

The pipeline in `.github/workflows/deploy.yml` runs on a GitHub Actions runner on this server: first
the build and tests of `.github/workflows/build.yml`, then the deployment job, in PowerShell 7. What
it does and when is described in [Hosting](../../docs/hosting.md#how-a-change-reaches-it). Only
pushes to `main` and runs started by hand on `main` run here; a job-started hook on the runner
refuses everything else.

Thessera's builds run on a second runner on this server, registered for Thessera's repository, in a
folder of its own and with a label of its own, set up as Thessera's repository describes. Neither
runner can take the other's jobs, but both share Docker, the CPU and the memory.

1. In the repository's settings on GitHub, before the runner exists — every step below closes a way
   for someone else's code to reach this server:
   - **Actions → General** — under the approval for fork pull request workflows, choose
     **Require approval for all external contributors**. A pull request can change a workflow to
     run on this runner, so it must never run without approval.
   - **Actions → General** — allow only actions created by GitHub, and keep the workflow
     permissions at reading the repository contents.
   - **Environments** — create the environment `production`. Under deployment branches choose
     **Selected branches and tags** and add `main`. Create it before the first run; a run that
     names a missing environment creates it without that restriction.
2. Under **Actions → Runners → New self-hosted runner**, choose **Linux** and **x64**, and run the
   download steps shown there in `~/actions-runner`, in an SSH session in which `dotnet`, `aspire`,
   `docker`, `pwsh` and `git` are found. The runner keeps that session's `PATH`.
3. Configure it with the token shown on that page, then answer its questions:

```bash
cd ~/actions-runner
```

```bash
./config.sh --url https://github.com/gaweCodes/VitalSync --token <token>
```

   - **Runner name** — the server's name.
   - **Additional labels** — `vitalsync`. The pipeline runs only on a runner with this label, next
     to the labels `self-hosted`, `linux` and `x64` the runner adds on its own.
   - **Work folder** — keep `_work`. The runner checks the repository out into
     `~/actions-runner/_work/VitalSync/VitalSync`, and the deployment depends on that path.

4. Check that the runner's environment holds what the build and tests need, since the runner keeps
   the `PATH` and the variables of the session in which it was configured:

```bash
cat ~/actions-runner/.path
```

```bash
cat ~/actions-runner/.env
```

   - **`.path`** — must contain `~/.dotnet`, `~/.dotnet/tools` and `~/.aspire/bin`, written out as
     absolute paths. If one is missing, write the `PATH` of a session in which `dotnet --version`
     and `aspire --version` work into the file:

```bash
echo "$PATH" > ~/actions-runner/.path
```

   - **`.env`** — must contain the line `DOTNET_ROOT=/home/<owner>/.dotnet`. If it is missing, add it:

```bash
echo "DOTNET_ROOT=$HOME/.dotnet" >> ~/actions-runner/.env
```

5. Create the job-started hook, before the service starts. The runner runs it before every job and
   starts the job only if it exits with 0. It admits a push to `main` and a run started by hand on
   `main`, and refuses a run on any other branch, however it was started. Failing alone would not be
   enough: the runner would still run every step marked `if: always()` from the workflow of that
   branch. So on a refusal the hook also ends the process that runs the job, `Runner.Worker`, at
   once, and no step runs at all. The refusal goes to the server's journal, because GitHub shows no
   log for a job ended that way. The hook lives outside the runner's folder and the repository, so
   no branch can change it; a condition in a workflow could not do the same, since a branch can
   change the workflow it lives in.

```bash
mkdir -p ~/runner-hooks
```

```bash
tee ~/runner-hooks/vitalsync-job-started.sh > /dev/null <<'EOF'
case "${GITHUB_EVENT_NAME:-}:${GITHUB_REF:-}" in
  push:refs/heads/main | workflow_dispatch:refs/heads/main) exit 0 ;;
esac
message="This runner serves only pushes to main and runs started by hand on main, not ${GITHUB_EVENT_NAME:-?} on ${GITHUB_REF:-?}."
echo "$message" >&2
logger -t vitalsync-job-started "$message"
if [ "$(ps -o comm= -p "$PPID")" = Runner.Worker ]; then
  kill -KILL "$PPID"
fi
exit 1
EOF
```

```bash
chmod 755 ~/runner-hooks/vitalsync-job-started.sh
```

   Check it: the first command prints `0`, the second the refusal and `1`, and the journal holds
   the refusal. Started from a shell, the hook ends no process.

```bash
GITHUB_EVENT_NAME=push GITHUB_REF=refs/heads/main bash ~/runner-hooks/vitalsync-job-started.sh; echo $?
```

```bash
GITHUB_EVENT_NAME=workflow_dispatch GITHUB_REF=refs/heads/feature bash ~/runner-hooks/vitalsync-job-started.sh; echo $?
```

```bash
journalctl -t vitalsync-job-started -n 1 --no-pager
```

   Register it with the runner. Without this line the runner starts and works without any warning,
   but takes jobs from every branch:

```bash
grep -q '^ACTIONS_RUNNER_HOOK_JOB_STARTED=' ~/actions-runner/.env || echo "ACTIONS_RUNNER_HOOK_JOB_STARTED=$HOME/runner-hooks/vitalsync-job-started.sh" >> ~/actions-runner/.env
```

   Check that it prints exactly one line, with the path of the hook:

```bash
grep '^ACTIONS_RUNNER_HOOK_JOB_STARTED=' ~/actions-runner/.env
```

6. Only now install and start the runner as a service under the owner's account, which is in the
   `docker` group, so that it never takes a job without the hook:

```bash
sudo ./svc.sh install "$USER"
```

```bash
sudo ./svc.sh start
```

```bash
sudo ./svc.sh status
```

   The service reads `.path` and `.env` when it starts. After a later change to either, restart it:

```bash
cd ~/actions-runner && sudo ./svc.sh stop && sudo ./svc.sh start
```

7. Check that the runner appears as **Idle** under **Actions → Runners**.
8. On the management computer, start `deploy` by hand on a branch other than `main`. Both of its
   jobs on the server, `ci` and `changes`, fail within seconds, still at **Set up job**, and no
   step runs. `journalctl -t vitalsync-job-started` on the server shows the refusal. Delete the
   branch afterwards.

```powershell
gh workflow run deploy.yml --ref <branch>
```

After the server is rebuilt or the runner is set up again, registering it with GitHub does not bring
the hook back: its line is in the runner's `.env`, which a new runner does not have. Go through the
steps from 2 on again, in this order, even if `~/runner-hooks` was restored from a backup.

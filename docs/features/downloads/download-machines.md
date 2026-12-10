# Download machines

A download machine is another computer, or a Docker container, that fetches a file from its own network connection. When it finishes, Download Manager copies the file back to the folder chosen on this PC. The finished file always ends up where you chose, never only on the machine.

## Supported machines

| Type | How the agent runs |
| --- | --- |
| Docker image | `src/DownloadManager.Agent/Dockerfile`, optionally with NordVPN |
| Ubuntu, Debian | `scripts/agent/install-linux.sh` installs a systemd service, optionally with NordVPN |
| Windows 11, Windows Server Core, Windows Server with Desktop Experience | `scripts/agent/install-windows.ps1` installs a Windows service and a firewall rule for private and domain networks |

The agent listens on port 8765 by default and refuses every request without its access token (`Authorization: Bearer <token>`). Both install scripts generate a token and print it once. The Download agent workflow builds Linux and Windows single-file agents and the Docker image on every change to the agent.

### Docker

```sh
docker build -t download-manager-agent -f src/DownloadManager.Agent/Dockerfile .
docker run -d --name dm-agent -p 8765:8765 -e AGENT_TOKEN=<token> -v dm-agent:/data download-manager-agent
```

For NordVPN, build with `--build-arg INSTALL_NORDVPN=true` and run with `--cap-add=NET_ADMIN --device /dev/net/tun -e NORDVPN_TOKEN=<NordVPN access token>`. The container signs in at start and enables LAN discovery so Download Manager can still reach it while the tunnel is up.

## Adding a machine

Open **Download machines** from the rail or the Ctrl+Shift+F palette. **Add machine** asks for a name, the type, the agent address and the access token. Linux machines and the Docker image can download through NordVPN in a chosen country; the agent connects with the NordVPN command-line client before the download and reuses an existing connection to the same country. **Test connection** shows the machine's name, operating system, free space and NordVPN state. The machines list has a search field, and each card can be tested, edited or removed. **This PC** is always listed first.

## Choosing where a download runs

- The **Start download** dialog has a **Download with** list: This PC or any machine.
- The LinkGrabber has the same list beside its actions. Every link in one start uses the same machine, and late parts of a prestarted set follow the machine their set started on, so a multi-part set is never split across computers.

## How a transfer runs

1. The app asks the agent to start a job. A job is identified by the address and file name, so a retry or restart continues the same job.
2. While the machine downloads, the progress window shows "Downloading on <machine>" (with the NordVPN country when used) and the machine's progress.
3. When the machine finishes, the app copies the file back into a partial file beside the destination, resuming a partial copy if one exists, then moves it into place and asks the agent to delete its copy. The agent also removes finished files after 24 hours (`AGENT_KEEP_HOURS`).

Brother Mode speed limits apply to downloads on this PC; they do not slow a machine's own download or the copy back. A machine that is removed from the list fails its queued downloads with a message that names the problem.

## Status

The agent, the client, the dialogs and the scripts are source changes. The agent builds and answers its token check in CI; a real download through a machine, NordVPN connections, and the Windows service have not been verified.

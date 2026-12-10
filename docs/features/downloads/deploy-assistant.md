# Deploy Assistant

The Deploy Assistant is a separate desktop app (`DeployAssistantSetup.exe` in every release) that sets up [download machines](download-machines.md) in one click and manages the ones it created.

## What it carries

The app bundles the agent's source (`src/DownloadManager.Agent`), the install scripts (`scripts/agent`) and self-contained agent builds for Linux and Windows, all from the commit the release was built from. A `bundle.json` records that commit, the file count and a SHA-256 over every file; the app checks it before each deployment and refuses to deploy from a bundle that does not match. The About page and the side rail show which commit it carries.

## Targets

| Target | What it does |
| --- | --- |
| Container on this PC | Checks that Docker is running and the port is free, builds the agent image from the bundled source (optionally with NordVPN), runs it with `--restart unless-stopped`, a named data volume and the access token, then waits for the health check |
| Ubuntu or Debian over SSH | Connects with a password or key, checks for systemd and sudo (**Test connection** shows the result), uploads the Linux agent and `install-linux.sh`, installs the systemd service with the chosen token and port, then checks health from this PC |
| Windows service on this PC | Asks Windows for administrator rights (the prompt is yours to approve; declining changes nothing), runs `install-windows.ps1` with the chosen token and port, then checks health |

Every target generates a 64-character access token (you can show, copy or replace it). The token never appears in the log: commands that carry it are masked. A deployment is only reported done after the agent's `/api/status` answers with that token. The finished card shows the machine's address; **Add to Download Manager** copies the address and token so they can be pasted under Download machines → Add.

The install scripts gained optional parameters for this: `install-windows.ps1 -Token` and the `AGENT_TOKEN` and `AGENT_PORT` environment variables for `install-linux.sh`. Without them they behave as before.

## Instances

The Instances page lists only the machines this app deployed, with where each runs, its address, and the health found by the last check and when. Containers on this PC can be started, stopped, restarted, shown in logs and removed; removal deletes the container and its data volume and asks for two keys (a tick box, then Remove), with no typing. Machines over SSH or Windows services can be forgotten from the list; the service keeps running there. The app never adopts containers or services it did not create.

A search box with a `.*` toggle filters targets and instances (`Ctrl+Shift+F` focuses it).

## Status

The app is built in the release workflow. Its deployments have not been run against real Docker, SSH or Windows targets yet; runtime behavior is unverified.

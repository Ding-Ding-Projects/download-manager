#!/bin/sh
# Installs the Download Manager agent as a systemd service on Ubuntu or Debian.
# Usage: sudo ./install-linux.sh <path-to-download-manager-agent> [--nordvpn]
# The agent binary is the linux-x64 build from the agent workflow.
# Set AGENT_TOKEN in the environment to use a given access token instead of a generated one,
# and AGENT_PORT to listen on another port than 8765.
set -eu
binary="${1:?Give the path to the download-manager-agent binary.}"
[ "$(id -u)" -eq 0 ] || { echo "Run this script with sudo." >&2; exit 1; }
install -d /opt/download-manager-agent /var/lib/download-manager-agent
install -m 0755 "$binary" /opt/download-manager-agent/download-manager-agent
port="${AGENT_PORT:-8765}"
if [ -n "${AGENT_TOKEN:-}" ]; then
  printf 'AGENT_TOKEN=%s\nAGENT_DATA=/var/lib/download-manager-agent\nAGENT_URLS=http://0.0.0.0:%s\n' "$AGENT_TOKEN" "$port" > /etc/download-manager-agent.env
  chmod 0600 /etc/download-manager-agent.env
fi
if [ ! -f /etc/download-manager-agent.env ]; then
  token="$(head -c 32 /dev/urandom | od -An -tx1 | tr -d ' \n')"
  printf 'AGENT_TOKEN=%s\nAGENT_DATA=/var/lib/download-manager-agent\nAGENT_URLS=http://0.0.0.0:%s\n' "$token" "$port" > /etc/download-manager-agent.env
  chmod 0600 /etc/download-manager-agent.env
  echo "Access token for this machine (enter it in Download Manager): $token"
fi
if [ "${2:-}" = "--nordvpn" ] && ! command -v nordvpn >/dev/null 2>&1; then
  apt-get update && apt-get install -y curl ca-certificates gnupg
  curl -fsSL https://repo.nordvpn.com/gpg/nordvpn_public.asc | gpg --dearmor -o /usr/share/keyrings/nordvpn.gpg
  echo "deb [signed-by=/usr/share/keyrings/nordvpn.gpg] https://repo.nordvpn.com/deb/nordvpn/debian stable main" > /etc/apt/sources.list.d/nordvpn.list
  apt-get update && apt-get install -y nordvpn
  echo "Sign in once with: nordvpn login --token <your NordVPN access token>"
  echo "Then allow local access with: nordvpn set lan-discovery enabled"
fi
cat > /etc/systemd/system/download-manager-agent.service <<'UNIT'
[Unit]
Description=Download Manager agent
After=network-online.target nordvpnd.service
Wants=network-online.target

[Service]
EnvironmentFile=/etc/download-manager-agent.env
ExecStart=/opt/download-manager-agent/download-manager-agent
Type=notify
Restart=on-failure
User=root

[Install]
WantedBy=multi-user.target
UNIT
systemctl daemon-reload
systemctl enable --now download-manager-agent
echo "The agent is listening on port $port."

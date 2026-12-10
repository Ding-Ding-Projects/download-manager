#!/bin/sh
set -e
# Start and sign in to NordVPN only when the image includes it and a token is supplied.
if command -v nordvpn >/dev/null 2>&1 && [ -n "$NORDVPN_TOKEN" ]; then
  /etc/init.d/nordvpn start >/dev/null 2>&1 || nordvpnd >/dev/null 2>&1 &
  for attempt in 1 2 3 4 5 6 7 8 9 10; do
    [ -S /run/nordvpn/nordvpnd.sock ] && break
    sleep 1
  done
  nordvpn login --token "$NORDVPN_TOKEN" >/dev/null || echo "NordVPN sign-in failed; downloads that ask for NordVPN will fail." >&2
  # Keep the agent reachable from the local network while the tunnel is up.
  nordvpn set lan-discovery enabled >/dev/null 2>&1 || true
fi
exec dotnet /app/download-manager-agent.dll

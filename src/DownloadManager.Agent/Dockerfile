# Download Manager agent image.
# Build:  docker build -t download-manager-agent -f src/DownloadManager.Agent/Dockerfile .
# Build with NordVPN:  add --build-arg INSTALL_NORDVPN=true
# Run:    docker run -d -p 8765:8765 -e AGENT_TOKEN=<token> -v dm-agent:/data download-manager-agent
# NordVPN needs:  --cap-add=NET_ADMIN --device /dev/net/tun -e NORDVPN_TOKEN=<NordVPN access token>
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY src/DownloadManager.Agent/ ./
RUN dotnet publish DownloadManager.Agent.csproj -c Release -o /app

FROM mcr.microsoft.com/dotnet/aspnet:10.0
ARG INSTALL_NORDVPN=false
RUN if [ "$INSTALL_NORDVPN" = "true" ]; then \
      apt-get update && apt-get install -y --no-install-recommends curl ca-certificates gnupg iproute2 iptables procps && \
      curl -fsSL https://repo.nordvpn.com/gpg/nordvpn_public.asc | gpg --dearmor -o /usr/share/keyrings/nordvpn.gpg && \
      echo "deb [signed-by=/usr/share/keyrings/nordvpn.gpg] https://repo.nordvpn.com/deb/nordvpn/debian stable main" > /etc/apt/sources.list.d/nordvpn.list && \
      apt-get update && apt-get install -y --no-install-recommends nordvpn && \
      rm -rf /var/lib/apt/lists/*; \
    fi
WORKDIR /app
COPY --from=build /app ./
COPY src/DownloadManager.Agent/docker-entrypoint.sh /usr/local/bin/docker-entrypoint.sh
RUN chmod +x /usr/local/bin/docker-entrypoint.sh
ENV AGENT_DATA=/data AGENT_URLS=http://0.0.0.0:8765
VOLUME /data
EXPOSE 8765
ENTRYPOINT ["/usr/local/bin/docker-entrypoint.sh"]

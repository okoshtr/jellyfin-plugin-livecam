#!/usr/bin/env bash
# Builds, tests and packages the plugin in the official .NET SDK container. Output: dist/
set -euo pipefail
cd "$(dirname "$0")"
docker run --rm -e DOTNET_CLI_TELEMETRY_OPTOUT=1 -v "$PWD:/src" -v livecam-nuget:/root/.nuget -w /src \
    ${DOCKER_BUILD_ARGS:-} mcr.microsoft.com/dotnet/sdk:10.0 bash -c '
    set -e
    dotnet test Jellyfin.Plugin.LiveCam.slnx -c Release
    dotnet publish Jellyfin.Plugin.LiveCam/Jellyfin.Plugin.LiveCam.csproj -c Release -o artifacts/publish'

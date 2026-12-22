#!/usr/bin/env bash
# Starts a throw-away Jellyfin with the built plugin and two test users.
# Usage: setup.sh [container-name] [host-port]
set -euo pipefail
cd "$(dirname "$0")"
NAME=${1:-livecam-jf}
PORT=${2:-8096}
IMAGE=${IMAGE:-jellyfin/jellyfin:12.4}
WORK=$PWD/.work/$NAME
URL=http://localhost:$PORT

docker rm -f "$NAME" >/dev/null 2>&1 || true
rm -rf "$WORK"
mkdir -p "$WORK/config/plugins/LiveCam" "$WORK/cache"
cp ../artifacts/publish/Jellyfin.Plugin.LiveCam.dll "$WORK/config/plugins/LiveCam/"
docker run -d --name "$NAME" -p "$PORT:8096" -v "$WORK/config:/config" -v "$WORK/cache:/cache" "$IMAGE" >/dev/null

until [ "$(curl -s -o /dev/null -w '%{http_code}' $URL/Startup/Configuration)" = 200 ]; do sleep 1; done
post() { curl -sf -X POST "$URL$1" -H 'Content-Type: application/json' -d "$2" >/dev/null; }
post /Startup/Configuration '{"UICulture":"de","MetadataCountryCode":"DE","PreferredMetadataLanguage":"de"}'
curl -sf $URL/Startup/User >/dev/null
post /Startup/User '{"Name":"admin","Password":"test-admin-pw"}'
post /Startup/RemoteAccess '{"EnableRemoteAccess":true,"EnableAutomaticPortMapping":false}'
curl -sf -X POST $URL/Startup/Complete

AUTH='MediaBrowser Client="setup", Device="setup", DeviceId="setup", Version="1"'
TOKEN=$(curl -sf -X POST $URL/Users/AuthenticateByName -H "Authorization: $AUTH" -H 'Content-Type: application/json' \
    -d '{"Username":"admin","Pw":"test-admin-pw"}' | python3 -c 'import json,sys;print(json.load(sys.stdin)["AccessToken"])')
for user in viewer viewer2 viewer3; do
    curl -sf -X POST $URL/Users/New -H "Authorization: $AUTH, Token=\"$TOKEN\"" -H 'Content-Type: application/json' \
        -d "{\"Name\":\"$user\",\"Password\":\"test-$user-pw\"}" >/dev/null
done
echo "$URL ready"

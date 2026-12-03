#!/usr/bin/env bash
# Bouwt de online versie: een map voor Linux-servers en een zelfstandige map voor Windows-servers.
set -euo pipefail
cd "$(dirname "$0")"
VERSION="${VERSION:-1.1.0}"
dotnet test tests/TakenPlanner.Tests -c Release
dotnet publish src/TakenPlanner.Web -c Release -r win-x64 --self-contained -p:Version="$VERSION" -p:DebugType=none -o publish/web-win-x64
mkdir -p dist
(cd publish && rm -f ../dist/TakenPlanner.Web-win-x64.zip && zip -qr ../dist/TakenPlanner.Web-win-x64.zip web-win-x64)
echo "Klaar: dist/TakenPlanner.Web-win-x64.zip  (Docker: zie deploy/docker-compose.yml)"

#!/usr/bin/env bash
# Bouwt TakenPlanner.exe (zelfstandig, geen .NET-installatie nodig) en het installatiebestand.
# Vereist: .NET 8 SDK (Microsoft-build, met WindowsDesktop) en NSIS (makensis).
set -euo pipefail
cd "$(dirname "$0")"
VERSION="${VERSION:-1.1.1}"
dotnet test tests/TakenPlanner.Tests -c Release
dotnet publish src/TakenPlanner -c Release -o publish -p:Version="$VERSION" -p:DebugType=none
mkdir -p dist
makensis -V2 -DVERSION="$VERSION" installer/TakenPlanner.nsi
echo "Klaar: dist/TakenPlanner-Setup-$VERSION.exe"

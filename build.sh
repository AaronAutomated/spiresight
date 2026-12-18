#!/usr/bin/env bash
# Builds the mod in a .NET 9 SDK container and assembles dist/SpireSight/,
# the folder to copy into "<Slay the Spire 2>\mods\".
set -euo pipefail
cd "$(dirname "$0")"
docker run --rm -v "$PWD":/src -w /src -e HOME=/tmp/home \
  -u "$(id -u):$(id -g)" mcr.microsoft.com/dotnet/sdk:9.0 \
  dotnet build -c Release --nologo -v q
rm -rf dist && mkdir -p dist/SpireSight/tierlists
cp bin/Release/net9.0/SpireSight.dll SpireSight.json dist/SpireSight/
cp spiresight.conf LICENSE README.md dist/SpireSight/
cp tierlists/* dist/SpireSight/tierlists/
echo "Built dist/SpireSight"

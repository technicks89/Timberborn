#!/usr/bin/env bash
# Builds the mod when the .NET SDK is installed, then copies it into Timberborn's Mods folder.
# Without the SDK it installs the last build from dist/.
set -euo pipefail
cd "$(dirname "$0")"

steamapps="${STEAMAPPS:-$HOME/Games/SteamLibrary/steamapps}"
mods="${MODS_DIR:-$steamapps/compatdata/1062090/pfx/drive_c/users/steamuser/Documents/Timberborn/Mods}"

if command -v dotnet >/dev/null; then
  dotnet build FourSeasons.csproj -c Release -v quiet -p:SteamApps="$steamapps"
  mkdir -p dist
  cp bin/Release/netstandard2.1/FourSeasons.dll dist/
fi
if [[ ! -f dist/FourSeasons.dll ]]; then
  echo "Nothing to install: the .NET SDK is missing (sudo pacman -S dotnet-sdk) and dist/ has no build." >&2
  exit 1
fi
if [[ ! -d "$mods" ]]; then
  echo "Mods folder not found: $mods" >&2
  echo "Set MODS_DIR to its location and run this again." >&2
  exit 1
fi

mkdir -p "$mods/FourSeasons"
cp -r mod/. dist/FourSeasons.dll "$mods/FourSeasons/"
echo "Installed to $mods/FourSeasons"

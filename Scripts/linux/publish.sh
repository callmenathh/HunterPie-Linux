#!/usr/bin/env bash
# Builds a self-contained Linux build of the HunterPie CLI into dist/hunterpie-linux
set -euo pipefail
cd "$(dirname "$0")/../.."

DOTNET="${DOTNET:-$(command -v dotnet || echo "$HOME/.dotnet/dotnet")}"
OUT="dist/hunterpie-linux"

git submodule update --init Localization
"$DOTNET" publish HunterPie.Linux.Cli/HunterPie.Linux.Cli.csproj \
    -c Release -r linux-x64 --self-contained true \
    -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true \
    -o "$OUT"
install -m 755 Scripts/linux/hunterpie-launch "$OUT/hunterpie-launch"
echo
echo "Built: $PWD/$OUT"
echo "Steam launch options for Monster Hunter Wilds:"
echo "  \"$PWD/$OUT/hunterpie-launch\" %command%"

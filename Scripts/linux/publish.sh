#!/usr/bin/env bash
# Builds a self-contained Linux build of the HunterPie CLI into dist/hunterpie-linux
set -euo pipefail
cd "$(dirname "$0")/../.."

DOTNET="${DOTNET:-$(command -v dotnet || echo "$HOME/.dotnet/dotnet")}"
OUT="dist/hunterpie-linux"

git submodule update --init Localization
for project in HunterPie.Linux.Cli HunterPie.Linux.Overlay; do
    "$DOTNET" publish "$project/$project.csproj" \
        -c Release -r linux-x64 --self-contained true \
        -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true \
        -p:DebugType=none \
        -o "$OUT"
done
install -m 755 Scripts/linux/hunterpie-launch "$OUT/hunterpie-launch"
echo
echo "Built: $PWD/$OUT"
echo "Steam launch options for Monster Hunter Wilds:"
echo "  Game mode (gamescope session):  \"$PWD/$OUT/hunterpie-launch\" %command%"
echo "  Desktop (nested gamescope):     gamescope -f -W 1920 -H 1080 -- \"$PWD/$OUT/hunterpie-launch\" %command%"

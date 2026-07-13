#!/bin/bash
set -e

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"

if [ "$#" -ne 1 ]; then
    echo "Version number is required."
    echo "Usage: ./build_linux-arm64.sh [version]"
    exit 1
fi

BUILD_VERSION="$1"
RELEASE_DIR="$SCRIPT_DIR/releases"
PUBLISH_DIR="$SCRIPT_DIR/publish"

echo ""
echo "Publishing launcher..."
dotnet publish ./src/Launcher.slnx -c Release --self-contained -r linux-arm64 --property:PublishDir="$PUBLISH_DIR"

echo ""
echo "Building Velopack release v$BUILD_VERSION..."
vpk pack --packTitle "OSFR Launcher" --packAuthors "OSFR Team" -u OSFRLauncher -e Launcher -o "$RELEASE_DIR" -p "$PUBLISH_DIR" -i ./assets/icon.png -v $BUILD_VERSION
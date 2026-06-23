#!/usr/bin/env bash
# Build and launch PKHeX for macOS.
set -euo pipefail

DOTNET_PREFIX="${DOTNET_PREFIX:-/opt/homebrew/opt/dotnet}"
export DOTNET_ROOT="$DOTNET_PREFIX/libexec"
export PATH="$DOTNET_PREFIX/bin:$PATH"
export DEVELOPER_DIR="${DEVELOPER_DIR:-/Applications/Xcode.app/Contents/Developer}"

cd "$(dirname "$0")"
exec dotnet build src/PKHeXMac/PKHeXMac.csproj -c "${CONFIG:-Debug}" -t:Run "$@"

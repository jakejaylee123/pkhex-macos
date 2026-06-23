#!/usr/bin/env bash
# Build PKHeX for macOS using the .NET 10 SDK + Xcode 26 (macOS 26 SDK / Liquid Glass).
# The `dotnet` on PATH may resolve to an older SDK, so we pin the Homebrew .NET 10 install.
set -euo pipefail

DOTNET_PREFIX="${DOTNET_PREFIX:-/opt/homebrew/opt/dotnet}"
export DOTNET_ROOT="$DOTNET_PREFIX/libexec"
export PATH="$DOTNET_PREFIX/bin:$PATH"
export DEVELOPER_DIR="${DEVELOPER_DIR:-/Applications/Xcode.app/Contents/Developer}"

cd "$(dirname "$0")"
exec dotnet build src/PKHeXMac/PKHeXMac.csproj -c "${CONFIG:-Debug}" "$@"

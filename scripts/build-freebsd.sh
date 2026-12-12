#!/usr/bin/env bash
# Publishes the BasiCode4 build for FreeBSD.
#
# The .NET SDK ships no FreeBSD runtime or apphost packs, so this is a framework-dependent build
# that runs on the runtime from the FreeBSD ports collection (`pkg install dotnet`, .NET 10).
# The `basicode` launcher calls `dotnet basicode.dll`; bundled programs are created with
# `basicode bundle ... --runtime <this folder>/basicode.dll` and run with `dotnet <output>.dll`.
set -euo pipefail

root="$(cd "$(dirname "$0")/.." && pwd)"
out="$root/dist/runtimes/freebsd-x64"

rm -rf "$out"
dotnet publish "$root/src/BasiCode4.Cli/BasiCode4.Cli.csproj" \
  -c Release \
  -p:UseAppHost=false \
  -p:DebugType=None \
  -v quiet \
  -o "$out"

cat > "$out/basicode" <<'LAUNCHER'
#!/bin/sh
# Runs the framework-dependent BasiCode4 build with the .NET runtime from FreeBSD ports.
exec dotnet "$(dirname "$0")/basicode.dll" "$@"
LAUNCHER
chmod +x "$out/basicode"

echo "Built:"
echo "  $out/basicode"
echo "  $out/basicode.dll"

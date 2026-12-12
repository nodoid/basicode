#!/usr/bin/env bash
# Publishes self-contained, single-file BasiCode4 runtimes used by `basicode bundle`.
# Each output needs no installed .NET runtime or BASICODE interpreter.
set -euo pipefail

root="$(cd "$(dirname "$0")/.." && pwd)"
project="$root/src/BasiCode4.Cli/BasiCode4.Cli.csproj"
rids="${RIDS:-osx-arm64 osx-x64 linux-x64 linux-arm64 linux-arm linux-musl-x64 linux-musl-arm64 win-x64 win-arm64}"

for rid in $rids; do
  out="$root/dist/runtimes/$rid"
  echo "Publishing $rid"
  dotnet publish "$project" \
    -c Release \
    -r "$rid" \
    --self-contained true \
    -p:PublishSingleFile=true \
    -p:DebugType=None \
    -p:EnableCompressionInSingleFile=true \
    -v quiet \
    -o "$out"
done

echo "Built runtimes:"
for rid in $rids; do
  ls -1 "$root/dist/runtimes/$rid" | sed "s#^#  dist/runtimes/$rid/#"
done

#!/usr/bin/env bash
# Builds the BasiCode4 Visual Studio VSIX (VSPackage + TextMate assets).
# Requires Windows with Visual Studio 2022 (MSBuild and the .NET desktop build tools).
set -euo pipefail

root="$(cd "$(dirname "$0")/../.." && pwd)"
project="$root/editors/visualstudio/BasiCode4.VisualStudio.csproj"
output="$root/editors/visualstudio/bin/Release/net472/BasiCode4.VisualStudio.vsix"
target="$root/dist/BasiCode4-VisualStudio-1.0.0.vsix"

if [[ -z "${MSBUILD:-}" ]]; then
  for candidate in \
    "/c/Program Files/Microsoft Visual Studio/2022/Community/MSBuild/Current/Bin/MSBuild.exe" \
    "/c/Program Files/Microsoft Visual Studio/2022/Professional/MSBuild/Current/Bin/MSBuild.exe" \
    "/c/Program Files/Microsoft Visual Studio/2022/Enterprise/MSBuild/Current/Bin/MSBuild.exe"
  do
    if [[ -x "$candidate" ]]; then
      MSBUILD="$candidate"
      break
    fi
  done
fi

if [[ -z "${MSBUILD:-}" ]]; then
  echo "Visual Studio MSBuild was not found; skipping the Visual Studio VSIX." >&2
  echo "Set MSBUILD to MSBuild.exe and rerun editors/visualstudio/build.sh." >&2
  exit 0
fi

"$MSBUILD" "$project" -restore -p:Configuration=Release -v:minimal

mkdir -p "$root/dist"
cp "$output" "$target"
echo "Built: $target"

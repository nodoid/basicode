#!/usr/bin/env bash
# Builds the distributable editor packages from the checked-in extension sources.
# The Visual Studio VSIX is a compiled VSPackage, so it is built separately (Windows only).
set -euo pipefail

root="$(cd "$(dirname "$0")/.." && pwd)"
dist="$root/dist"
staging="$dist/_staging"

rm -rf "$staging"
mkdir -p "$dist" "$staging/vscode/extension"

# --- VS Code ---------------------------------------------------------------
cp "$root/editors/vscode/extension.vsixmanifest" "$staging/vscode/extension.vsixmanifest"
cp "$root/editors/vscode/[Content_Types].xml" "$staging/vscode/[Content_Types].xml"
cp "$root/editors/vscode/package.json" "$staging/vscode/extension/package.json"
cp "$root/editors/vscode/extension.js" "$staging/vscode/extension/extension.js"
cp "$root/editors/vscode/language-configuration.json" "$staging/vscode/extension/language-configuration.json"
cp "$root/editors/vscode/README.md" "$staging/vscode/extension/README.md"
cp "$root/editors/vscode/CHANGELOG.md" "$staging/vscode/extension/CHANGELOG.md"
mkdir -p "$staging/vscode/extension/syntaxes" "$staging/vscode/extension/snippets"
cp "$root/editors/vscode/syntaxes/basicode.tmLanguage.json" "$staging/vscode/extension/syntaxes/"
cp "$root/editors/vscode/snippets/basicode.json" "$staging/vscode/extension/snippets/"

(cd "$staging/vscode" && zip -X -q -r "$dist/BasiCode4-VSCode-1.0.0.vsix" .)

# --- Visual Studio ---------------------------------------------------------
"$root/editors/visualstudio/build.sh"

rm -rf "$staging"
echo "Built:"
echo "  $dist/BasiCode4-VSCode-1.0.0.vsix"
echo "  $dist/BasiCode4-VisualStudio-1.0.0.vsix"

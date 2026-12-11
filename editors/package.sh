#!/usr/bin/env bash
# Builds the two code-free VSIX packages from the checked-in extension sources.
set -euo pipefail

root="$(cd "$(dirname "$0")/.." && pwd)"
dist="$root/dist"
staging="$dist/_staging"

rm -rf "$staging"
mkdir -p "$dist" "$staging/vscode/extension" "$staging/visualstudio"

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
cp "$root/editors/visualstudio/source.extension.vsixmanifest" "$staging/visualstudio/extension.vsixmanifest"
cp "$root/editors/visualstudio/[Content_Types].xml" "$staging/visualstudio/[Content_Types].xml"
cp "$root/editors/visualstudio/languages.pkgdef" "$staging/visualstudio/languages.pkgdef"
cp "$root/editors/visualstudio/language-configuration.json" "$staging/visualstudio/language-configuration.json"
cp "$root/editors/visualstudio/README.md" "$staging/visualstudio/README.md"
mkdir -p "$staging/visualstudio/Grammars" "$staging/visualstudio/F5"
cp "$root/editors/visualstudio/Grammars/basicode.tmLanguage.json" "$staging/visualstudio/Grammars/"
cp "$root/editors/visualstudio/F5/README.md" "$staging/visualstudio/F5/README.md"

(cd "$staging/visualstudio" && zip -X -q -r "$dist/BasiCode4-VisualStudio-1.0.0.vsix" .)

rm -rf "$staging"
echo "Built:"
echo "  $dist/BasiCode4-VSCode-1.0.0.vsix"
echo "  $dist/BasiCode4-VisualStudio-1.0.0.vsix"

#!/usr/bin/env bash
# Installs the self-contained, single-file BasiCode4 CLI for this machine.
#
# That one executable is also the runtime `basicode bundle` appends a program to, so after running
# this the editor commands (Run, F5, Create Runnable File) work without any extra download.
#
#   ./scripts/install-cli.sh
#   curl -fsSL https://raw.githubusercontent.com/nodoid/basicode/main/scripts/install-cli.sh | sh
#
# Environment:
#   BASICODE_SOURCE      checkout to publish from (default: this script's repository)
#   BASICODE_REPOSITORY  repository to clone when there is no checkout
#   BASICODE_HOME        install directory (default: the per-user folder below)
#   DOTNET               dotnet executable (default: dotnet on PATH)
set -euo pipefail

say() { printf '%s\n' "$*"; }
fail() { printf 'error: %s\n' "$*" >&2; exit 1; }

# --- locate the sources -----------------------------------------------------
repo="${BASICODE_SOURCE:-}"
if [[ -z "$repo" ]]; then
  script="${BASH_SOURCE[0]:-}"
  if [[ -n "$script" && -f "$script" ]]; then
    repo="$(cd "$(dirname "$script")/.." && pwd)"
  fi
fi

temporary=""
if [[ -z "$repo" || ! -f "$repo/src/BasiCode4.Cli/BasiCode4.Cli.csproj" ]]; then
  command -v git >/dev/null 2>&1 || fail "no BasiCode4 checkout found and git is not installed"
  temporary="$(mktemp -d)"
  trap 'rm -rf "$temporary"' EXIT
  say "Cloning ${BASICODE_REPOSITORY:-https://github.com/nodoid/basicode.git}"
  git clone --depth 1 --quiet "${BASICODE_REPOSITORY:-https://github.com/nodoid/basicode.git}" "$temporary"
  repo="$temporary"
fi

[[ -f "$repo/src/BasiCode4.Cli/BasiCode4.Cli.csproj" ]] ||
  fail "src/BasiCode4.Cli was not found in $repo"

# --- pick the runtime identifier and install location -----------------------
case "$(uname -s)" in
  Darwin)
    case "$(uname -m)" in
      arm64) rid=osx-arm64 ;;
      *) rid=osx-x64 ;;
    esac
    target="${BASICODE_HOME:-$HOME/Library/Application Support/BasiCode4}"
    ;;
  Linux)
    libc=linux
    if ls /lib/ld-musl-*.so.1 >/dev/null 2>&1; then
      libc=linux-musl
    fi
    case "$(uname -m)" in
      x86_64|amd64) rid="$libc-x64" ;;
      aarch64|arm64) rid="$libc-arm64" ;;
      armv6l|armv7l|arm) rid="$libc-arm" ;;
      *) fail "unsupported architecture: $(uname -m)" ;;
    esac
    target="${BASICODE_HOME:-${XDG_DATA_HOME:-$HOME/.local/share}/BasiCode4}"
    ;;
  MINGW*|MSYS*|CYGWIN*)
    case "${PROCESSOR_ARCHITECTURE:-AMD64}" in
      ARM64) rid=win-arm64 ;;
      x86) rid=win-x86 ;;
      *) rid=win-x64 ;;
    esac
    target="${BASICODE_HOME:-${LOCALAPPDATA:-$HOME/AppData/Local}/BasiCode4}"
    ;;
  FreeBSD)
    fail "FreeBSD has no native self-contained build; run scripts/build-freebsd.sh instead"
    ;;
  *)
    fail "unsupported operating system: $(uname -s)"
    ;;
esac

dotnet="${DOTNET:-dotnet}"
command -v "$dotnet" >/dev/null 2>&1 || fail "the .NET SDK 10 is required: https://dotnet.microsoft.com/download"

# --- publish into a staging folder, then install the single file -----------
staging="$(mktemp -d)"
trap 'rm -rf "$staging" ${temporary:+"$temporary"}' EXIT

say "Publishing the $rid CLI"
"$dotnet" publish "$repo/src/BasiCode4.Cli/BasiCode4.Cli.csproj" \
  -c Release \
  -r "$rid" \
  --self-contained true \
  -p:PublishSingleFile=true \
  -p:DebugType=None \
  -p:EnableCompressionInSingleFile=true \
  --nologo -v quiet \
  -o "$staging"

mkdir -p "$target"
install -m 755 "$staging/basicode" "$target/basicode"

say ""
"$target/basicode" version
say "Installed $target/basicode"

case ":$PATH:" in
  *":$target:"*) ;;
  *) say ""; say "Add it to PATH if you want to run it from a terminal: export PATH=\"$target:\$PATH\"" ;;
esac
say "VS Code, Visual Studio and Rider find this folder without further configuration."

# BasiCode4

BasiCode4 is a modern .NET implementation of **BASICODE-3**, the portable BASIC dialect that let
one program run on Commodore, Sinclair, Acorn, Atari, Tandy and other 1980s micros. It provides a
strict interpreter and checker, a canonical writer that keeps saved files loadable by the original
BASICODE translators, self-contained runnable files for Windows, macOS and Linux (a launcher folder
on FreeBSD), a Debug Adapter Protocol server for F5, and installers for Visual Studio, VS Code and
Rider.

```
1000 A=1000: GOTO 20: REM HELLO WORLD
1010 PRINT "HELLO, BASICODE!"
1020 GOTO 950
```

## Quick start

Requirements: .NET SDK 10 or later (the projects target `net10.0`, the version FreeBSD's ports
package also provides).

```bash
dotnet build BasiCode4.slnx -c Release
dotnet run --project src/BasiCode4.Cli -- run examples/hello.bas
dotnet run --project src/BasiCode4.Cli -- check examples/hello.bas
dotnet run --project src/BasiCode4.Cli -- format examples/hello.bas
```

Publish a standalone CLI, or build the per-platform runtimes used for runnable files:

```bash
dotnet publish src/BasiCode4.Cli -c Release -r osx-arm64 --self-contained -o dist/cli/osx-arm64
./scripts/install-cli.sh      # self-contained CLI + bundle runtime in the folder the editors search
./scripts/build-runtimes.sh   # Windows, macOS and Linux (glibc, musl, 32-bit ARM) in dist/runtimes/
./scripts/build-freebsd.sh    # framework-dependent build for FreeBSD's lang/dotnet port
./scripts/fetch-basicode-examples.sh   # 1000+ BASICODE-2/-3 programs from the broadcast archive
```

Turn a program into a runnable file (no .NET or BASICODE install needed on the target machine):

```bash
dotnet run --project src/BasiCode4.Cli -- bundle examples/hello.bas \
  --runtime dist/runtimes/osx-arm64/basicode
./examples/hello
```

## What is implemented

| Area | Status |
| --- | --- |
| BASICODE-3 statements, expressions, DATA/READ, arrays, `DEF FN` | Implemented |
| BASICODE runtime subroutines below line 1000 | Implemented except file routines 500/540/560/580 |
| Strict loader: ASCII, uppercase, 60 columns, ascending lines 1000–32767 | Implemented |
| Canonical formatter that re-saves legacy-loadable files | Implemented |
| Portability diagnostics with stable `BCxxxx` codes | Implemented |
| Debug Adapter Protocol (F5, breakpoints, stepping, variables, evaluate) | Implemented |
| Self-contained runnable files (`basicode bundle`) | Windows, macOS and Linux (x64, arm64, arm, musl); launcher folder on FreeBSD |
| VS Code extension and VSIX | `dist/BasiCode4-VSCode-1.0.0.vsix` |
| Visual Studio 2022 VSIX | `dist/BasiCode4-VisualStudio-1.0.0.vsix` |
| Rider plugin | `dist/BasiCode4-Rider-1.0.0.zip` |
| xunit tests with coverage gate | 314 tests, 98% line coverage |

## Repository layout

```
src/BasiCode4.Core      Lexer, parser, validator, formatter, interpreter, DAP server
src/BasiCode4.Cli       `basicode` command-line host
tests/BasiCode4.Tests   xunit tests and coverage settings
editors/vscode          VS Code extension source and VSIX manifest
editors/visualstudio    Visual Studio VSPackage and VSIX source
editors/rider           Rider plugin source and build script
examples                Portable sample programs
scripts                 Platform runtime build (runnable files)
docs                    Language, CLI, compatibility, debugging and architecture guides
dist                    Built installers
```

## Editors and F5

- **VS Code**: install the VSIX, then press F5 in a `.bas` file. Saving checks portability and
  writes canonical BASICODE form. See [docs/editors.md](docs/editors.md).
- **Visual Studio 2022 / 2026**: install the VSIX for file type, colouring, the built-in F5
  command (runs the active program in the BasiCode4 output pane) and **Tools > Create Runnable File
  (BASICODE)**. See [docs/editors.md](docs/editors.md).
- **Rider**: install the plugin zip from disk for syntax highlighting, F5, save-time portability
  errors and **Tools > Create Runnable File**. Set `BASICODE_CLI` if the CLI is not in the default
  per-user install or on `PATH`.

The debugger is a dependency-free DAP server (`basicode debug`). F5 stops on entry, honors
breakpoints, steps in/over/out, shows variables and arrays, and evaluates expressions while
paused. See [docs/debugging.md](docs/debugging.md).

## Legacy-safe saves

BASICODE files were exchanged as plain ASCII listings with one numbered statement per line.
BasiCode4 accepts a slightly friendlier source form when loading, but **writes only the strict
form**: 7-bit ASCII, uppercase outside strings and `REM`, at most 60 characters per physical line,
lines from 1000 to 32767 in ascending order, canonical spacing and `: ` statement separators.

`basicode format --write file.bas` performs the rewrite. The VS Code extension does it on every
save, and `basicode check` fails with exit code 1 if any construct is outside the portable subset.
See [docs/compatibility.md](docs/compatibility.md) for the exact rules and known dialect limits.

## Runnable files

`basicode bundle` copies a platform runtime and appends the formatted program, producing one
self-contained executable that starts that program. Windows, macOS and Linux runtimes are published
by `scripts/build-runtimes.sh`; each is a single file with the .NET runtime inside, so the target
machine needs no installed .NET and no BASICODE interpreter.

```bash
./scripts/build-runtimes.sh
basicode bundle examples/hello.bas --runtime dist/runtimes/win-arm64/basicode.exe -o hello.exe
basicode bundle examples/hello.bas --runtime dist/runtimes/osx-arm64/basicode -o hello
```

The output defaults to the program name next to the source (`hello.exe` for a Windows runtime).
Syntax errors stop the bundle, and `--runtime` or `BASICODE_RUNTIME` chooses the runtime. With no
runtime file, the CLI bundles itself when it was published self-contained and single-file, so the
editors — VS Code (`BASICODE: Create Runnable File`), Visual Studio (`Tools > Create Runnable File
(BASICODE)`) and Rider (`Tools > Create Runnable File`) — always build a native executable for the
platform they are running on. See [docs/cli.md](docs/cli.md#bundle).

Bundling works on the broadcast archive as it stands: **327 of 329** BASICODE-3 and **214 of 227**
BASICODE-2 programs from `scripts/fetch-basicode-examples.sh` compile, because interchange-only
rules (60-column lines, reserved runtime variable names, non-portable `GOTO` targets) do not apply
to an executable. The two remaining BASICODE-3 files are not BASICODE at all but GW-BASIC
programs using `ELSE`, `CDBL` and `STR$`; the BASICODE-2 failures have control characters, missing
`=` signs or `INPUT` variable lists.

## FreeBSD quick start

FreeBSD has no native .NET host to append a program to, so it gets a framework-dependent build that
runs on the runtime from the ports collection.

Build it on any machine with the .NET SDK, then copy the folder to the FreeBSD box:

```bash
./scripts/build-freebsd.sh
scp -r dist/runtimes/freebsd-x64 examples/hello.bas freebsd:~/basicode/
```

On FreeBSD, install the runtime once and use the launcher:

```bash
sudo pkg install dotnet
cd ~/basicode
./basicode run hello.bas
./basicode check hello.bas
```

Runnable files become a launcher folder instead of one executable, because there is no native host:

```bash
./basicode bundle hello.bas --runtime ./basicode.dll -o hello
./hello/hello
```

That folder holds the runtime files with the program appended to `basicode.dll` and a `hello` script
that starts it, so `dotnet` is the only requirement on the target machine. Re-bundling into an
existing non-empty folder is refused instead of overwriting it. OpenBSD and NetBSD have no .NET
runtime and are not supported.

## Documentation

- [Language reference](docs/language.md)
- [Command-line interface](docs/cli.md)
- [Compatibility and legacy files](docs/compatibility.md)
- [Debugging and F5](docs/debugging.md)
- [Editor installation](docs/editors.md)
- [Architecture](docs/architecture.md)
- [Building and testing](docs/testing.md)

## Building installers

```bash
./editors/package.sh          # both VSIX files
./editors/rider/build.sh      # Rider plugin (RIDER_HOME=/Applications/Rider.app/Contents)
```

The packages are written to `dist/`. The Rider build needs a local Rider installation but no
Gradle download; it compiles the Java action directly against Rider's bundled platform jars.

## License

MIT. BASICODE was originally published by the Dutch broadcasting organisation NOS; this is an
independent reimplementation of the language, not a copy of the original runtime.

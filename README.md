# BasiCode4

BasiCode4 is a modern .NET implementation of **BASICODE-3**, the portable BASIC dialect that let
one program run on Commodore, Sinclair, Acorn, Atari, Tandy and other 1980s micros. It provides a
strict interpreter and checker, a canonical writer that keeps saved files loadable by the original
BASICODE translators, a Debug Adapter Protocol server for F5, and installers for Visual Studio,
VS Code and Rider.

```
1000 A=1000: GOTO 20: REM HELLO WORLD
1010 PRINT "HELLO, BASICODE!"
1020 GOTO 950
```

## Quick start

Requirements: .NET SDK 11 (the projects target `net11.0`).

```bash
dotnet build BasiCode4.slnx -c Release
dotnet run --project src/BasiCode4.Cli -- run examples/hello.bas
dotnet run --project src/BasiCode4.Cli -- check examples/hello.bas
dotnet run --project src/BasiCode4.Cli -- format examples/hello.bas
```

Publish a standalone CLI:

```bash
dotnet publish src/BasiCode4.Cli -c Release -r osx-arm64 --self-contained -o dist/cli/osx-arm64
# linux-x64, win-x64, osx-x64 are equally valid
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
| VS Code extension and VSIX | `dist/BasiCode4-VSCode-1.0.0.vsix` |
| Visual Studio 2022 VSIX | `dist/BasiCode4-VisualStudio-1.0.0.vsix` |
| Rider plugin | `dist/BasiCode4-Rider-1.0.0.zip` |
| xunit tests with coverage gate | 264 tests, >99% line coverage |

## Repository layout

```
src/BasiCode4.Core      Lexer, parser, validator, formatter, interpreter, DAP server
src/BasiCode4.Cli       `basicode` command-line host
tests/BasiCode4.Tests   xunit tests and coverage settings
editors/vscode          VS Code extension source and VSIX manifest
editors/visualstudio    Visual Studio VSIX source and F5 setup
editors/rider           Rider plugin source and build script
examples                Portable sample programs
docs                    Language, CLI, compatibility, debugging and architecture guides
dist                    Built installers
```

## Editors and F5

- **VS Code**: install the VSIX, then press F5 in a `.bas` file. Saving checks portability and
  writes canonical BASICODE form. See [docs/editors.md](docs/editors.md).
- **Visual Studio 2022**: install the VSIX for file type and colouring; F5 is mapped to the
  `basicode` external tool as described in `editors/visualstudio/F5/README.md`.
- **Rider**: install the plugin zip from disk. F5 runs the active file and saving reports
  portability errors. Set `BASICODE_CLI` if `basicode` is not on `PATH`.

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

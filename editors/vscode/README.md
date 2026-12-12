# BasiCode4 for VS Code

BASICODE-3 language support for VS Code, backed by the BasiCode4 .NET interpreter.

## Features

- Syntax highlighting, comments (`REM`), brackets and snippets for `.bas`, `.bascode`, `.bc1`,
  `.bc2` and `.bc3` files.
- **Save-time portability checking**: every save runs `basicode check --json` and reports
  diagnostics as editor problems. Lines, keywords and variables outside the BASICODE-3 subset are
  rejected before they can make a file unloadable on a 1980s machine.
- **Canonical save**: `formatOnSave` rewrites the document in canonical 60-column BASICODE form
  (uppercase keywords, ASCII, line numbers, `: ` separators) before it is written.
- **F5 debugging**: a Debug Adapter Protocol implementation with entry stop, breakpoints, step
  in/over/out, call stack, globals, arrays and expression evaluation.
- Commands: `BASICODE: Run File`, `BASICODE: Check File`, `BASICODE: Create Runnable File`.
- **Runnable file**: `BASICODE: Create Runnable File` bundles the active program with a platform
  runtime into one self-contained executable for the machine running VS Code. Set
  `basiCode4.runtimePath` to bundle for another platform from `scripts/build-runtimes.sh`; with no
  setting the CLI uses its own single-file build, so nothing extra needs installing.

## Requirements

Install the BasiCode4 CLI with `./scripts/install-cli.sh`. It publishes a self-contained,
single-file build into the per-user folder the extension searches, and that same executable is the
runtime used by `Create Runnable File`.

The extension finds the CLI through `basiCode4.cliPath` (which may name `BasiCode4.Cli.dll` to be
run with `dotnet`), then `BASICODE_CLI`, then the per-user install (`~/Library/Application
Support/BasiCode4` on macOS, `$XDG_DATA_HOME/BasiCode4` on Linux, `%LOCALAPPDATA%\BasiCode4` on
Windows), then `basicode` on `PATH`.

## Install

From this repository:

```bash
code --install-extension dist/BasiCode4-VSCode-1.0.0.vsix
```

## F5

Press **F5** in a `.bas` file. If no launch configuration exists, VS Code offers
**BASICODE: Launch program**; accept it, and the active file is debugged.

`launch.json` properties:

| Property | Default | Meaning |
| --- | --- | --- |
| `program` | `${file}` | BASICODE source to run |
| `stopOnEntry` | `true` | Pause before the line 1000 header executes |
| `input` | `[]` | Lines consumed by `INPUT` while debugging |
| `maxSteps` | `10000000` | Statement budget for runaway programs |

Interactive `INPUT` is best used with **BASICODE: Run File**, which runs the program in an
integrated terminal. Under the debugger, provide input lines through the `input` array.

## Settings

| Setting | Default | Meaning |
| --- | --- | --- |
| `basiCode4.cliPath` | `""` | CLI executable or path to `BasiCode4.Cli.dll`; empty uses `BASICODE_CLI`, the per-user install, then `PATH` |
| `basiCode4.runtimePath` | `""` | Runtime for `Create Runnable File`; empty uses `BASICODE_RUNTIME` or the runtime beside the CLI |
| `basiCode4.checkOnSave` | `true` | Publish portability diagnostics after saving |
| `basiCode4.formatOnSave` | `true` | Canonicalise the document before saving |

Set `"files.eol": "\r\n"` for `.bas` files if you want the classic CRLF interchange form written
to disk; the language itself is line-ending agnostic when loading.

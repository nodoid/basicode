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
  runtime into one self-contained executable. Point `basiCode4.runtimePath` at a file from
  `scripts/build-runtimes.sh` (Windows, macOS or Linux).

## Requirements

Install the BasiCode4 CLI and make `basicode` available (or point `basiCode4.cliPath` at
`BasiCode4.Cli.dll`; it will be invoked with `dotnet`).

```bash
dotnet publish src/BasiCode4.Cli -c Release -o ~/.local/bin/basicode
```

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
| `basiCode4.cliPath` | `basicode` | CLI executable or path to `BasiCode4.Cli.dll` |
| `basiCode4.runtimePath` | `""` | Runtime for `Create Runnable File`; empty uses `BASICODE_RUNTIME` or the runtime beside the CLI |
| `basiCode4.checkOnSave` | `true` | Publish portability diagnostics after saving |
| `basiCode4.formatOnSave` | `true` | Canonicalise the document before saving |

Set `"files.eol": "\r\n"` for `.bas` files if you want the classic CRLF interchange form written
to disk; the language itself is line-ending agnostic when loading.

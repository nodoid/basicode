# Command-line interface

The CLI executable is `basicode` (`basicode.exe` on Windows). It is the single implementation used
by all three editor integrations, so checking and formatting are identical everywhere.

```
basicode run <file> [--max-steps N]
basicode check <file> [--json]
basicode format <file> [--write] [--eol crlf|cr|lf]
basicode bundle <file> [-o <output>] [--runtime <path>]
basicode debug [file]
basicode help
basicode version
```

## Exit codes

| Code | Meaning |
| --- | --- |
| 0 | Success, or a check with no errors |
| 1 | Load/validation errors, or formatting could not produce a portable line |
| 2 | Usage error (missing file, bad option, missing runtime, `debug` without a DAP editor) |
| 3 | BASIC runtime error |
| 4 | I/O or access error |

Warnings alone do not change the exit code.

## run

```bash
basicode run examples/hello.bas
basicode run examples/loop.bas --max-steps 100000
```

Loads and validates the program, then executes it on the console. `INPUT` reads stdin; key
routines read single keys when a terminal is attached. A runtime error prints
`Line <n>: <message>` to stderr and exits 3. The step limit guards against runaway loops; it
defaults to 10,000,000 statements.

## check

```bash
basicode check examples/data.bas
basicode check examples/data.bas --json
```

Without `--json`, prints one line per diagnostic:

```
1040:1: error BC3019: Variable 'O1' is reserved for the BASICODE runtime (names starting with O)
```

With `--json`, prints an indented JSON array. This is the contract the VS Code extension consumes:

```json
[
  {
    "line": 1040,
    "column": 1,
    "severity": "error",
    "code": "BC3018",
    "message": "'LONGNAME' is not a valid BASICODE variable name; use one letter and an optional letter or digit"
  }
]
```

`line` is the BASIC line number, not an editor line. The VS Code extension maps it to the physical
line that starts with that number. Diagnostics with no location use line 0.

## format

```bash
basicode format examples/hello.bas
basicode format examples/hello.bas --write --eol crlf
```

Writes the canonical form to stdout, or rewrites the file in place with `--write`. `--eol` selects
the line ending: `crlf` (default), `cr` or `lf`. In-place output is 7-bit ASCII, so saved programs
remain loadable by the original BASICODE translators.

Formatting is deliberately not a best-effort pretty-printer: it parses with the strict grammar and
refuses files with errors. It also refuses a line that would exceed 60 characters after
canonicalisation (`BC4001`), because silently wrapping or truncating would change the program.

## bundle

```bash
basicode bundle examples/hello.bas --runtime dist/runtimes/osx-arm64/basicode
basicode bundle examples/hello.bas --runtime dist/runtimes/win-arm64/basicode.exe -o hello.exe
```

Creates a single runnable file: a self-contained BasiCode4 runtime with the canonical form of the
program appended. Windows (`win-x64`, `win-arm64`), macOS (`osx-arm64`, `osx-x64`) and Linux
(`linux-x64`, `linux-arm64`, `linux-arm`, `linux-musl-x64`, `linux-musl-arm64`) runtimes are built by
`scripts/build-runtimes.sh` into `dist/runtimes/<rid>/`. The target machine needs neither .NET nor an
installed BasiCode4 copy. Any host can bundle for any runtime, so a macOS build machine can produce
a Windows `.exe`.

The `linux-musl-*` builds are for Alpine and other musl distributions; `linux-arm` covers 32-bit ARM
boards.

FreeBSD is supported through a framework-dependent build, because the .NET SDK ships no FreeBSD
runtime or apphost packs. `scripts/build-freebsd.sh` publishes `basicode.dll` and a `basicode`
launcher into `dist/runtimes/freebsd-x64/`; copy that folder to the machine, install the runtime
with `pkg install dotnet`, and run `./basicode run prog.bas`. OpenBSD and NetBSD have no .NET
runtime and are not supported.

Bundling against a framework-dependent runtime (a `.dll`) writes a launcher directory instead of a
single file, since there is no native host to append to:

```bash
basicode bundle prog.bas --runtime ~/basicode/basicode.dll -o dist/prog
./dist/prog/prog          # runs `dotnet .../basicode.dll` with the appended program
```

The directory holds a copy of the runtime files with the program appended to `basicode.dll` and a
launcher named after the output directory; only `dotnet` is needed on the target machine. An
existing non-empty output directory is never overwritten (`exit 2`).

- The program is loaded and validated first; errors exit 1 and no file is written.
- `--runtime` selects the runtime, otherwise `BASICODE_RUNTIME`. With neither set, the CLI looks
  for `basicode-runtime` (`basicode-runtime.exe`) next to itself and in `runtimes/<rid>/` beside
  itself, where `<rid>` is the runtime identifier of the machine running the CLI (`osx-arm64`,
  `win-x64`, `linux-arm64`, …).
- With no runtime file anywhere, the CLI bundles itself: a self-contained, single-file build already
  contains the interpreter, so `basicode bundle` needs nothing else on the machine. The editors
  install the CLI that way, which is why **Create Runnable File** in Visual Studio and Rider always
  produces a binary for the platform they are running on. A framework-dependent build (a plain
  `dotnet publish` without `-r`) falls back to the launcher directory described above.
- `-o`/`--output` sets the destination; the default is the program name beside the source, with
  `.exe` when the runtime is a Windows executable.
- Interchange-only and link-time rules do not stop a bundle, because the result runs here instead
  of travelling as a tape file. Long lines (60 columns), lowercase source, empty numbered lines,
  more than two array dimensions, reserved runtime variable names (`BC3019`), non-portable `GOTO`
  targets (`BC3022`), and jumps or `GOSUB`s to a target that does not exist (`BC3020`, `BC3021`)
  are reported as warnings; a missing target only fails if that path is executed. The embedded
  program is not re-checked for line length at startup. Syntax and charset errors still stop the
  bundle, and `check`/`format` keep the full strict rule set for saved files.
- Listing-only forms that cannot change execution are read rather than rejected. A machine's `#`
  or `!` precision marker is dropped, so `SR#=36525!` is read as `SR=36525`; a ruler line of `#`
  between sections and a machine-code command such as `*GDUMP` are kept as comments, with a
  warning. `check` and `format` still emit plain BASICODE names and numbers, so a saved file loads
  in a classic translator.

Against the broadcast archive this bundles **327 of 329** BASICODE-3 programs and **214 of 227**
BASICODE-2 programs (`scripts/fetch-basicode-examples.sh`). The two remaining BASICODE-3 files are
GW-BASIC programs (`ELSE`, `CDBL`, `STR$`), not BASICODE; the BASICODE-2 failures have control
characters, stray `.` tokens, missing `=` signs and `INPUT` variable lists. To see which ones fail on
your copy:

```bash
for f in $(find examples/basicode -iname '*.bc3'); do
  basicode bundle "$f" -o /tmp/probe.bin >/dev/null || echo "$f"
done
```
- The output is made executable on macOS. Arguments passed to the bundled file are ignored.

A bundled executable runs its embedded program immediately, so `basicode bundle` must not be used
as the runtime for another bundle.

## debug

```bash
basicode debug path/to/program.bas
```

Runs a Debug Adapter Protocol server over stdin/stdout. This command is started by the VS Code
extension; it is not useful interactively. The optional file is the default program when the
`launch` request omits `program`. See [debugging.md](debugging.md).

## Diagnostics

| Prefix | Area |
| --- | --- |
| `BC1xxx` | Lexing and parsing (characters, strings, expressions, syntax) |
| `BC2xxx` | File and interchange rules (ASCII, tabs, line numbers, order, length) |
| `BC3xxx` | Portability and cross-reference rules (header, variables, targets, limits) |
| `BC4xxx` | Formatter restrictions (canonical line too long) |

Common checks:

- `BC2002` non-ASCII byte or character.
- `BC2003` physical line longer than 60 characters.
- `BC2008` lowercase outside strings and comments.
- `BC3003` program does not start at line 1000.
- `BC3004` line 1000 is not `A=...: GOTO 20: REM ...`.
- `BC3010` more than two array dimensions.
- `BC3018` invalid variable name.
- `BC3019` reserved runtime variable name.
- `BC3020` jump to a missing program line.
- `BC3021` `GOSUB` to an unknown runtime routine; 20 and 950, the initialisation and end entries,
  are allowed.
- `BC3022` `GOTO` below 1000 other than 20 or 950.

## Examples

```bash
dotnet run --project src/BasiCode4.Cli -- run examples/hello.bas
dotnet run --project src/BasiCode4.Cli -- check examples/data.bas
dotnet run --project src/BasiCode4.Cli -- format examples/bascoder.bas --write
dotnet run --project src/BasiCode4.Cli -- bundle examples/hello.bas \
  --runtime dist/runtimes/osx-arm64/basicode
```

The shortest install is the script, which works out the platform, publishes into the per-user
folder the editors search and prints the path:

```bash
./scripts/install-cli.sh
```

To publish it yourself, use the machine's runtime identifier:

```bash
dotnet publish src/BasiCode4.Cli -c Release -r osx-arm64 --self-contained \
  -p:PublishSingleFile=true -o "$HOME/.local/share/BasiCode4"
```

`BasiCode4.Cli.csproj` sets `AssemblyName` to `basicode`, so the publish directory contains the
executable directly. Use `osx-x64`, `linux-x64`, `linux-arm64`, `win-x64` or `win-arm64` to match
the machine (`basicode.exe` on Windows). That single file is both the CLI and the runtime used by
`basicode bundle`, so **Create Runnable File** works in every editor without an extra download.

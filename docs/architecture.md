# Architecture

BasiCode4 separates the portable language from its hosts. The core has no console, editor or
process dependencies; the CLI, the DAP server and the tests all drive the same library.

```
                 +-------------------+
  .bas file ---> | BasicSource.Load  |
                 |  Lexer -> Parser  |
                 |  ProgramValidator |
                 +---------+---------+
                           |
                 BasicProgram (AST + DATA)
                    /      |       \
            Formatter  Interpreter  DAP DebugSession
                |          |             |
          canonical    ITerminal     DAP over stdio
            .bas       console/string     |
                                      editors (F5)
```

## Projects

| Project | Target | Responsibility |
| --- | --- | --- |
| `src/BasiCode4.Core` | `net10.0` | language, file format, interpreter, debugger |
| `src/BasiCode4.Cli` | `net10.0` | `basicode` executable; parsing arguments and wiring streams |
| `tests/BasiCode4.Tests` | `net10.0` | xunit tests, coverlet coverage gate |

The solution is `BasiCode4.slnx` (the XML solution format supported by current .NET SDKs and
Rider). `Directory.Build.props` sets shared language settings.

## Front end

**Lexer** (`Lexer.cs`) tokenises one line at a time. `REM` and `DATA` switch to raw-text tokens so
their contents are not parsed as code. It recognises keywords, one- or two-character identifiers
with an optional `$`, decimal numbers and the operator set.

**Parser** (`Parser.cs`) is a hand-written recursive-descent parser for statements and expressions.
It builds immutable records from `Ast.cs`. `IF ... THEN` has two forms: a line-number target or an
inline statement list; there is no `ELSE`. Parsing is per physical line, which preserves the
source line number for diagnostics.

**BasicSource** (`BasicSource.cs`) owns the interchange rules: BOM, ASCII, tabs, line numbering,
order, 60-column limit, uppercase check, duplicate detection and DATA collection. It returns a
`LoadResult` containing the program and diagnostics. It never executes code.

**ProgramValidator** (`Validator.cs`) handles rules the parser cannot: header shape, line 1000,
variable names and reserved names, array dimensions, DIM bounds, jump targets, runtime subroutine
numbers, `DEF FN` naming, string length and portability warnings.

**Formatter** (`Formatter.cs`) walks the AST and writes canonical text. Expression precedence is
re-derived so parentheses are minimal but semantics-preserving. It reports `BC4001` rather than
emitting a line that would break the 60-column contract.

## Interpreter

`Interpreter` compiles the statement tree into a flat `CodeItem` list. Each item records its BASIC
line and statement index; inline `IF` bodies are compiled immediately after their parent and the
parent stores a `BodyEnd` boundary.

Execution is a program counter loop with these structures:

- `_variables` — string/number values keyed by name plus `$` for strings;
- `_arrays` — `BasicArray`, zero-based rectangular arrays with bounds checks;
- `_functions` — `DEF FN` definitions, evaluated with a temporary parameter binding;
- `_callStack` — `GOSUB` frames with caller line and return index;
- `_loops` — active `FOR` frames, matched by `NEXT`;
- `_data`, `_dataPointer` — flattened `DATA` values and `READ` position.

Lines below 1000 are dispatched to `CallRuntime`, not executed as code. `GOTO 20` calls
`InitializeRuntime`, preserves `A`, resets state and continues at 1010; `GOTO 950` ends the run.
The statement budget (`InterpreterOptions.MaxSteps`) and call-depth limit protect the host.

`ITerminal` abstracts screen, keyboard, printer and sound. `ConsoleTerminal` maps to
`System.Console`; `StringTerminal` is used by tests; the debugger supplies an `EventTerminal`
that forwards output to DAP events and consumes scripted input.

## Runnable files

`ProgramBundle` writes `[runtime][program UTF-8][marker][Int64 length]` and reads the trailer from
the end, so a bundled executable is an ordinary self-contained .NET single-file app plus data.
Appending is safe because the single-file host locates its own bundle through offsets, not EOF
(verified on macOS arm64 and Windows arm64). `scripts/build-runtimes.sh` publishes a self-contained
single-file runtime per RID; bundling is only file concatenation, so any platform can produce a
runnable file for any other supported runtime.

## Debugger

`DapServer` reads `Content-Length` framed JSON from a stream and writes responses/events under a
lock. `DebugSession` owns a background interpreter thread and a monitor lock. Before every
statement the interpreter calls `IExecutionHook.BeforeStatement`; the session decides whether to
pause for entry, breakpoint, step or pause request, then blocks on the monitor until a resume
request arrives.

The session maintains physical-to-BASIC line maps for editor breakpoints and stack traces, and
exposes variables and arrays through DAP scopes. `EvaluateExpression` reuses the parser by
synthesising `X = <expression>` and evaluating the right-hand side in the paused environment.

## CLI and hosts

`CliApp.Run` takes explicit `TextReader`/`TextWriter`/streams, so every command is testable without
a process. `Program.cs` forwards `Console` streams and the exit code, except when the running
executable carries an embedded program: `ProgramBundle` reads a program appended by
`basicode bundle` from the native host or, in a framework-dependent build, from the entry assembly,
and `CliApp.RunBundled` runs it. Bundling against a framework-dependent runtime writes a directory
of runtime files plus a launcher script, because there is no native host to append to. `debug` requires stream arguments because a
console cannot carry DAP framing reliably.

The VS Code extension is plain CommonJS (`editors/vscode/extension.js`): it registers language
features, on-save formatting/checking, commands and a `DebugAdapterExecutable` descriptor. The
Visual Studio extension pairs declarative TextMate registration with a small `AsyncPackage`: a
`.vsct` command table adds the Tools button and the text-editor F5 binding, and the package runs
the CLI and writes to an output pane. The Rider plugin is a Java lexer, syntax highlighter, colour
settings page and actions compiled against the local IDE platform jars; it invokes the CLI for run
and save checking.

## Design choices

- **Strict core, forgiving edges.** The loader accepts BOM/line-ending variations; the writer and
  checker enforce the legacy contract. Editors can be convenient without producing unportable
  files.
- **No runtime dependencies in the core.** DAP framing JSON is handled with `System.Text.Json.Nodes`
  directly, and the terminal interface avoids a console dependency in tests.
- **Source of truth is the file.** Editor integrations call the CLI rather than reimplementing the
  grammar, so VS Code, Visual Studio, Rider and CI agree on diagnostics.
- **Explicit unsupported features.** File routines fail loudly; unsupported DAP requests fail with
  a normal error response rather than pretending to succeed.

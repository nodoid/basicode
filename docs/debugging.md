# Debugging and F5

F5 in VS Code and Rider starts the BasiCode4 Debug Adapter. The adapter is a dependency-free
implementation of the Debug Adapter Protocol (DAP) over stdin/stdout, launched with:

```bash
basicode debug [program.bas]
```

Visual Studio does not host the DAP adapter. Its extension installs a VSPackage whose F5 command
runs `basicode run` and streams the output into the **BasiCode4** pane; see
[editors.md](editors.md#visual-studio-2022-and-2026).

## Launch configuration

VS Code writes this on first F5; Rider's action uses the same command line.

```json
{
  "type": "basicode",
  "request": "launch",
  "name": "Run BASICODE program",
  "program": "${file}",
  "stopOnEntry": true,
  "input": [],
  "maxSteps": 10000000
}
```

| Field | Default | Meaning |
| --- | --- | --- |
| `program` | active file / adapter's file argument | Path to the `.bas` source |
| `stopOnEntry` | `true` | Stop before the first statement (line 1000) |
| `input` | `[]` | Lines returned by `INPUT` while debugging |
| `maxSteps` | `10000000` | Statement budget before a runaway error |

The program is loaded and validated before execution. A file with errors fails the launch with
the diagnostics in the error message; fix them with `basicode check`.

## What F5 does

1. The editor starts `basicode debug`.
2. The adapter sends `initialize` capabilities and receives `launch`.
3. It parses the file, creates an interpreter with a debug hook, and sends `initialized`.
4. The editor sets breakpoints and sends `configurationDone`.
5. Execution starts on a background thread. The hook pauses before each statement when it hits
   the entry stop, a breakpoint, a pause request or a step condition.

The DAP thread handles requests while the interpreter thread is blocked, so stepping and variable
inspection stay responsive.

## Breakpoints

Breakpoints use **physical editor lines**, because that is what VS Code and Rider send. The
adapter builds a bidirectional map between physical lines and BASIC line numbers using the order
of program lines. A breakpoint on the physical line that begins with `1020` stops before the first
statement of BASIC line 1020.

Breakpoints on blank lines or comment-only lines are accepted but map to no BASIC line, so they
never fire. Every returned breakpoint is currently reported as verified; the mapping is applied
when execution reaches the line.

## Stepping and stack

| Request | Behaviour |
| --- | --- |
| `continue` | run to the next breakpoint, pause request or program end |
| `next` | step over: stop at the same or shallower call depth |
| `stepIn` | stop at the next statement, including inside a `GOSUB` |
| `stepOut` | stop after returning to a shallower call depth |
| `pause` | stop at the next statement |

The call stack shows the current BASIC line followed by each active `GOSUB`, innermost last, with
the caller's line. `RETURN` pops the stack.

## Variables

Two scopes are exposed:

- **Variables** — all numeric and string variables, sorted by name.
- **Arrays** — one entry per array, expandable to its elements (up to 500 per request).

Values use BASICODE spelling: strings are quoted, numbers use the interpreter's compact number
format. Array element names include their indices, for example `A(1,2)`.

`evaluate` parses an expression in the current environment. Hover evaluation is advertised through
`supportsEvaluateForHovers`, and the editor's watch/repl can use the same request. Evaluation is
only valid while paused; other times it returns an error response.

## Input and output

`PRINT` and runtime output are sent as DAP `output` events (`stdout`); runtime errors use
`stderr`. `INPUT` consumes the `input` array in order. Once it is empty, `INPUT` receives an empty
string. Key routines return an empty key because the debug terminal has no keyboard.

For genuinely interactive programs, use **BASICODE: Run File** (VS Code) or `basicode run`. The
integrated terminal supplies real stdin and single-key input.

## Termination

The adapter emits `exited` with code 0 on normal completion or 1 after a runtime error, then
`terminated`. `disconnect` and `terminate` stop the interpreter thread. A `DebugAbortException`
unwinds execution when the editor detaches, so no background thread is left running.

## DAP requests supported

`initialize`, `launch`, `configurationDone`, `setBreakpoints`, `setExceptionBreakpoints`,
`setFunctionBreakpoints`, `threads`, `stackTrace`, `scopes`, `variables`, `continue`, `next`,
`stepIn`, `stepOut`, `pause`, `evaluate`, `loadedSources`, `disconnect`, `terminate`.

Unsupported requests receive a normal failed DAP response. The server advertises no exception
filters and no reverse stepping.

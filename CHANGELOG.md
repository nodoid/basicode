# Changelog

## 1.0.0 — release notes

The first public release of BasiCode4: a BASICODE-3 interpreter, debugger and editor integration.

### What ships

- `basicode` CLI: `run`, `check`, `format`, `bundle`, `debug`, `install`, `version`.
- The machine-independent runtime below line 1000, implemented in the interpreter, so the original
  archive programs run with `GOSUB 20` / `GOSUB 950`.
- A dependency-free Debug Adapter Protocol server on stdin/stdout, used by VS Code and Rider.
- Editor packages: `dist/BasiCode4-VSCode-1.0.0.vsix`, `dist/BasiCode4-VisualStudio-1.0.0.vsix`,
  `dist/BasiCode4-Rider-1.0.0.zip`.

### Broadcast archive

- **327 of 329** BASICODE-3 and **216 of 227** BASICODE-2 programs from the broadcast archive now
  bundle. The two remaining BASICODE-3 files are GW-BASIC programs (`ELSE`, `CDBL`, `STR$`), not
  BASICODE.
- Compact listings load as broadcasters wrote them: `GOTO20`, `IFIN=74THEN1070`,
  `GOSUB100PRINT"X"`, `PRINT B$; GOSUB 100`, `NEXT J, I`, `RIGHT$(A$)`.
- Listings carry machine artefacts that cannot change a result: `SR#`/`36525!` precision markers
  are dropped, a ruler line of `#` and `*GDUMP`-style commands become comments.
- Bundling treats interchange-only and link-time diagnostics as warnings: 60-column lines,
  lowercase source, empty numbered lines, reserved runtime names, non-portable `GOTO` targets,
  missing jump targets, more than two array dimensions. A bundled program no longer repeats those
  diagnostics when it starts.

### Language

- `IF ... THEN ... ELSE ...` and `THEN <line> ELSE <line>` load and run. `ELSE` is not portable, so
  `format` reports `BC4002` instead of writing a file classic interpreters cannot read.
- `INPUT U, M, S$` reads one line and splits it on commas; a lone string variable still takes the
  whole line.

### Editors and breakpoints

- VS Code: gutter breakpoints, F5 entry stop, step controls, Variables and Watch, Debug Console.
- Visual Studio 2026: F9 or **Tools > Toggle BASICODE Breakpoint**, breakpoints stored in
  `%LOCALAPPDATA%\BasiCode4\breakpoints.json`, `BASICODE: paused at line 2 (breakpoint)` in the
  BASICODE pane, F10/F11/Shift+F11 stepping.
- Rider: a `BASICODE` run configuration type backs the IDE's own Run and Debug actions — the
  gutter icon, the toolbar buttons and `F5`/`Shift+F9` — and the configuration is selected when a
  program opens. Run launches the host-platform CLI (`basicode`, `basicode.exe` on Windows); Debug
  starts the same program through the DAP adapter. **Tools > Toggle BASICODE Breakpoint** sets a
  breakpoint without depending on Rider's breakpoint heuristics.
- Rider debugging is verified in the IDE: the session pauses on a breakpoint at line 1000, the
  Variables tree lists `A`, `HG`, `HO`, `IN`, `IN$` and `VE`, and step over moves the editor to the
  next BASIC line.

### Tests

- 318 xunit tests, 98% line, 94.7% branch, 99.7% method coverage, with a 90% gate.

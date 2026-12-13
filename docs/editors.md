# Editor installation

All three integrations call the same `basicode` CLI and use it as the bundling runtime. The quickest
install is the script, which publishes the right build for this machine into the folder the editors
search (`scripts/install-cli.ps1` on Windows):

```bash
./scripts/install-cli.sh
```

Or publish it yourself, self-contained and single-file, for the machine's platform:

```bash
dotnet publish src/BasiCode4.Cli -c Release -r osx-arm64 --self-contained \
  -p:PublishSingleFile=true -o "$HOME/Library/Application Support/BasiCode4"
```

On Windows:

```powershell
dotnet publish src/BasiCode4.Cli -c Release -r win-x64 --self-contained `
  -p:PublishSingleFile=true -o "$env:LOCALAPPDATA\BasiCode4"
$env:PATH += ";$env:LOCALAPPDATA\BasiCode4"
```

Use `osx-x64`, `linux-x64`, `linux-arm64`, `win-arm64` instead of `osx-arm64`/`win-x64` to match the
machine. That single file is the CLI and the runtime that **Create Runnable File** bundles with, so
no separate runtime download is needed and the output always targets the platform the editor runs
on. Verify with `basicode version`. If the executable is not in the per-user location or on `PATH`,
point the integration at it using the setting or environment variable described below.

## VS Code

Build the installer from the repository:

```bash
./editors/package.sh
code --install-extension dist/BasiCode4-VSCode-1.0.0.vsix
```

Or install from the Extensions view: **… > Install from VSIX…**.

Settings:

| Setting | Default | Meaning |
| --- | --- | --- |
| `basiCode4.cliPath` | `""` | Executable, or a path to `BasiCode4.Cli.dll` (run with `dotnet`); empty uses `BASICODE_CLI`, the per-user install, then `basicode` on `PATH` |
| `basiCode4.runtimePath` | `""` | Runtime used by `BASICODE: Create Runnable File` |
| `basiCode4.checkOnSave` | `true` | Publish diagnostics after each save |
| `basiCode4.formatOnSave` | `true` | Canonicalise before writing |

On save, the extension formats the in-memory document in a temporary file using
`format --eol crlf`, replaces the document text, then runs `check --json`. Diagnostics are mapped
from BASIC line numbers to the physical editor lines that start with them. The file therefore
reaches disk in canonical, legacy-loadable form before checking runs.

F5 starts `basicode debug` through the `basicode` debugger type. The first F5 can create a launch
configuration with the active file. Commands `BASICODE: Run File`, `BASICODE: Check File` and
`BASICODE: Create Runnable File` are also available in the Command Palette.

`BASICODE: Create Runnable File` saves the document and runs `basicode bundle`, writing a
self-contained executable for the host platform next to the source (`.exe` on Windows). Select the
runtime with `basiCode4.runtimePath`; with no setting the CLI uses `BASICODE_RUNTIME`, a
`basicode-runtime` file beside itself, or — as installed here — its own single-file build. A
notification reports the output file and offers to reveal it. Broadcast archive programs that only
break interchange rules (lines over 60 characters, reserved runtime variable names, non-portable
`GOTO` targets) still bundle, so the archive's own `.bc1`, `.bc2` and `.bc3` files can be turned
into runnables.

## Visual Studio 2022 and 2026

```powershell
Start-Process dist\BasiCode4-VisualStudio-1.0.0.vsix
```

The VSIX contains a compiled VSPackage plus the TextMate language assets. It registers
`.bas`, `.bascode`, `.bc1`, `.bc2` and `.bc3` (the last three are the broadcast archive's names),
loads the grammar and language configuration, adds the `BASICODE` language name
and installs **Tools > Run BASICODE File**.

The extension colours the editor with the same token categories as the Rider plugin: line numbers,
keywords, built-in functions, variables, numbers, strings, comments, operators and punctuation.
A native MEF classifier does the work, so the colours follow the active Visual Studio theme
(numbers use the Rider blue, `#6897BB`). Supported products are Visual Studio 2022 and 2026,
Community, Professional and Enterprise, on x64 and ARM64 installations.

Press **F5** while a BASICODE file is the active document. The command saves the file, runs
`basicode run "<file>"` from the file's directory, and streams standard output, standard error and
the exit code into the **BasiCode4** output pane. The command is hidden while any other file type
is active, so F5 keeps its usual meaning in every other editor.

The CLI is resolved in this order: the `BASICODE_CLI` environment variable, then
`%LOCALAPPDATA%\BasiCode4\basicode.exe`, then `basicode` on `PATH`. When none is found, a message
box names the value that was tried.

**Tools > Create Runnable File (BASICODE)** saves the active file and runs `basicode bundle` on it,
producing a Windows executable next to the program. The runtime is the CLI's own self-contained
build, a `basicode-runtime.exe` beside it, or the one named by `BASICODE_RUNTIME`. The command
output goes to the **BasiCode4** pane and the exit status to the status bar. A failed bundle adds
its diagnostics to the pane; only a missing CLI raises a dialog.

Because the extension contains a VSPackage, its VSIX is built on Windows with MSBuild:

```powershell
./editors/visualstudio/build.sh
```

`editors/package.sh` calls that script as well; on macOS it prints a note and leaves the checked-in
installer untouched.

Interactive programs should be started in a terminal; the output pane is not an interactive stdin.
Troubleshooting and shortcut changes are covered in `editors/visualstudio/F5/README.md`.

## Rider

Build the plugin against your installed Rider:

```bash
RIDER_HOME=/Applications/Rider.app/Contents ./editors/rider/build.sh
```

Then **Settings > Plugins > ⚙ > Install Plugin from Disk…** and choose
`dist/BasiCode4-Rider-1.0.0.zip`. Restart Rider.

The plugin provides:

- the `BASICODE` file type for `.bas`, `.bascode`, `.bc1`, `.bc2` and `.bc3`;
- syntax highlighting for line numbers, keywords, built-in functions, variables, numbers, strings,
  `REM` comments, operators and punctuation. Colours are editable under
  **Settings > Editor > Color Scheme > BASICODE**;
- a `BASICODE` run configuration, which gives a program the IDE's Run and Debug actions: the green
  run marker in the gutter, the toolbar buttons, and the selected configuration in the run widget.
  Run executes the host-platform CLI (`basicode`, or `basicode.exe` on Windows) in the Run tool
  window; Debug starts the same program through the adapter. The configuration is created and
  selected when a BASICODE file opens, so no setup step is needed;
- **Tools > Run BASICODE File** and the `F5` shortcut for the active program, with output in a
  dialog (the action is enabled only for BASICODE files);
- **Tools > Create Runnable File**, which runs `basicode bundle` on the active program and writes a
  self-contained executable next to it, so no CLI or .NET install is needed to run it;
- **Tools > Debug BASICODE File** (`Shift+F9`) or the Debug button, which starts `basicode debug`
  and talks DAP to it. Breakpoints are sent with `setBreakpoints`, program output appears in the
  **BASICODE: <file>** console, and `continue`, `next`, `stepIn` and `stepOut` are forwarded. The
  session stops at the first breakpoint (`stopOnEntry` is off for Rider); starting it without a
  breakpoint runs the program to completion. **Tools > Toggle BASICODE Breakpoint** sets a
  breakpoint directly through `XBreakpointManager`, which is what the plugin does when Rider's own
  Toggle Breakpoint action refuses a non-.NET file. Verified in the IDE: a session pauses at line
  1000, the Variables tree lists the machine-independent registers, and step over moves the editor
  to the next BASIC line;
- save-time `basicode check`; failures appear as a **BASICODE portability check** notification.

The plugin finds the CLI in this order: the `BASICODE_CLI` environment variable, the per-user
install (`%LOCALAPPDATA%\BasiCode4\basicode.exe` on Windows, `~/Library/Application
Support/BasiCode4/basicode` on macOS, `$XDG_DATA_HOME/BasiCode4/basicode` or
`~/.local/share/BasiCode4/basicode` on Linux), then `basicode` on `PATH`. Restart Rider after
changing `BASICODE_CLI`. Bundling uses the runtime named by `BASICODE_RUNTIME`, otherwise a
`basicode-runtime[.exe]` beside the CLI, otherwise the CLI's own single-file build, so
**Tools > Create Runnable File** produces a native executable for the platform Rider runs on. The
plugin is compiled directly against Rider's bundled platform jars, so it needs no Gradle download;
rebuild it after a major Rider upgrade if the platform API changes.

## Visual Studio Code debugging

F5 uses the standard DAP UI: breakpoints in the gutter, step controls, Variables and Watch views,
and the Debug Console. See [debugging.md](debugging.md). For interactive programs, use the
**BASICODE: Run File** command, which opens an integrated terminal and runs `basicode run`.

## Breakpoints

| Editor | Set a breakpoint | Stop |
| --- | --- | --- |
| VS Code | `F9`, the gutter dot, or **Run > Toggle Breakpoint** | paused in the gutter, Variables and Watch populated, Debug Console usable |
| Visual Studio | `F9`, **Tools > Toggle BASICODE Breakpoint** (command `ToggleBASICODEBreakpoint`) | the BASICODE output pane shows `BASICODE: paused at line 1010 (breakpoint)` |
| Rider | **Tools > Toggle BASICODE Breakpoint** on the line (the plugin's own action, so it does not depend on Rider deciding which debugger owns the file) | **Tools > Debug BASICODE File** (`Shift+F9`) starts the session; the breakpoints set before the session starts are sent to the adapter |

VS Code sends `setBreakpoints` over DAP when the session starts, so a breakpoint added while
paused takes effect on the next `continue`. Visual Studio has no DAP host, so the package keeps its
own store in `%LOCALAPPDATA%\BasiCode4\breakpoints.json`, keyed by the full file path; **Run
BASICODE File** reads that file for the program and logs `BASICODE: breakpoints at line 2` before
running. Breakpoints there are toggled per editor line, stored as physical lines, and cleared by
toggling the same line again.

Breakpoints are physical editor lines, as documented in [debugging.md](debugging.md#breakpoints);
a breakpoint on a blank or comment-only line is accepted but never fires. `F10` steps over,
`F11` steps into and `Shift+F11` steps out in both IDEs.

## Installer contents

| Package | Contents |
| --- | --- |
| `BasiCode4-VSCode-1.0.0.vsix` | `extension/package.json`, `extension.js`, grammar, snippets, language configuration, README, changelog |
| `BasiCode4-VisualStudio-1.0.0.vsix` | VSIX manifest, VSPackage with the F5 and Create Runnable File commands, generated pkgdef, `languages.pkgdef`, TextMate grammar, language configuration, README |
| `BasiCode4-Rider-1.0.0.zip` | `BasiCode4/lib/BasiCode4Rider.jar` with `META-INF/plugin.xml`, the lexer/highlighter, colour settings page and compiled actions |

The VSIX and plugin are unsigned. Windows and macOS may warn about unsigned extensions; verify the
files were built from this repository before installing.

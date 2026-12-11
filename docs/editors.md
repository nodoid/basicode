# Editor installation

All three integrations call the same `basicode` CLI. Install and publish it first:

```bash
dotnet publish src/BasiCode4.Cli -c Release -o "$HOME/.local/bin/basicode"
```

On Windows:

```powershell
dotnet publish src/BasiCode4.Cli -c Release -o "$env:LOCALAPPDATA\BasiCode4"
$env:PATH += ";$env:LOCALAPPDATA\BasiCode4"
```

Verify with `basicode version`. If the executable is not on `PATH`, point the integration at it
using the setting or environment variable described below.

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
| `basiCode4.cliPath` | `basicode` | Executable, or a path to `BasiCode4.Cli.dll` (run with `dotnet`) |
| `basiCode4.checkOnSave` | `true` | Publish diagnostics after each save |
| `basiCode4.formatOnSave` | `true` | Canonicalise before writing |

On save, the extension formats the in-memory document in a temporary file using
`format --eol crlf`, replaces the document text, then runs `check --json`. Diagnostics are mapped
from BASIC line numbers to the physical editor lines that start with them. The file therefore
reaches disk in canonical, legacy-loadable form before checking runs.

F5 starts `basicode debug` through the `basicode` debugger type. The first F5 can create a launch
configuration with the active file. Commands `BASICODE: Run File` and `BASICODE: Check File` are
also available in the Command Palette.

## Visual Studio 2022

```powershell
Start-Process dist\BasiCode4-VisualStudio-1.0.0.vsix
```

The VSIX is a code-free language extension. It registers `.bas`/`.bascode`, loads the TextMate
grammar and language configuration, and adds the `BASICODE` language name. Supported products are
Visual Studio 2022 Community, Professional and Enterprise (17.x) and Visual Studio 2026 (18.x).
The package was installed successfully on both Community editions in the Parallels test VM.

F5 is provided by the BasiCode4 external tool rather than a compiled VSPackage:

1. **Tools > External Tools…**, configure slot 1 with command `basicode.exe`, arguments
   `run "$(ItemPath)"`, initial directory `$(ItemDir)`, and tick **Use Output window**.
2. **Tools > Options > Environment > Keyboard**, bind `Tools.ExternalCommand1` to `F5` in the
   **Text Editor** scope.
3. Export the binding with **Tools > Import and Export Settings** if you want to share it.

Interactive programs should be started in a terminal; the Output window has no stdin. The full
walkthrough is in `editors/visualstudio/F5/README.md`.

## Rider

Build the plugin against your installed Rider:

```bash
RIDER_HOME=/Applications/Rider.app/Contents ./editors/rider/build.sh
```

Then **Settings > Plugins > ⚙ > Install Plugin from Disk…** and choose
`dist/BasiCode4-Rider-1.0.0.zip`. Restart Rider.

The plugin provides:

- the `BASICODE` file type for `.bas` and `.bascode`;
- **Tools > Run BASICODE File** and the `F5` shortcut for the active program, with output in a
  dialog (the action is enabled only for BASICODE files);
- save-time `basicode check`; failures appear as a **BASICODE portability check** notification.

The plugin invokes `basicode` from `PATH`. Set the `BASICODE_CLI` environment variable to an
absolute executable path if your CLI lives elsewhere, then restart Rider. The plugin is compiled
directly against Rider's bundled platform jars, so it needs no Gradle download; rebuild it after a
major Rider upgrade if the platform API changes.

## Visual Studio Code debugging

F5 uses the standard DAP UI: breakpoints in the gutter, step controls, Variables and Watch views,
and the Debug Console. See [debugging.md](debugging.md). For interactive programs, use the
**BASICODE: Run File** command, which opens an integrated terminal and runs `basicode run`.

## Installer contents

| Package | Contents |
| --- | --- |
| `BasiCode4-VSCode-1.0.0.vsix` | `extension/package.json`, `extension.js`, grammar, snippets, language configuration, README, changelog |
| `BasiCode4-VisualStudio-1.0.0.vsix` | VSIX manifest, `languages.pkgdef`, TextMate grammar, language configuration, F5 guide |
| `BasiCode4-Rider-1.0.0.zip` | `BasiCode4/lib/BasiCode4Rider.jar` with `META-INF/plugin.xml` and compiled actions |

The VSIX and plugin are unsigned. Windows and macOS may warn about unsigned extensions; verify the
files were built from this repository before installing.

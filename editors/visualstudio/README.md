# BasiCode4 for Visual Studio 2022 and 2026

A Visual Studio extension for BASICODE-3: it registers `.bas`, `.bascode`, `.bc1`, `.bc2` and
`.bc3` files (the archive's own extensions), colourises
them with the shared TextMate grammar, and adds a native **F5** command that runs the active
program through the BasiCode4 CLI.

## Install

```powershell
dist\BasiCode4-VisualStudio-1.0.0.vsix
```

or double-click the `.vsix` file. Supported products: Visual Studio 2022 and 2026, Community,
Professional and Enterprise, in both x64 and ARM64 installations.

## What it registers

- `.bas`, `.bascode`, `.bc1`, `.bc2` and `.bc3` file extensions.
- The `BASICODE` TextMate language, grammar and language configuration.
- `REM` comments, bracket pairs, auto-closing quotes and snippets.
- **Tools > Run BASICODE File**, bound to **F5** in the text editor.
- **Tools > Create Runnable File (BASICODE)**, which writes a Windows executable for the active
  program next to it.

## F5

With a BASICODE file active, press **F5**. The extension:

1. saves the document if it has unsaved changes;
2. runs `basicode run "<file>"` from the file's directory;
3. streams standard output and standard error into the **BasiCode4** output pane, followed by
   `BASICODE: exit code N`.

The command is hidden while a non-BASICODE document is active, so F5 keeps its usual meaning in
every other editor. If the CLI cannot be started, a message box shows the path that was tried.

The CLI is resolved as:

1. the `BASICODE_CLI` environment variable;
2. `%LOCALAPPDATA%\BasiCode4\basicode.exe`;
3. `basicode` on `PATH`.

Publish it self-contained and single-file so the same executable is also the runtime that
**Create Runnable File** appends the program to:

```powershell
dotnet publish src\BasiCode4.Cli -c Release -r win-x64 --self-contained `
  -p:PublishSingleFile=true -o "$env:LOCALAPPDATA\BasiCode4"
```

Interactive `INPUT` programs need a terminal; the output pane is not an interactive stdin.

## Build

The VSIX contains a compiled VSPackage, so it must be built on Windows with MSBuild:

```powershell
./editors/visualstudio/build.sh
```

The script finds MSBuild in the standard Visual Studio 2022 locations or honours `MSBUILD`, then
writes `dist/BasiCode4-VisualStudio-1.0.0.vsix`. It restores `Microsoft.VisualStudio.SDK`,
`Microsoft.VSSDK.BuildTools` and the .NET Framework reference assemblies from nuget.org, so no
Visual Studio workload needs to be installed beyond the build tools.

On macOS `editors/package.sh` still builds the VS Code VSIX, prints a note for this one and leaves
the checked-in installer in place.

## Layout

| File | Purpose |
| --- | --- |
| `BasiCode4.VisualStudio.csproj` | VSPackage project and VSIX packaging settings |
| `BasiCode4Package.cs` | Package, command, output pane and CLI launch |
| `BasiCode4.vsct` | Tools menu button and the text-editor F5 key binding |
| `source.extension.vsixmanifest` | VSIX identity, installation targets and assets |
| `languages.pkgdef` | TextMate repository, language config and file extension registration |
| `Grammars/basicode.tmLanguage.json` | TextMate grammar shared with the VS Code extension |
| `language-configuration.json` | Comments, brackets and auto-closing pairs |

When the grammar changes, update `editors/vscode/syntaxes/basicode.tmLanguage.json` and copy it
here so all editors stay consistent.

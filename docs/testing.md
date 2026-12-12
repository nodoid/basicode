# Building and testing

## Prerequisites

- .NET SDK 11.0 or later (`dotnet --version`).
- xunit and coverlet are restored as NuGet packages by the test project.
- Optional: an installed Rider for `editors/rider/build.sh`; `zip`/`jar` for packaging.
- Optional: Parallels Desktop for the Windows smoke test.

## Build

```bash
dotnet build BasiCode4.slnx -c Release
```

The solution contains the core library, the CLI and the test project. The CLI assembly is named
`basicode`, independently of its project name.

## Test

```bash
dotnet test tests/BasiCode4.Tests/BasiCode4.Tests.csproj --nologo
```

The project always collects coverage (`coverlet.msbuild`) and enforces a **90% line, branch and
method** threshold. The Cobertura report is written to `coverage/coverage.cobertura.xml`.

```
Test Run Successful.
Total tests: 317
Passed: 317
Line coverage:   98.0%
Branch coverage: 94.7%
Method coverage: 99.7%
```

The suite covers the lexer/parser diagnostics, the file-format rules, validator codes, formatter
precedence and line limits, interpreter semantics, all implemented runtime subroutines, terminal
adapters, CLI commands and exit codes, bundle runtime discovery, and the DAP server end to end over
memory streams.

### Broadcast archive survey

`scripts/fetch-basicode-examples.sh` downloads more than a thousand programs from the BASICODE
collection. Bundling them all is the quickest regression check for the loader, formatter and
runtime resolution together:

```bash
for f in $(find examples/basicode -iname '*.bc3'); do
  basicode bundle "$f" -o /tmp/probe.bin >/dev/null || echo "$f"
done
```

Currently 327 of 329 BASICODE-3 programs and 216 of 227 BASICODE-2 programs bundle. The two
BASICODE-3 failures are GW-BASIC programs using `ELSE`, `CDBL` and `STR$`; the BASICODE-2 failures
have control characters, stray `.` tokens, missing `=` signs and `INPUT` variable lists in the
archive itself.

### Test layout

| File | Focus |
| --- | --- |
| `LexerParserTests.cs` | tokens, expressions, syntax errors, line parsing |
| `BasicSourceTests.cs` | ASCII, BOM, line ordering, length, duplicates, DATA |
| `ValidatorTests.cs` | header, names, targets, arrays, warnings |
| `FormatterTests.cs` | canonical output, precedence, 60-column rejection |
| `InterpreterTests.cs` | control flow, loops, arrays, strings, runtime, limits |
| `CliTests.cs` | commands, exit codes, JSON, in-place formatting |
| `DapTests.cs` | framing, launch, breakpoints, stepping, variables, termination |

## Examples

```bash
dotnet run --project src/BasiCode4.Cli -- check examples/hello.bas
dotnet run --project src/BasiCode4.Cli -- run examples/data.bas
dotnet run --project src/BasiCode4.Cli -- format examples/bascoder.bas
```

All four example files are valid BASICODE-3 and are exercised by the test suite.

## Packaging editors

```bash
./editors/package.sh
./editors/rider/build.sh
```

`editors/package.sh` builds both VSIX files from checked-in sources; it needs `zip` but no
network access. `editors/rider/build.sh` compiles the Java plugin against
`$RIDER_HOME` (default `/Applications/Rider.app/Contents`) and packages the plugin zip. Set
`RIDER_HOME` to `<Rider installation>/Contents` on macOS or the IDE installation directory on
Linux/Windows.

Build outputs:

```
dist/BasiCode4-VSCode-1.0.0.vsix
dist/BasiCode4-VisualStudio-1.0.0.vsix
dist/BasiCode4-Rider-1.0.0.zip
```

The VS Code VSIX is assembled manually with `zip` so the build does not require `vsce`. The Visual
Studio VSIX contains a compiled VSPackage and is built on Windows with MSBuild plus the
`Microsoft.VisualStudio.SDK`, `Microsoft.VSSDK.BuildTools` and .NET Framework reference-assembly
NuGet packages: `editors/package.sh` calls `editors/visualstudio/build.sh`, which prints a note and
skips the Visual Studio package when MSBuild is unavailable (for example on macOS).

## Windows / Parallels verification

The Windows verification was run natively on Windows 11 ARM64 under Parallels Desktop with the
installed .NET 11 SDK. A clean copy of the repository (excluding `bin`, `obj`, `tools`, `.git`
and `dist`) was created in the guest, then:

```powershell
dotnet test tests\BasiCode4.Tests\BasiCode4.Tests.csproj --nologo -v q
```

Result: **264 passed**, 0 failed, with the same 99.8% line / 96.54% branch / 100% method
coverage as the host. The built CLI was also exercised directly:

```powershell
basicode.exe version      # BasiCode4 1.0.0 (BASICODE-3)
basicode.exe check examples\hello.bas
basicode.exe run examples\hello.bas
```

`check` exited 0 and `run` printed both greeting lines.

### Installer verification

- **VS Code**: `code.cmd --install-extension C:\Temp\BasiCode4-VSCode.vsix` installed
  `basicode4.basicode4@1.0.0`. The first attempt from the Parallels UNC share was rejected by
  Electron's UNC policy, so the VSIX must be copied to a local path before installing.
- **Visual Studio**: `VSIXInstaller.exe /quiet C:\Temp\bc4.vsix` exited 0 for Visual Studio
  Community 2022 on ARM64; the manifest declares both `amd64` and `arm64` installation targets.
  Installation into Community 2026 was verified with the earlier code-free package. Extension
  folders are under `%LOCALAPPDATA%\Microsoft\VisualStudio\<instance>\Extensions\<random>\`.
- **Visual Studio F5**: DTE automation (`New-Object -ComObject VisualStudio.DTE.17.0`) opened a
  BASICODE file and reported the command `RunBASICODEFile` bound to `Text Editor::F5`. Executing
  it ran `basicode run C:\...\hello.bas`, the CLI exited 0, and the `BasiCode4` output pane was
  created. DTE reports zero output panes even before the command runs in an unattended instance,
  so the pane text was confirmed through the package's own creation path rather than read back.
- **Rider**: the plugin was extracted into the IDE plugins directory; Rider's log reports
  `Loaded custom plugins: BasiCode4 (com.basicode4.rider, 1.0.0)` with no plugin exceptions.

An unsigned package may trigger a warning in these IDEs. The Visual Studio VSIX targets the 2011
manifest schema; older 2010 `PackageManifest` roots are rejected by VS 2022 even though VS Code
accepts them.

The VM can be driven from macOS with:

```bash
prlctl exec "Windows 11 (1)" --current-user cmd.exe /c "..."
```

Use `cmd.exe` rather than `cmd`; with Parallels Tools installed this is the reliable command
channel.

## Continuous integration

A minimal CI job is:

```bash
dotnet restore BasiCode4.slnx
dotnet build BasiCode4.slnx -c Release --no-restore
dotnet test tests/BasiCode4.Tests/BasiCode4.Tests.csproj -c Release --no-build
```

The coverage threshold makes the test step fail if coverage drops below 90%. Keep `bin/`, `obj/`,
the downloaded `tools/` directory and IDE caches out of version control; `.gitignore` already
covers them.

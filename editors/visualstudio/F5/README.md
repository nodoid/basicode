# F5 in Visual Studio 2022

Visual Studio's debugger is not extensible through a grammar-only VSIX, so F5 is wired to the
BasiCode4 CLI as an external tool. This keeps the extension code-free and installable.

1. Install the CLI so `basicode.exe` is on `PATH` (see `docs/editors.md`).
2. Open **Tools > External Tools...** and configure slot 1:
   - Title: `Run BASICODE`
   - Command: `basicode.exe` (or the full path)
   - Arguments: `run "$(ItemPath)"`
   - Initial directory: `$(ItemDir)`
   - Tick **Use Output window**.
3. Open **Tools > Options > Environment > Keyboard**, search for `Tools.ExternalCommand1`,
   assign it to `F5` and choose the **Text Editor** scope.
4. Save the binding into a `.vssettings` file with **Tools > Import and Export Settings** and
   share that file with your team.

When the cursor is in a BASICODE editor, F5 now runs the file and streams its output to the
Output window. Interactive `INPUT` programs should be launched from a terminal instead, because
the Output window is not an interactive stdin.

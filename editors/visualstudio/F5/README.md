# F5 in Visual Studio

F5 is built into the BasiCode4 extension. No external tool or keyboard binding needs to be
configured.

## Behaviour

1. Open a `.bas` or `.bascode` file so it is the active document.
2. Press **F5** (or use **Tools > Run BASICODE File**).
3. The file is saved, `basicode run "<file>"` starts in the file's directory, and its output is
   written to the **BasiCode4** output pane, ending with `BASICODE: exit code N`.

The command is hidden for every other file type, so F5 continues to start the normal Visual Studio
debugger in C#, VB, C++ and other editors.

## The CLI cannot be found

The extension tries, in order:

1. `%BASICODE_CLI%`;
2. `%LOCALAPPDATA%\BasiCode4\basicode.exe`;
3. `basicode` on `PATH`.

Install the CLI to the default location:

```powershell
dotnet publish src\BasiCode4.Cli -c Release -r win-x64 --self-contained `
  -p:PublishSingleFile=true -o "$env:LOCALAPPDATA\BasiCode4"
```

That single file is also the runtime **Tools > Create Runnable File (BASICODE)** bundles with, so
the command produces a Windows `.exe` without any extra runtime download.

Or set a path for the current user and restart Visual Studio:

```powershell
setx BASICODE_CLI "D:\tools\basicode.exe"
```

When none of the candidates exists, a message box names the value that was tried.

## Interactive programs

The output pane only shows text. Programs that use `INPUT` need a terminal, for example:

```powershell
basicode run examples\loop.bas
```

## Changing the shortcut

**Tools > Options > Environment > Keyboard**, search for `RunBASICODEFile`, and assign another
shortcut in the **Text Editor** scope. Removing the F5 assignment restores the normal debugger
behaviour for BASICODE files as well.

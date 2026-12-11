# BasiCode4 for Visual Studio 2022

A code-free VSIX that registers BASICODE files and colourises them with the shared TextMate
grammar. It installs alongside the BasiCode4 CLI, which provides checking, formatting and the
F5 run hook.

## Install

```powershell
# From an elevated or normal developer prompt
dist\BasiCode4-VisualStudio-1.0.0.vsix
```

or double-click the `.vsix` file. Supported products: Visual Studio 2022 Community, Professional
and Enterprise (17.x), and Visual Studio 2026 (18.x).

## What it registers

- `.bas` and `.bascode` file extensions.
- `BASICODE4` TextMate repository, grammar and language configuration.
- `REM` comments, bracket pairs and auto-closing quotes.

## F5

Visual Studio does not let a grammar-only VSIX own the debugger. Follow
[`F5/README.md`](F5/README.md) to map F5 to the `basicode run "$(ItemPath)"` external tool. This
is the supported way to run a BASICODE file without installing a compiled VSPackage.

For on-save validation, run the checker from a build step or file watcher:

```powershell
basicode check "$(ItemPath)"
```

Any diagnostic is a portability violation that would make the file fail on at least one classic
BASICODE target.

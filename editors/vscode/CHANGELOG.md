# Changelog

## 1.0.0

- Initial BASICODE-3 language support.
- On-save checking and canonical formatting.
- F5 debugging via the BasiCode4 Debug Adapter, with gutter breakpoints, stepping, Variables and
  Watch views and the Debug Console.
- Run and check commands, snippets and syntax highlighting.
- `ELSE` and `INPUT` variable lists load and run; `format` refuses to write `ELSE` because classic
  interpreters cannot read it.
- `cliPath` defaults to automatic lookup (`BASICODE_CLI`, the per-user install, then `PATH`).

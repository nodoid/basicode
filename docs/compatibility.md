# Compatibility and legacy files

BasiCode4 treats the file format as an interchange contract, not an implementation detail. A file
saved by this implementation must be readable by the original BASICODE translators and by other
modern implementations.

## The interchange form

A portable file is:

- 7-bit ASCII, with no BOM, tabs or control characters other than CR/LF;
- one physical line per numbered program line;
- line numbers from 1000 to 32767, unique and ascending (the runtime below 1000 is built in);
- at most 60 characters per physical line, including the line number;
- uppercase outside string literals and `REM` text;
- canonical keyword spelling and spacing.

Newlines may be CRLF, CR or LF when loading. The formatter can write any of them; CRLF is the
default because that is what the classic DOS and CP/M interchange files used.

## What “saved files load in older versions” means here

The **writer only emits the strict subset**. It does not preserve modern conveniences that the
1980s interpreters cannot read:

- no `WHILE`, `DO`, `SELECT`, labels or multi-line `IF` blocks, and no `ELSE`: GW-BASIC-style
  `IF ... THEN ... ELSE ...` loads and runs, but `format` reports `BC4002` rather than write a line
  the classic interpreters cannot read;
- no lowercase keywords, no long identifiers, no `//` comments;
- no `PRINT` comma separators, no exponent notation, no string escapes;
- no line numbers below 1000 in the saved program;
- no line longer than 60 characters;
- no `DEF FN` sharing a line with another statement.

Two files in the BASICODE-3 archive are not BASICODE at all and cannot be made portable by
relaxing a rule: `Boekhoudprogramma.bc3` and `Weer.bc3` use multi-character identifiers (`NIET`,
`BEKEND`, `OFIP`, `STR`), reserved runtime names as ordinary variables (`AS`, `GR`, `OH`, `OX`,
`OM`, `OI`, `OS`, `OF`), `=>` for `>=`, `SYSTEM`, and the GW-BASIC functions `CDBL`, `STR$` and
`STRING$`. Accepting long names would remove the only way to split a listing like `IFIN=74THEN1070`
(a run of letters can no longer be told apart from a variable), and the reserved names are the
runtime library's own storage, so those files stay unsupported rather than half-working.

Loading is more forgiving in a few places: a UTF-8 BOM is skipped, and CR/LF variants are accepted.
It also accepts the compact source form used by the broadcast archives, where no space separates a
keyword from what follows — `GOTO20`, `DIMM$(12)`, `IFIN=74THEN1070`, `FORI=1TO10` — and decimals
written without a leading zero, such as `.75`. Two-letter variables (`IN`, `DA`) load as the
standard allows. Those accommodations change nothing when the file is written back: output is
always the strict form above.

## Portability warnings

Some constructs are valid BASICODE but not available in every edition. The checker reports them so
you can decide whether to keep them:

| Code | Construct | Affected targets |
| --- | --- | --- |
| `BC3011` | `INPUT "prompt"; X` | first-edition BASICODE-3 |
| `BC3017` | `MID$(s$, start)` without a length | first-edition BASICODE-3 |
| `BC3012` | `NEXT` without a variable | stricter translators |
| `BC3002` | no `GOTO 950`, `END` or `STOP` | programs that rely on clean termination |
| `BC3003` | program does not start at line 1000 | non-standard loaders |
| `BC3004` | line 1000 is not `A=...: GOTO 20: REM ...` | non-standard loaders |
| `BC3005` | no line 1010 | non-standard loaders |

`DEF FN` is a BASICODE-3 second-edition extension. Leave it out for the widest compatibility.

## Header and termination

The canonical first line is:

```basic
1000 A=1000: GOTO 20: REM NAME
```

`A` records the program start line. `GOTO 20` invokes the runtime initialiser, which resets state
and continues at 1010. The canonical terminator is:

```basic
GOTO 950
```

`END` and `STOP` also terminate in BasiCode4 and are accepted by the checker, but `GOTO 950` is
the form used by the original examples and by the formatter's intended input style.

## Runtime routines

The runtime is addressed by line number, exactly as in the original dialect. BasiCode4 provides
the screen, keyboard, sound, printer and formatting routines listed in
[language.md](language.md#runtime-library). The file routines at 500/540/560/580 are not
implemented: they depended on the host machine's disk format, and emulating one would produce
files that other targets cannot read.

## Known differences from a 1980s interpreter

- **Number formatting.** Numbers are IEEE doubles. `PRINT` uses the same compact formatting rules
  as BASICODE (`NumberText`), and `GOSUB 310` provides fixed-width output. Floating-point rounding
  may still differ in the last digit from 8-bit BASICs.
- **Random numbers.** `GOSUB 260` produces a pseudo-random `RV` in [0,1); the sequence is not the
  same as any particular 1980s ROM.
- **Screen size.** The runtime defaults to a 40×24 text screen (`HO=39`, `VE=23`) and a 320×200
  graphics coordinate space. Actual cursor movement uses the host console.
- **File I/O.** Not implemented (see above).
- **INPUT prompts.** Accepted but warned; the interpreter always prints `? ` before reading.
- **Error messages.** Modern diagnostics with `BCxxxx` codes replace the original terse messages.

## Checking an old file

```bash
basicode check LEGACY.BAS
```

An error means the file cannot be interpreted by BasiCode4 as a portable BASICODE-3 program.
A warning means it is likely to fail on at least one original target. To normalise a file that
passes:

```bash
basicode format LEGACY.BAS --write --eol crlf
```

The formatter refuses to wrap or shorten lines; fix long lines by splitting statements or moving
comments before re-running it. This is intentional: a silent rewrite could change program
behaviour or produce a file that no longer matches the original listing.

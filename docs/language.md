# BASICODE-3 language reference

BasiCode4 implements the portable BASICODE-3 subset. A program is a sequence of numbered lines.
Execution starts at line **1000**; the conventional first line stores the start line in `A`, calls
the runtime initialiser at 20, and names the program in a `REM`:

```basic
1000 A=1000: GOTO 20: REM PROGRAM NAME
1010 ... program statements ...
1990 GOTO 950
```

`GOTO 20` resets variables and calls the runtime. Execution continues at line 1010 (or the first
line after 1000). `GOTO 950` ends the program. Lines below 1000 are reserved for the BASICODE
runtime library and cannot be used for program code.

## Source rules

| Rule | Requirement |
| --- | --- |
| Encoding | 7-bit ASCII. A UTF-8 BOM is tolerated on input, never written. |
| Case | Uppercase outside string literals and `REM` comments. |
| Line length | 60 characters maximum, including the line number. |
| Line numbers | 1–32767, unique and ascending, program code at 1000 or above. |
| Statements per line | Any number separated by `:`. `DEF FN` must be alone on its line. |
| Tabs | Rejected. Use spaces. |
| Strings | Double quotes; maximum 255 characters; no escape sequences. |
| Numbers | Decimal digits with an optional fractional part (`3`, `3.5`, `.5` is not accepted; write `0.5`). No exponent notation. |
| Identifiers | One letter, optionally followed by one letter or digit; `$` suffix for strings. |
| Reserved names | Names starting with `O`, plus `AS AT FN GR IF PI ST TI TO LN DI EI GO SQ`. |

The loader is deliberately strict because the same physical file must still load in the original
BASICODE translators. Use `basicode format --write` to produce a canonical file.

## Statements

### Assignment

```basic
1000 A=1000
1010 LET X = 2 + 3 * 4
1020 NAME$ = "ADA"
1030 A(1,2) = 42
```

`LET` is optional. Arrays must be dimensioned with `DIM` and use zero-based indices. A variable that
has not been assigned yet reads as `0` (numeric) or `""` (string), as classic BASIC does.

### PRINT

```basic
PRINT "HELLO"
PRINT "X ="; X
PRINT A; B; C
PRINT "NO NEWLINE";
PRINT TAB(10); "INDENTED"
PRINT
```

Items are separated by `;` only. `,` is rejected because the portable dialect does not define
comma columns. A trailing `;` suppresses the newline. `TAB(n)` moves to column `n`.

### INPUT

```basic
INPUT X
INPUT NAME$
INPUT "NAME"; NAME$
INPUT U, M, S$
```

A list reads one line and splits it on commas, so `6,7,OK` fills `U`, `M` and `S$`. A single
string variable takes the whole line, commas included. Prompt strings are accepted but diagnosed
(`BC3011`) because they require BASICODE-3 second edition or BASICODE-3C. When input runs out in a
console, `INPUT` reads an empty line. Numeric input that cannot be parsed is a runtime error.

### Control flow

```basic
GOTO 1200
GOSUB 1300
RETURN
IF X > 10 THEN 1400
IF X > 10 THEN PRINT "BIG": GOTO 950
IF X > 10 THEN PRINT "BIG" ELSE PRINT "SMALL"
ON 2 GOTO 1400, 1500
ON N GOSUB 1600, 1700
```

- `IF ... THEN <line>` jumps when true; `IF ... THEN <statements>` executes the inline statement
  list when true. `ELSE` is accepted for GW-BASIC-style listings, including `THEN <line> ELSE
  <line>`, so the two remaining archive programs can be read and run. It is not portable: `format`
  reports `BC4002` and refuses to write the line, and `check` warns `BC3023`, so a saved file still
  loads in a classic translator. Rewrite both cases as separate `IF` statements to save it.
- `ON n GOTO/GOSUB l1,l2,...` selects the *n*th target. Out-of-range selectors fall through.
- Only `GOTO 20` and `GOTO 950` may target lines below 1000. `GOSUB` may target the runtime
  entry points listed below, and `GOSUB 20` (initialise) and `GOSUB 950` (end), which the archive
  uses.

### Loops

```basic
FOR I = 1 TO 10
PRINT I
NEXT I
```

`STEP` is supported. `NEXT` should name its variable (`BC3012` warning otherwise), and
`NEXT J, I` closes several loops in one statement, stepping the outer one once the inner finishes.
The loop variable is a normal numeric variable after the loop finishes.

### Data

```basic
DIM A(3)
FOR I = 0 TO 3
READ A(I)
NEXT I
DATA 10, 20, 30, 40
RESTORE
```

`DATA` items may be numbers or quoted strings; unquoted non-numeric items are read as strings.
`READ` can fill variables or array elements. `RESTORE` resets the data pointer to the first item.

### Arrays

```basic
DIM N(10)
DIM M(3,4)
DIM NAMES$(5)
```

One or two dimensions, zero-based and inclusive of the bound, so `DIM A(3)` has four elements.
Bounds must be numeric literals from 0 to 32767. Strings and numbers cannot be mixed in one array.

### User functions

```basic
DEF FNS(X) = X * X
PRINT FNS(7)
```

`DEF FN` defines a single-parameter numeric function. The name must be `FN` plus one or two
characters, the body is an expression, and recursion is rejected at run time. This is a
BASICODE-3 second-edition feature; the checker can warn when strict first-edition output is
required.

### Comments, END, STOP, RUN

```basic
REM THIS IS A COMMENT
END
STOP
RUN
```

`REM` consumes the rest of the physical line. `END` and `STOP` terminate execution. `RUN`
restarts from line 1000 with cleared state. A program should contain `GOTO 950` (or `END`/`STOP`)
or the checker emits warning `BC3002`.

## Expressions

Operators, from lowest to highest precedence:

| Precedence | Operators |
| --- | --- |
| 1 | `OR` |
| 2 | `AND` |
| 3 | `NOT` |
| 4 | `=`, `<>`, `<`, `>`, `<=`, `>=` |
| 5 | `+`, `-` |
| 6 | `*`, `/` |
| 7 | unary `+`, `-` |
| 8 | `^` (power) |

`+` concatenates when both operands are strings. Comparisons return `1` (true) or `0` (false);
`AND`, `OR` and `NOT` operate on those numeric truth values. Division by zero is a runtime error.

Built-in functions:

| Function | Result |
| --- | --- |
| `ABS(x)` | absolute value |
| `ATN(x)` | arctangent |
| `COS(x)`, `SIN(x)`, `TAN(x)` | trigonometric functions (radians) |
| `EXP(x)` | e to the power x |
| `INT(x)` | floor |
| `LOG(x)` | natural logarithm; argument must be positive |
| `SGN(x)` | -1, 0 or 1 |
| `SQR(x)` | square root; argument must be non-negative |
| `ASC(s$)` | character code of the first character |
| `CHR$(n)` | character with code 0–255 |
| `LEN(s$)` | string length |
| `VAL(s$)` | numeric value of a string |
| `LEFT$(s$,n)` | first n characters |
| `RIGHT$(s$,n)` | last n characters; `RIGHT$(s$)` is the last character |
| `MID$(s$,start[,len])` | substring; the two-argument form needs second-edition BASICODE |

`LEFT$` and `RIGHT$` clamp a length that runs past the end of the string, `LEFT$` returns `""` for a
length of zero or less, and `VAL` reads the leading number and yields `0` when there is none -- the
lenient behaviour the archived broadcast programs expect. `MID$` validates its start and length.

## Runtime library

Lines below 1000 are the machine-independent BASICODE runtime. BasiCode4 implements these entry
points, called with `GOSUB`:

| Line | Purpose | Variables |
| --- | --- | --- |
| 100 | clear screen | |
| 110 | position cursor | `VE` row, `HO` column |
| 120 | read cursor | sets `VE`, `HO` |
| 150 | centre text | `SR$` |
| 200 | read key without waiting | sets `IN`, `IN$` |
| 210 | read key, wait | sets `IN`, `IN$` |
| 220 | reset key state | `IN=0`, `CN=0` |
| 250 | beep | |
| 260 | random number | sets `RV` in 0–1 |
| 270 | free memory | sets `FR` (32767 here) |
| 280 | wait for vertical blank | no-op |
| 300 | number to string | `SR` → `SR$` |
| 310 | fixed-width number | `SR`, `CT` width, `CN` decimals → `SR$` |
| 330 | uppercase | `SR$` |
| 350 | print to printer | `SR$` |
| 360 | printer newline | |
| 400 | tone | `SP` pitch, `SD` duration, `SV` volume |
| 450 | timed key read | `SD` tenths of a second, sets `IN`, `IN$` |
| 600 | graphics mode | clears screen |
| 620, 630 | graphics helpers | no-op |
| 650 | write string at cursor | `SR$` |

Routines **500, 540, 560 and 580** (file open/read/write/close) are declared but not supported;
calling them raises a runtime error rather than silently doing nothing. They were
platform-specific in the original implementations.

The runtime initialises `HO=39`, `VE=23`, `HG=319`, `VG=199`, `IN=0` and `IN$=""`, preserving the
`A` start-line variable set by line 1000.

## Error model

- **Load/check errors** are reported before execution with a source line and column, and prevent
  `run` and `debug` from starting.
- **Warnings** do not block execution; they mark constructs that are not portable to every
  BASICODE implementation.
- **Runtime errors** include the BASIC line (`Line 1020: Division by zero`) and exit with code 3
  from the CLI.
- The interpreter has a statement budget (default 10,000,000, configurable with `--max-steps`) so
  an infinite loop cannot hang the host.

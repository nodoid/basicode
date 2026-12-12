namespace BasiCode4.Core;

/// <summary>
/// Validates what the parser cannot: variable names, cross references, DEF FN usage and the
/// portability rules that keep a program loadable on the original BASICODE interpreters.
/// </summary>
public static class ProgramValidator
{
    public static void Validate(BasicProgram program, DiagnosticBag diagnostics)
    {
        var lineNumbers = program.Lines.Select(l => l.Number).ToHashSet();
        var functions = program.Lines
            .SelectMany(l => l.Statements)
            .OfType<DefFnStatement>()
            .Select(f => f.Name)
            .ToHashSet(StringComparer.Ordinal);

        ValidateHeader(program, diagnostics);

        var hasTerminator = false;
        foreach (var line in program.Lines)
        {
            if (line.Statements.Count == 0)
            {
                diagnostics.Error("BC3000", $"Line {line.Number} contains no statement", line.Number);
                continue;
            }

            if (line.Statements.Count > 1 && line.Statements.Any(s => s is DefFnStatement))
            {
                diagnostics.Error("BC3001", "DEF FN must be the only statement on its line", line.Number);
            }

            foreach (var statement in line.Statements)
            {
                ValidateStatement(statement, line.Number, lineNumbers, functions, diagnostics);
                if (statement is GotoStatement { TargetLine: 950 } ||
                    statement is EndStatement or StopStatement ||
                    (statement is IfStatement { TargetLine: 950 }))
                {
                    hasTerminator = true;
                }
            }
        }

        if (!hasTerminator)
        {
            diagnostics.Warning("BC3002", "BASICODE-3 programs should end with GOTO 950 (or END/STOP)");
        }
    }

    private static void ValidateHeader(BasicProgram program, DiagnosticBag diagnostics)
    {
        var first = program.Lines[0];
        if (first.Number != BasicodeStandard.FirstProgramLine)
        {
            diagnostics.Warning(
                "BC3003",
                "A portable BASICODE-3 program starts at line 1000 with 'A=...: GOTO 20: REM name'",
                first.Number);
        }
        else if (first.Statements.Count < 2 ||
                 first.Statements[0] is not LetStatement { Name: "A", IsString: false, Indices: null } ||
                 first.Statements[1] is not GotoStatement { TargetLine: 20 })
        {
            diagnostics.Warning(
                "BC3004",
                "Line 1000 should be the initialisation line 'A=...: GOTO 20: REM name'",
                1000);
        }

        if (!program.TryGetLine(1010, out _))
        {
            diagnostics.Warning("BC3005", "BASICODE-3 programs continue at line 1010 after initialisation", 1000);
        }
    }

    private static void ValidateStatement(
        Statement statement,
        int line,
        HashSet<int> lineNumbers,
        HashSet<string> functions,
        DiagnosticBag diagnostics)
    {
        switch (statement)
        {
            case LetStatement let:
                CheckVariable(let.Name, line, diagnostics);
                if (let.Indices is not null)
                {
                    if (let.Indices.Count > BasicodeStandard.MaxArrayDimensions)
                    {
                        diagnostics.Error("BC3010", "Arrays may have at most two dimensions", line);
                    }

                    foreach (var index in let.Indices)
                    {
                        CheckExpression(index, line, functions, diagnostics);
                    }
                }

                CheckExpression(let.Value, line, functions, diagnostics);
                break;

            case PrintStatement print:
                foreach (var item in print.Items)
                {
                    CheckExpression(item.Expression, line, functions, diagnostics);
                }

                break;

            case InputStatement input:
                foreach (var inputTarget in input.Targets)
                {
                    CheckVariable(inputTarget.Name, line, diagnostics);
                    foreach (var index in inputTarget.Indices ?? [])
                    {
                        CheckExpression(index, line, functions, diagnostics);
                    }
                }

                if (input.Prompt is not null)
                {
                    diagnostics.Warning(
                        "BC3011",
                        "INPUT prompt strings require BASICODE-3 second edition or BASICODE-3C",
                        line);
                }

                break;

            case GotoStatement go:
                CheckTarget(go.TargetLine, false, line, lineNumbers, diagnostics);
                break;

            case GosubStatement gosub:
                CheckTarget(gosub.TargetLine, true, line, lineNumbers, diagnostics);
                break;

            case IfStatement branch:
                CheckExpression(branch.Condition, line, functions, diagnostics);
                if (branch.TargetLine is int target)
                {
                    CheckTarget(target, false, line, lineNumbers, diagnostics);
                }

                foreach (var child in branch.Body)
                {
                    ValidateStatement(child, line, lineNumbers, functions, diagnostics);
                }

                if (branch.ElseTargetLine is not null || branch.ElseBody is not null)
                {
                    diagnostics.Warning(
                        "BC3023",
                        "ELSE is a GW-BASIC extension; format cannot write it in BASICODE interchange form",
                        line);
                }

                if (branch.ElseTargetLine is int elseTarget)
                {
                    CheckTarget(elseTarget, false, line, lineNumbers, diagnostics);
                }

                foreach (var child in branch.ElseBody ?? [])
                {
                    ValidateStatement(child, line, lineNumbers, functions, diagnostics);
                }

                break;

            case ForStatement loop:
                CheckVariable(loop.Name, line, diagnostics);
                CheckExpression(loop.From, line, functions, diagnostics);
                CheckExpression(loop.To, line, functions, diagnostics);
                if (loop.Step is not null)
                {
                    CheckExpression(loop.Step, line, functions, diagnostics);
                }

                break;

            case NextStatement next:
                if (next.Names.Count == 0)
                {
                    diagnostics.Warning("BC3012", "NEXT should name its loop variable for BASICODE portability", line);
                }
                else
                {
                    foreach (var name in next.Names)
                    {
                        if (name is not null)
                        {
                            CheckVariable(name, line, diagnostics);
                        }
                    }
                }

                break;

            case DimStatement dim:
                foreach (var array in dim.Arrays)
                {
                    CheckVariable(array.Name, line, diagnostics);
                    if (array.Bounds.Count > BasicodeStandard.MaxArrayDimensions)
                    {
                        diagnostics.Error("BC3010", "Arrays may have at most two dimensions", line);
                    }

                    foreach (var bound in array.Bounds)
                    {
                        if (bound is not NumberExpr { Value: >= 0 and <= 32767 })
                        {
                            // Archived programs routinely size arrays from variables or expressions.
                            // It loads and runs here but is not portable to the original interpreters.
                            diagnostics.Warning(
                                "BC3013",
                                "DIM bounds should be numeric literals from 0 to 32767 for portability",
                                line);
                        }
                    }
                }

                break;

            case ReadStatement read:
                foreach (var readTarget in read.Targets)
                {
                    CheckVariable(readTarget.Name, line, diagnostics);
                    if (readTarget.Indices is { } indices)
                    {
                        if (indices.Count > BasicodeStandard.MaxArrayDimensions)
                        {
                            diagnostics.Error("BC3010", "Arrays may have at most two dimensions", line);
                        }

                        foreach (var index in indices)
                        {
                            CheckExpression(index, line, functions, diagnostics);
                        }
                    }
                }

                break;

            case OnStatement on:
                CheckExpression(on.Selector, line, functions, diagnostics);
                foreach (var onTarget in on.Targets)
                {
                    CheckTarget(onTarget, on.IsGosub, line, lineNumbers, diagnostics);
                }

                break;

            case DefFnStatement function:
                if (!IsValidVariable(function.Name.TrimStart('F', 'N')) ||
                    !function.Name.StartsWith("FN", StringComparison.Ordinal) ||
                    function.Name.Length is < 3 or > 4)
                {
                    diagnostics.Error("BC3014", $"'{function.Name}' is not a valid DEF FN name", line);
                }

                CheckVariable(function.Parameter, line, diagnostics);
                CheckExpression(function.Body, line, functions, diagnostics);
                break;
        }
    }

    private static void CheckExpression(
        Expr expression,
        int line,
        HashSet<string> functions,
        DiagnosticBag diagnostics)
    {
        switch (expression)
        {
            case StringExpr text when text.Value.Length > BasicodeStandard.MaxStringLength:
                diagnostics.Error("BC3015", "String literals are limited to 255 characters", line);
                break;
            case VariableExpr variable:
                CheckVariable(variable.Name, line, diagnostics);
                break;
            case ArrayExpr array:
                CheckVariable(array.Name, line, diagnostics);
                if (array.Indices.Count is < 1 or > BasicodeStandard.MaxArrayDimensions)
                {
                    diagnostics.Error("BC3010", "Arrays may have one or two dimensions", line);
                }

                foreach (var index in array.Indices)
                {
                    CheckExpression(index, line, functions, diagnostics);
                }

                break;
            case CallExpr call:
                if (call.Name.StartsWith("FN", StringComparison.Ordinal) &&
                    !functions.Contains(call.Name) &&
                    call.Name != "FN")
                {
                    diagnostics.Error("BC3016", $"Function {call.Name} is used before it is defined", line);
                }

                if (call.Name == "MID$" && call.Arguments.Count == 2)
                {
                    diagnostics.Warning(
                        "BC3017",
                        "Two-argument MID$ requires BASICODE-3 second edition; earlier versions need a length",
                        line);
                }

                foreach (var argument in call.Arguments)
                {
                    CheckExpression(argument, line, functions, diagnostics);
                }

                break;
            case BinaryExpr binary:
                CheckExpression(binary.Left, line, functions, diagnostics);
                CheckExpression(binary.Right, line, functions, diagnostics);
                break;
            case UnaryExpr unary:
                CheckExpression(unary.Operand, line, functions, diagnostics);
                break;
        }
    }

    private static void CheckVariable(string name, int line, DiagnosticBag diagnostics)
    {
        if (!IsValidVariable(name))
        {
            diagnostics.Error(
                "BC3018",
                $"'{name}' is not a valid BASICODE variable name; use one letter and an optional letter or digit",
                line);
            return;
        }

        if (name.StartsWith('O'))
        {
            diagnostics.Error("BC3019", $"Variable '{name}' is reserved for the BASICODE runtime (names starting with O)", line);
        }
        else if (BasicodeVocabulary.ReservedVariables.Contains(name))
        {
            diagnostics.Error("BC3019", $"Variable '{name}' is a reserved BASICODE word", line);
        }
    }

    private static bool IsValidVariable(string name)
    {
        if (name.Length is < 1 or > 2 || !char.IsAsciiLetterUpper(name[0]))
        {
            return false;
        }

        return name.Length == 1 || char.IsAsciiLetterOrDigit(name[1]);
    }

    private static void CheckTarget(
        int target,
        bool isGosub,
        int line,
        HashSet<int> lineNumbers,
        DiagnosticBag diagnostics)
    {
        if (target >= BasicodeStandard.FirstProgramLine)
        {
            if (!lineNumbers.Contains(target))
            {
                diagnostics.Error("BC3020", $"Line {target} is referenced but does not exist", line);
            }

            return;
        }

        if (isGosub)
        {
            // 20 initialises the runtime and 950 ends the program; the archive uses GOSUB for both.
            if (target is not (20 or 950) && !BasicodeVocabulary.RuntimeRoutines.Contains(target))
            {
                diagnostics.Error("BC3021", $"GOSUB {target} is not a BASICODE runtime routine", line);
            }

            return;
        }

        if (target is not (20 or 950))
        {
            diagnostics.Error(
                "BC3022",
                $"GOTO {target} is not portable; only GOTO 20 (initialise) and GOTO 950 (end) may go below 1000",
                line);
        }
    }
}

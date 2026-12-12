using System.Text;

namespace BasiCode4.Core;

public sealed record FormatResult(string Text, IReadOnlyList<Diagnostic> Diagnostics)
{
    public bool Success => !Diagnostics.Any(d => d.Severity == DiagnosticSeverity.Error);
}

/// <summary>
/// Writes a program in canonical BASICODE interchange form: uppercase keywords, one statement list per
/// numbered line, no tabs, no trailing whitespace. Output is deliberately restricted to the same subset
/// the parser accepts, so anything this writer accepts is loadable by classic BASICODE interpreters.
/// </summary>
public static class Formatter
{
    public const string CrLf = "\r\n";
    public const string Cr = "\r";
    public const string Lf = "\n";

    /// <summary>
    /// Writes the canonical form. Lines longer than 60 characters are reported as <c>BC4001</c>
    /// unless <paramref name="allowLongLines"/> is set, which bundling does because an executable
    /// never travels through the tape interchange format.
    /// </summary>
    public static FormatResult Format(BasicProgram program, string newline = CrLf, bool allowLongLines = false)
    {
        ArgumentNullException.ThrowIfNull(program);
        var diagnostics = new DiagnosticBag();
        var builder = new StringBuilder();

        foreach (var line in program.Lines)
        {
            var text = FormatLine(line);
            if (HasElse(line.Statements))
            {
                diagnostics.Error(
                    "BC4002",
                    $"Line {line.Number} uses ELSE, which classic BASICODE cannot read; write the two cases as separate IF statements to save a portable file",
                    line.Number);
            }

            if (!allowLongLines && text.Length > BasicodeStandard.MaxLineLength)
            {
                diagnostics.Error(
                    "BC4001",
                    $"Formatted line {line.Number} is {text.Length} characters long; BASICODE limits lines to 60 characters",
                    line.Number);
            }

            builder.Append(text).Append(newline);
        }

        return new FormatResult(builder.ToString(), diagnostics.Items);
    }

    private static bool HasElse(IReadOnlyList<Statement> statements) =>
        statements.OfType<IfStatement>().Any(branch =>
            branch.ElseBody is not null ||
            branch.ElseTargetLine is not null ||
            HasElse(branch.Body) ||
            (branch.ElseBody is not null && HasElse(branch.ElseBody)));

    public static string FormatLine(ProgramLine line)
    {
        var builder = new StringBuilder();
        builder.Append(line.Number).Append(' ');
        for (var i = 0; i < line.Statements.Count; i++)
        {
            if (i > 0)
            {
                builder.Append(": ");
            }

            builder.Append(FormatStatement(line.Statements[i]));
        }

        return builder.ToString().TrimEnd();
    }

    private static string FormatStatement(Statement statement) => statement switch
    {
        LetStatement let => FormatLet(let),
        PrintStatement print => FormatPrint(print),
        InputStatement input => FormatInput(input),
        GotoStatement go => $"GOTO {go.TargetLine}",
        GosubStatement gosub => $"GOSUB {gosub.TargetLine}",
        ReturnStatement => "RETURN",
        IfStatement branch => FormatIf(branch),
        ForStatement loop => $"FOR {loop.Name} = {FormatExpr(loop.From)} TO {FormatExpr(loop.To)}" +
                             (loop.Step is null ? string.Empty : $" STEP {FormatExpr(loop.Step)}"),
        NextStatement next => next.Names.Count == 0 ? "NEXT" : "NEXT " + string.Join(", ", next.Names),
        RemStatement rem => rem.Text.Length == 0 ? "REM" : $"REM {rem.Text}",
        EndStatement => "END",
        StopStatement => "STOP",
        RunStatement => "RUN",
        DimStatement dim => "DIM " + string.Join(", ", dim.Arrays.Select(FormatDimension)),
        ReadStatement read => "READ " + string.Join(", ", read.Targets.Select(FormatReadTarget)),
        DataStatement data => "DATA " + string.Join(", ", data.Values.Select(FormatValue)),
        RestoreStatement => "RESTORE",
        OnStatement on => $"ON {FormatExpr(on.Selector)} {(on.IsGosub ? "GOSUB" : "GOTO")} " +
                          string.Join(", ", on.Targets),
        DefFnStatement function => $"DEF {function.Name}({function.Parameter}) = {FormatExpr(function.Body)}",
        _ => throw new InvalidOperationException($"Unknown statement {statement.GetType().Name}"),
    };

    private static string FormatLet(LetStatement let)
    {
        var name = let.IsString ? let.Name + "$" : let.Name;
        var indices = let.Indices is null ? string.Empty : "(" + string.Join(", ", let.Indices.Select(FormatExpr)) + ")";
        return $"{name}{indices} = {FormatExpr(let.Value)}";
    }

    private static string FormatPrint(PrintStatement print)
    {
        var builder = new StringBuilder("PRINT");
        if (print.Items.Count > 0)
        {
            builder.Append(' ');
            builder.Append(string.Join("; ", print.Items.Select(item =>
                item.IsTab ? $"TAB({FormatExpr(item.Expression)})" : FormatExpr(item.Expression))));
        }

        if (!print.NewLine)
        {
            builder.Append(';');
        }

        return builder.ToString();
    }

    private static string FormatInput(InputStatement input)
    {
        var names = string.Join(", ", input.Targets.Select(FormatInputTarget));
        return input.Prompt is null ? $"INPUT {names}" : $"INPUT \"{input.Prompt}\"; {names}";
    }

    private static string FormatInputTarget(InputTarget target)
    {
        var name = target.IsString ? target.Name + "$" : target.Name;
        if (target.Indices is not null)
        {
            name += "(" + string.Join(", ", target.Indices.Select(FormatExpr)) + ")";
        }

        return name;
    }

    private static string FormatIf(IfStatement branch)
    {
        var text = branch.TargetLine is int target
            ? $"IF {FormatExpr(branch.Condition)} THEN {target}"
            : $"IF {FormatExpr(branch.Condition)} THEN " +
              string.Join(": ", branch.Body.Select(FormatStatement));

        if (branch.ElseTargetLine is int elseTarget)
        {
            return text + $" ELSE {elseTarget}";
        }

        if (branch.ElseBody is { Count: > 0 } elseBody)
        {
            return text + " ELSE " + string.Join(": ", elseBody.Select(FormatStatement));
        }

        return text;
    }

    private static string FormatDimension(ArrayDimension dimension)
    {
        var name = dimension.IsString ? dimension.Name + "$" : dimension.Name;
        return $"{name}({string.Join(", ", dimension.Bounds.Select(FormatExpr))})";
    }

    private static string FormatVariable(VariableExpr variable) =>
        variable.IsString ? variable.Name + "$" : variable.Name;

    private static string FormatReadTarget(ReadTarget target)
    {
        var name = target.IsString ? target.Name + "$" : target.Name;
        return target.Indices is null
            ? name
            : name + "(" + string.Join(", ", target.Indices.Select(FormatExpr)) + ")";
    }

    private static string FormatValue(Value value) =>
        value.IsText ? $"\"{value.Text}\"" : NumberText.Format(value.Number);

    private static string FormatExpr(Expr expression) => FormatExpr(expression, 0, false);

    private static string FormatExpr(Expr expression, int parentPrecedence, bool rightSide)
    {
        var text = expression switch
        {
            NumberExpr number => NumberText.Format(number.Value),
            StringExpr literal => $"\"{literal.Value}\"",
            VariableExpr variable => FormatVariable(variable),
            ArrayExpr array => FormatVariable(new VariableExpr(array.Name, array.IsString)) +
                               "(" + string.Join(", ", array.Indices.Select(FormatExpr)) + ")",
            CallExpr call => $"{call.Name}({string.Join(", ", call.Arguments.Select(FormatExpr))})",
            UnaryExpr unary => FormatUnary(unary),
            BinaryExpr binary => FormatBinary(binary),
            _ => throw new InvalidOperationException($"Unknown expression {expression.GetType().Name}"),
        };

        var precedence = Precedence(expression);
        var needsParentheses = precedence < parentPrecedence ||
                               (rightSide && precedence == parentPrecedence && expression is BinaryExpr);
        if (!rightSide && expression is BinaryExpr { Operator: BinaryOperator.Power } && precedence == parentPrecedence)
        {
            needsParentheses = true;
        }

        return needsParentheses ? $"({text})" : text;
    }

    private static string FormatUnary(UnaryExpr unary)
    {
        var operand = unary.Operator == UnaryOperator.Not
            ? " " + FormatExpr(unary.Operand, 4, false)
            : FormatExpr(unary.Operand, 9, false);
        return unary.Operator switch
        {
            UnaryOperator.Negate => "-" + operand,
            UnaryOperator.Plus => "+" + operand,
            UnaryOperator.Not => "NOT" + operand,
            _ => throw new InvalidOperationException(),
        };
    }

    private static string FormatBinary(BinaryExpr binary)
    {
        var precedence = Precedence(binary);
        var op = binary.Operator switch
        {
            BinaryOperator.Add => "+",
            BinaryOperator.Subtract => "-",
            BinaryOperator.Multiply => "*",
            BinaryOperator.Divide => "/",
            BinaryOperator.Power => "^",
            BinaryOperator.Equal => "=",
            BinaryOperator.NotEqual => "<>",
            BinaryOperator.Less => "<",
            BinaryOperator.Greater => ">",
            BinaryOperator.LessOrEqual => "<=",
            BinaryOperator.GreaterOrEqual => ">=",
            BinaryOperator.And => "AND",
            BinaryOperator.Or => "OR",
            _ => throw new InvalidOperationException(),
        };

        var left = FormatExpr(binary.Left, precedence, false);
        var right = FormatExpr(binary.Right, precedence, true);
        return $"{left} {op} {right}";
    }

    private static int Precedence(Expr expression) => expression switch
    {
        BinaryExpr { Operator: BinaryOperator.Or } => 1,
        BinaryExpr { Operator: BinaryOperator.And } => 2,
        BinaryExpr { Operator: BinaryOperator.Equal or BinaryOperator.NotEqual or BinaryOperator.Less or
            BinaryOperator.Greater or BinaryOperator.LessOrEqual or BinaryOperator.GreaterOrEqual } => 4,
        BinaryExpr { Operator: BinaryOperator.Add or BinaryOperator.Subtract } => 5,
        BinaryExpr { Operator: BinaryOperator.Multiply or BinaryOperator.Divide } => 6,
        BinaryExpr { Operator: BinaryOperator.Power } => 8,
        UnaryExpr { Operator: UnaryOperator.Not } => 3,
        UnaryExpr => 7,
        _ => 9,
    };
}

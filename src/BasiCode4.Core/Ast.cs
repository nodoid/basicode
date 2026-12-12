namespace BasiCode4.Core;

public abstract record Expr;

public sealed record NumberExpr(double Value) : Expr;

public sealed record StringExpr(string Value) : Expr;

public sealed record VariableExpr(string Name, bool IsString) : Expr;

public sealed record ArrayExpr(string Name, bool IsString, IReadOnlyList<Expr> Indices) : Expr;

public enum BinaryOperator
{
    Add,
    Subtract,
    Multiply,
    Divide,
    Power,
    Equal,
    NotEqual,
    Less,
    Greater,
    LessOrEqual,
    GreaterOrEqual,
    And,
    Or,
}

public enum UnaryOperator
{
    Negate,
    Plus,
    Not,
}

public sealed record BinaryExpr(BinaryOperator Operator, Expr Left, Expr Right) : Expr;

public sealed record UnaryExpr(UnaryOperator Operator, Expr Operand) : Expr;

public sealed record CallExpr(string Name, IReadOnlyList<Expr> Arguments) : Expr;

public abstract record Statement;

public sealed record LetStatement(string Name, bool IsString, IReadOnlyList<Expr>? Indices, Expr Value) : Statement;

public sealed record PrintItem(Expr Expression, bool IsTab);

public sealed record PrintStatement(IReadOnlyList<PrintItem> Items, bool NewLine) : Statement;

/// <summary>One variable of an INPUT list; <c>INPUT A,B$</c> fills several at once.</summary>
public sealed record InputTarget(string Name, bool IsString, IReadOnlyList<Expr>? Indices = null);

public sealed record InputStatement(string? Prompt, IReadOnlyList<InputTarget> Targets) : Statement;

public sealed record GotoStatement(int TargetLine) : Statement;

public sealed record GosubStatement(int TargetLine) : Statement;

public sealed record ReturnStatement : Statement;

public sealed record IfStatement(
    Expr Condition,
    int? TargetLine,
    IReadOnlyList<Statement> Body,
    int? ElseTargetLine = null,
    IReadOnlyList<Statement>? ElseBody = null) : Statement;

public sealed record ForStatement(string Name, Expr From, Expr To, Expr? Step) : Statement;

/// <summary>"NEXT" closes the innermost loop; "NEXT J, I" closes several in one statement.</summary>
public sealed record NextStatement(IReadOnlyList<string?> Names) : Statement;

public sealed record RemStatement(string Text) : Statement;

public sealed record EndStatement : Statement;

public sealed record StopStatement : Statement;

public sealed record RunStatement : Statement;

public sealed record ArrayDimension(string Name, bool IsString, IReadOnlyList<Expr> Bounds);

public sealed record DimStatement(IReadOnlyList<ArrayDimension> Arrays) : Statement;

public sealed record ReadTarget(string Name, bool IsString, IReadOnlyList<Expr>? Indices);

public sealed record ReadStatement(IReadOnlyList<ReadTarget> Targets) : Statement;

public sealed record DataStatement(IReadOnlyList<Value> Values) : Statement;

public sealed record RestoreStatement : Statement;

public sealed record OnStatement(Expr Selector, bool IsGosub, IReadOnlyList<int> Targets) : Statement;

public sealed record DefFnStatement(string Name, string Parameter, Expr Body) : Statement;

public sealed record ProgramLine(int Number, IReadOnlyList<Statement> Statements, string Source);

public sealed class BasicProgram
{
    private readonly Dictionary<int, int> _lineIndex = [];

    public BasicProgram(IReadOnlyList<ProgramLine> lines, IReadOnlyList<Value> data)
    {
        Lines = lines;
        Data = data;
        for (var i = 0; i < lines.Count; i++)
        {
            _lineIndex[lines[i].Number] = i;
        }
    }

    public IReadOnlyList<ProgramLine> Lines { get; }

    public IReadOnlyList<Value> Data { get; }

    public bool TryGetLine(int number, out ProgramLine line)
    {
        if (_lineIndex.TryGetValue(number, out var index))
        {
            line = Lines[index];
            return true;
        }

        line = null!;
        return false;
    }

    public int FirstLineNumber => Lines.Count == 0 ? 0 : Lines[0].Number;
}

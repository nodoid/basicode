using System.Globalization;
using System.Text;

namespace BasiCode4.Core;

public sealed class BasicRuntimeException : Exception
{
    public BasicRuntimeException(string message, int lineNumber)
        : base(lineNumber > 0 ? $"Line {lineNumber}: {message}" : message)
    {
        LineNumber = lineNumber;
    }

    public int LineNumber { get; }
}

/// <summary>Thrown by a debug hook to abandon execution when the debugger detaches.</summary>
public sealed class DebugAbortException : Exception
{
    public DebugAbortException()
        : base("Debug session ended")
    {
    }
}

public interface IRandomSource
{
    double NextDouble();
}

public sealed class SystemRandomSource : IRandomSource
{
    private readonly Random _random;
    private readonly Lock _lock = new();

    public SystemRandomSource()
        : this(Random.Shared)
    {
    }

    public SystemRandomSource(Random random) => _random = random;

    public double NextDouble()
    {
        lock (_lock)
        {
            return _random.NextDouble();
        }
    }
}

public sealed class InterpreterOptions
{
    public int MaxSteps { get; init; } = 10_000_000;

    public int MaxCallDepth { get; init; } = 1000;

    public IRandomSource? Random { get; init; }
}

/// <summary>
/// Called immediately before each statement. The hook runs on the interpreter thread and may block,
/// which is how the F5 debugger pauses execution.
/// </summary>
public interface IExecutionHook
{
    void BeforeStatement(Interpreter interpreter, int lineNumber, int statementIndex);
}

public sealed record CallStackFrame(int CallerLine, int TargetLine);

/// <summary>
/// A BASICODE-3 interpreter. Programs start at line 1000, the header calls GOTO 20 to initialise the
/// runtime and continue at line 1010, and GOTO 950 terminates. Calls into lines below 1000 invoke the
/// standard BASICODE subroutine library.
/// </summary>
public sealed class Interpreter
{
    private readonly BasicProgram _program;
    private readonly ITerminal _terminal;
    private readonly IRandomSource _random;
    private readonly IExecutionHook? _hook;
    private readonly int _maxSteps;
    private readonly int _maxCallDepth;
    private readonly List<CodeItem> _code = [];
    private readonly Dictionary<int, int> _lineIndex = [];
    private readonly Dictionary<string, Value> _variables = new(StringComparer.Ordinal);
    private readonly Dictionary<string, BasicArray> _arrays = new(StringComparer.Ordinal);
    private readonly Dictionary<string, UserFunction> _functions = new(StringComparer.Ordinal);
    private readonly Stack<CallFrame> _callStack = new();
    private readonly List<LoopFrame> _loops = [];
    private readonly HashSet<string> _activeFunctions = new(StringComparer.Ordinal);
    private int _pc;
    private int _steps;
    private int _dataPointer;
    private bool _finished;

    public Interpreter(
        BasicProgram program,
        ITerminal terminal,
        InterpreterOptions? options = null,
        IExecutionHook? hook = null)
    {
        _program = program ?? throw new ArgumentNullException(nameof(program));
        _terminal = terminal ?? throw new ArgumentNullException(nameof(terminal));
        options ??= new InterpreterOptions();
        _hook = hook;
        _random = options.Random ?? new SystemRandomSource();
        _maxSteps = options.MaxSteps;
        _maxCallDepth = options.MaxCallDepth;

        var statementIndex = 0;
        foreach (var line in program.Lines)
        {
            _lineIndex.TryAdd(line.Number, _code.Count);
            CompileStatements(line.Statements, line.Number, ref statementIndex);
        }
    }

    public int CurrentLine { get; private set; }

    public int CurrentStatementIndex { get; private set; }

    public int CallDepth => _callStack.Count;

    public int Steps => _steps;

    public bool IsFinished => _finished;

    public bool GraphicsMode { get; private set; }

    public IReadOnlyDictionary<string, Value> Variables => _variables;

    public IReadOnlyDictionary<string, BasicArray> Arrays => _arrays;

    public IReadOnlyList<CallStackFrame> GetCallStack()
    {
        var frames = _callStack.ToArray();
        Array.Reverse(frames);
        return frames.Select(f => new CallStackFrame(f.CallerLine, f.TargetLine)).ToList();
    }

    public void Run()
    {
        _pc = StartIndex();
        _finished = false;
        while (_pc >= 0 && _pc < _code.Count)
        {
            _steps++;
            if (_steps > _maxSteps)
            {
                throw Error("Execution step limit exceeded (possible infinite loop)");
            }

            var item = _code[_pc];
            CurrentLine = item.Line;
            CurrentStatementIndex = item.StatementIndex;
            _hook?.BeforeStatement(this, item.Line, item.StatementIndex);
            _pc = Execute(item) ?? _pc + 1;
        }

        _finished = true;
    }

    /// <summary>Evaluates an expression in the current variable environment. Used by the debugger.</summary>
    public Value EvaluateExpression(string expression)
    {
        var diagnostics = new DiagnosticBag();
        var statements = Parser.ParseLine("X = " + expression, CurrentLine, 1, diagnostics);
        if (diagnostics.HasErrors || statements.Count != 1 || statements[0] is not LetStatement assignment)
        {
            throw Error($"Invalid expression: {expression}");
        }

        return Evaluate(assignment.Value);
    }

    private int StartIndex() => _lineIndex.TryGetValue(BasicodeStandard.FirstProgramLine, out var index) ? index : 0;

    private void CompileStatements(
        IReadOnlyList<Statement> statements,
        int line,
        ref int statementIndex)
    {
        foreach (var statement in statements)
        {
            var item = new CodeItem(line, statementIndex++, statement);
            var index = _code.Count;
            _code.Add(item);
            if (statement is IfStatement { TargetLine: null, Body.Count: > 0 } branch)
            {
                CompileStatements(branch.Body, line, ref statementIndex);
                item.BodyEnd = _code.Count;
            }

            if (statement is IfStatement { ElseBody: { Count: > 0 } elseBody } elseIf)
            {
                // Running the THEN body means jumping over the ELSE block once it ends.
                var skipIndex = _code.Count;
                if (elseIf.TargetLine is null && elseIf.Body.Count > 0)
                {
                    _code.Add(new CodeItem(line, statementIndex++, null));
                }

                item.ElseStart = _code.Count;
                CompileStatements(elseBody, line, ref statementIndex);
                item.ElseEnd = _code.Count;
                if (_code.Count > skipIndex && _code[skipIndex].Statement is null)
                {
                    _code[skipIndex].SkipTo = item.ElseEnd;
                }
            }
        }
    }

    private int? Execute(CodeItem item)
    {
        if (item.Statement is null)
        {
            // A compiled jump with no statement: the end of a THEN body stepping over ELSE.
            return item.SkipTo >= 0 ? item.SkipTo : null;
        }

        switch (item.Statement)
        {
            case LetStatement let:
                Assign(let);
                return null;
            case PrintStatement print:
                Print(print);
                return null;
            case InputStatement input:
                Input(input);
                return null;
            case GotoStatement go:
                return Goto(go.TargetLine);
            case GosubStatement gosub:
                return Gosub(gosub.TargetLine);
            case ReturnStatement:
                return Return();
            case IfStatement branch:
                return If(branch, item);
            case ForStatement loop:
                For(loop);
                return null;
            case NextStatement next:
                return Next(next);
            case RunStatement:
                ResetState();
                return StartIndex();
            case DimStatement dim:
                Dim(dim);
                return null;
            case ReadStatement read:
                Read(read);
                return null;
            case DataStatement or RemStatement:
                return null;
            case RestoreStatement:
                _dataPointer = 0;
                return null;
            case OnStatement on:
                return On(on);
            case DefFnStatement function:
                DefineFunction(function);
                return null;
            case EndStatement or StopStatement:
                return _code.Count;
            default:
                throw Error($"Unsupported statement {item.Statement.GetType().Name}");
        }
    }

    private int? Goto(int target)
    {
        if (target == 20)
        {
            InitializeRuntime();
            return FirstAfterHeader();
        }

        if (target == 950)
        {
            return _code.Count;
        }

        if (target < BasicodeStandard.FirstProgramLine)
        {
            throw Error($"GOTO {target} is not a BASICODE runtime entry point");
        }

        if (!_lineIndex.TryGetValue(target, out var index))
        {
            throw Error($"Undefined line {target}");
        }

        return index;
    }

    private int? Gosub(int target)
    {
        if (target < BasicodeStandard.FirstProgramLine)
        {
            // 20 and 950 are the entries the standard header uses. Broadcast programs call them
            // with GOSUB: 20 initialises the runtime and returns, 950 ends the program.
            if (target == 20)
            {
                InitializeRuntime();
                return null;
            }

            if (target == 950)
            {
                return _code.Count;
            }

            if (!BasicodeVocabulary.RuntimeRoutines.Contains(target))
            {
                throw Error($"GOSUB {target} is not a BASICODE runtime routine");
            }

            CallRuntime(target);
            return null;
        }

        if (!_lineIndex.TryGetValue(target, out var index))
        {
            throw Error($"Undefined line {target}");
        }

        if (_callStack.Count >= _maxCallDepth)
        {
            throw Error("GOSUB nesting is too deep");
        }

        _callStack.Push(new CallFrame(CurrentLine, target, _pc + 1));
        return index;
    }

    private int? Return()
    {
        if (_callStack.Count == 0)
        {
            throw Error("RETURN without GOSUB");
        }

        return _callStack.Pop().ReturnIndex;
    }

    private int? If(IfStatement branch, CodeItem item)
    {
        if (Truthy(Evaluate(branch.Condition)))
        {
            if (branch.TargetLine is int target)
            {
                return Goto(target);
            }

            // A non-empty THEN body runs in place and steps over ELSE at its end.
            return branch.Body.Count > 0 ? null : item.ElseEnd >= 0 ? item.ElseEnd : null;
        }

        if (branch.ElseTargetLine is int elseTarget)
        {
            return Goto(elseTarget);
        }

        return item.ElseStart >= 0 ? item.ElseStart : item.BodyEnd >= 0 ? item.BodyEnd : null;
    }

    private void For(ForStatement loop)
    {
        var from = EvaluateNumber(loop.From);
        var to = EvaluateNumber(loop.To);
        var step = loop.Step is null ? 1 : EvaluateNumber(loop.Step);
        _variables[Key(loop.Name, false)] = Value.FromNumber(from);
        _loops.Add(new LoopFrame(loop.Name, to, step, _pc + 1, CurrentLine));
    }

    private int? Next(NextStatement next)
    {
        // `NEXT J, I` is `NEXT J: NEXT I`: the outer loop only steps once the inner one is done.
        for (var i = 0; i < Math.Max(1, next.Names.Count); i++)
        {
            var jump = StepLoop(next.Names.Count == 0 ? null : next.Names[Math.Min(i, next.Names.Count - 1)]);
            if (jump is not null)
            {
                return jump;
            }
        }

        return null;
    }

    private int? StepLoop(string? name)
    {
        if (_loops.Count == 0)
        {
            throw Error("NEXT without FOR");
        }

        var frame = _loops[^1];
        if (name is not null && !string.Equals(name, frame.Name, StringComparison.Ordinal))
        {
            throw Error($"NEXT {name} does not match FOR {frame.Name}");
        }

        var key = Key(frame.Name, false);
        var value = _variables.TryGetValue(key, out var current) ? current.Number : 0;
        var incremented = value + frame.Step;
        _variables[key] = Value.FromNumber(incremented);

        var keepGoing = frame.Step >= 0 ? incremented <= frame.Limit : incremented >= frame.Limit;
        if (keepGoing)
        {
            return frame.BodyStart;
        }

        _loops.RemoveAt(_loops.Count - 1);
        return null;
    }

    private void Dim(DimStatement dim)
    {
        foreach (var array in dim.Arrays)
        {
            var key = Key(array.Name, array.IsString);
            if (_arrays.ContainsKey(key))
            {
                throw Error($"Array {DisplayName(array.Name, array.IsString)} is already dimensioned");
            }

            var sizes = new int[array.Bounds.Count];
            long total = 1;
            for (var i = 0; i < array.Bounds.Count; i++)
            {
                var bound = EvaluateInteger(array.Bounds[i], "DIM bound");
                if (bound < 0 || bound > 32767)
                {
                    throw Error("DIM bound must be between 0 and 32767");
                }

                sizes[i] = bound + 1;
                total *= sizes[i];
            }

            if (total > 1_000_000)
            {
                throw Error("Array is too large");
            }

            _arrays[key] = new BasicArray(array.IsString, sizes);
        }
    }

    private void Read(ReadStatement read)
    {
        foreach (var target in read.Targets)
        {
            if (_dataPointer >= _program.Data.Count)
            {
                throw Error("READ past the end of DATA");
            }

            var value = _program.Data[_dataPointer++];
            if (value.IsText != target.IsString)
            {
                throw Error($"READ type mismatch for {DisplayName(target.Name, target.IsString)}");
            }

            if (target.Indices is null)
            {
                _variables[Key(target.Name, target.IsString)] = value;
            }
            else
            {
                var array = GetArray(target.Name, target.IsString);
                var indices = target.Indices.Select(i => EvaluateInteger(i, "array index")).ToArray();
                array.Set(indices, value, CurrentLine);
            }
        }
    }

    private int? On(OnStatement on)
    {
        var selector = EvaluateInteger(on.Selector, "ON selector");
        if (selector == 0)
        {
            return null;
        }

        if (selector < 0 || selector > on.Targets.Count)
        {
            throw Error("ON selector is outside the list of line numbers");
        }

        var target = on.Targets[selector - 1];
        return on.IsGosub ? Gosub(target) : Goto(target);
    }

    private void DefineFunction(DefFnStatement function)
    {
        _functions[function.Name] = new UserFunction(function.Parameter, function.Body);
    }

    private void Assign(LetStatement let)
    {
        var value = Evaluate(let.Value);
        if (value.IsText != let.IsString)
        {
            throw Error($"Type mismatch assigning to {DisplayName(let.Name, let.IsString)}");
        }

        if (let.Indices is null)
        {
            _variables[Key(let.Name, let.IsString)] = value;
            return;
        }

        var array = GetArray(let.Name, let.IsString);
        var indices = let.Indices.Select(i => EvaluateInteger(i, "array index")).ToArray();
        array.Set(indices, value, CurrentLine);
    }

    private void Print(PrintStatement print)
    {
        var builder = new StringBuilder();
        var column = _terminal.GetCursor().Column;
        foreach (var item in print.Items)
        {
            if (item.IsTab)
            {
                var target = EvaluateInteger(item.Expression, "TAB column");
                if (target < 1)
                {
                    throw Error("TAB column must be positive");
                }

                var spaces = Math.Max(0, target - 1 - column);
                builder.Append(' ', spaces);
                column += spaces;
                continue;
            }

            var value = Evaluate(item.Expression);
            var text = value.IsText ? value.Text : NumberText.Format(value.Number);
            builder.Append(text);
            column += text.Length;
        }

        if (print.NewLine)
        {
            builder.Append('\n');
        }

        _terminal.Write(builder.ToString());
    }

    private void Input(InputStatement input)
    {
        if (input.Prompt is not null)
        {
            _terminal.Write(input.Prompt);
        }

        var line = _terminal.ReadLine();
        if (line is null)
        {
            throw Error("End of input while executing INPUT");
        }

        // A lone string variable takes the whole line, commas included; a list splits on commas.
        var single = input.Targets.Count == 1 && input.Targets[0].IsString && input.Targets[0].Indices is null;
        var parts = single ? new[] { line } : line.Split(',');
        if (parts.Length < input.Targets.Count)
        {
            throw Error($"INPUT expected {input.Targets.Count} values but got {parts.Length}");
        }

        for (var index = 0; index < input.Targets.Count; index++)
        {
            AssignInput(input.Targets[index], parts[index].Trim());
        }
    }

    private void AssignInput(InputTarget target, string text)
    {
        Value value;
        if (target.IsString)
        {
            if (text.Length > BasicodeStandard.MaxStringLength)
            {
                throw Error("Input string is longer than 255 characters");
            }

            value = Value.FromText(Unquote(text));
        }
        else
        {
            if (!NumberText.TryParse(text, out var number))
            {
                throw Error($"'{text}' is not a valid number");
            }

            value = Value.FromNumber(number);
        }

        if (target.Indices is null)
        {
            _variables[Key(target.Name, target.IsString)] = value;
            return;
        }

        var array = GetArray(target.Name, target.IsString);
        var indices = target.Indices.Select(i => EvaluateInteger(i, "array index")).ToArray();
        array.Set(indices, value, CurrentLine);
    }

    private static string Unquote(string text) =>
        text.Length >= 2 && text[0] == '"' && text[^1] == '"' ? text[1..^1] : text;

    private Value Evaluate(Expr expression) => expression switch
    {
        NumberExpr number => Value.FromNumber(number.Value),
        StringExpr text => Value.FromText(text.Value),
        VariableExpr variable => GetVariable(variable),
        ArrayExpr array => GetArrayElement(array),
        UnaryExpr unary => EvaluateUnary(unary),
        BinaryExpr binary => EvaluateBinary(binary),
        CallExpr call => Call(call),
        _ => throw Error($"Unsupported expression {expression.GetType().Name}"),
    };

    private Value GetVariable(VariableExpr variable)
    {
        // BASIC starts every variable at 0 or "", which most broadcast programs rely on.
        return _variables.TryGetValue(Key(variable.Name, variable.IsString), out var value)
            ? value
            : variable.IsString
                ? Value.FromText(string.Empty)
                : Value.FromNumber(0);
    }

    private Value GetArrayElement(ArrayExpr array)
    {
        var target = GetArray(array.Name, array.IsString);
        var indices = array.Indices.Select(i => EvaluateInteger(i, "array index")).ToArray();
        return target.Get(indices, CurrentLine);
    }

    private Value EvaluateUnary(UnaryExpr unary)
    {
        var value = Evaluate(unary.Operand);
        if (value.IsText)
        {
            throw Error("Numeric operator applied to a string");
        }

        return unary.Operator switch
        {
            UnaryOperator.Negate => Value.FromNumber(-value.Number),
            UnaryOperator.Plus => Value.FromNumber(value.Number),
            UnaryOperator.Not => Value.FromNumber(value.Number == 0 ? 1 : 0),
            _ => throw Error("Unknown unary operator"),
        };
    }

    private Value EvaluateBinary(BinaryExpr binary)
    {
        var left = Evaluate(binary.Left);
        var right = Evaluate(binary.Right);

        switch (binary.Operator)
        {
            case BinaryOperator.Add when left.IsText && right.IsText:
                if (left.Text.Length + right.Text.Length > BasicodeStandard.MaxStringLength)
                {
                    throw Error("String expression is longer than 255 characters");
                }

                return Value.FromText(left.Text + right.Text);
            case BinaryOperator.And or BinaryOperator.Or:
                if (left.IsText || right.IsText)
                {
                    throw Error("Logical operator applied to a string");
                }

                return Value.FromNumber(binary.Operator == BinaryOperator.And
                    ? (left.Number != 0 && right.Number != 0 ? 1 : 0)
                    : (left.Number != 0 || right.Number != 0 ? 1 : 0));
            case BinaryOperator.Equal:
                return Value.FromNumber(Compare(left, right) == 0 ? 1 : 0);
            case BinaryOperator.NotEqual:
                return Value.FromNumber(Compare(left, right) != 0 ? 1 : 0);
            case BinaryOperator.Less:
                return Value.FromNumber(Compare(left, right) < 0 ? 1 : 0);
            case BinaryOperator.Greater:
                return Value.FromNumber(Compare(left, right) > 0 ? 1 : 0);
            case BinaryOperator.LessOrEqual:
                return Value.FromNumber(Compare(left, right) <= 0 ? 1 : 0);
            case BinaryOperator.GreaterOrEqual:
                return Value.FromNumber(Compare(left, right) >= 0 ? 1 : 0);
        }

        if (left.IsText || right.IsText)
        {
            throw Error("Arithmetic operator applied to a string");
        }

        var a = left.Number;
        var b = right.Number;
        return binary.Operator switch
        {
            BinaryOperator.Add => Value.FromNumber(a + b),
            BinaryOperator.Subtract => Value.FromNumber(a - b),
            BinaryOperator.Multiply => Value.FromNumber(a * b),
            BinaryOperator.Divide => b == 0 ? throw Error("Division by zero") : Value.FromNumber(a / b),
            BinaryOperator.Power => Value.FromNumber(Math.Pow(a, b)),
            _ => throw Error("Unknown binary operator"),
        };
    }

    private int Compare(Value left, Value right)
    {
        if (left.IsText != right.IsText)
        {
            throw Error("Cannot compare a string with a number");
        }

        return left.IsText
            ? string.CompareOrdinal(left.Text, right.Text)
            : left.Number.CompareTo(right.Number);
    }

    private bool Truthy(Value value)
    {
        if (value.IsText)
        {
            throw Error("A string cannot be used as a condition");
        }

        return value.Number != 0;
    }

    private Value Call(CallExpr call)
    {
        if (call.Name.StartsWith("FN", StringComparison.Ordinal) && call.Name != "FN")
        {
            return CallUserFunction(call);
        }

        var args = call.Arguments.Select(Evaluate).ToArray();
        return call.Name switch
        {
            "ABS" => Value.FromNumber(Math.Abs(NumberArg(args[0]))),
            "ATN" => Value.FromNumber(Math.Atan(NumberArg(args[0]))),
            "COS" => Value.FromNumber(Math.Cos(NumberArg(args[0]))),
            "EXP" => Value.FromNumber(Math.Exp(NumberArg(args[0]))),
            "INT" => Value.FromNumber(Math.Floor(NumberArg(args[0]))),
            "LOG" => Math.Log(NumberArg(args[0])) is var log && NumberArg(args[0]) > 0
                ? Value.FromNumber(log)
                : throw Error("LOG argument must be positive"),
            "SGN" => Value.FromNumber(Math.Sign(NumberArg(args[0]))),
            "SIN" => Value.FromNumber(Math.Sin(NumberArg(args[0]))),
            "SQR" => NumberArg(args[0]) >= 0
                ? Value.FromNumber(Math.Sqrt(NumberArg(args[0])))
                : throw Error("SQR argument must not be negative"),
            "TAN" => Value.FromNumber(Math.Tan(NumberArg(args[0]))),
            "ASC" => Asc(args[0]),
            "CHR$" => Chr(NumberArg(args[0])),
            "LEN" => Value.FromNumber(TextArg(args[0]).Length),
            "VAL" => Val(TextArg(args[0])),
            "LEFT$" => Left(TextArg(args[0]), IntegerArg(args[1])),
            "RIGHT$" => Right(TextArg(args[0]), args.Length > 1 ? IntegerArg(args[1]) : 1),
            "MID$" => Mid(TextArg(args[0]), IntegerArg(args[1]), args.Length > 2 ? IntegerArg(args[2]) : (int?)null),
            _ => throw Error($"Unknown function {call.Name}"),
        };
    }

    private Value CallUserFunction(CallExpr call)
    {
        if (!_functions.TryGetValue(call.Name, out var function))
        {
            throw Error($"Function {call.Name} is not defined");
        }

        var argument = NumberArg(Evaluate(call.Arguments[0]));
        if (!_activeFunctions.Add(call.Name))
        {
            throw Error($"Recursive call to {call.Name} is not allowed");
        }

        var key = Key(function.Parameter, false);
        var hadValue = _variables.TryGetValue(key, out var previous);
        _variables[key] = Value.FromNumber(argument);
        try
        {
            return Evaluate(function.Body);
        }
        finally
        {
            if (hadValue)
            {
                _variables[key] = previous;
            }
            else
            {
                _variables.Remove(key);
            }

            _activeFunctions.Remove(call.Name);
        }
    }

    private Value Asc(Value value)
    {
        var text = TextArg(value);
        if (text.Length == 0)
        {
            throw Error("ASC argument must not be empty");
        }

        return Value.FromNumber(text[0]);
    }

    private Value Chr(double value)
    {
        if (value != Math.Truncate(value) || value is < 0 or > 255)
        {
            throw Error("CHR$ argument must be a whole number from 0 to 255");
        }

        return Value.FromText(((char)(int)value).ToString());
    }

    private Value Val(string text)
    {
        // BASIC's VAL reads the leading number and yields 0 when there is none.
        var trimmed = text.TrimStart();
        if (trimmed.Length == 0)
        {
            return Value.FromNumber(0);
        }

        for (var length = trimmed.Length; length > 0; length--)
        {
            if (NumberText.TryParse(trimmed[..length], out var value))
            {
                return Value.FromNumber(value);
            }
        }

        return Value.FromNumber(0);
    }

    private Value Left(string text, int count)
    {
        // BASIC clamps: a non-positive length gives "", a long one gives the whole string.
        if (count <= 0)
        {
            return Value.FromText(string.Empty);
        }

        return Value.FromText(count >= text.Length ? text : text[..count]);
    }

    private Value Right(string text, int count)
    {
        if (count < 1 || count > BasicodeStandard.MaxStringLength)
        {
            throw Error("RIGHT$ length must be between 1 and 255");
        }

        return Value.FromText(count >= text.Length ? text : text[^count..]);
    }

    private Value Mid(string text, int start, int? count)
    {
        if (start < 1 || start > text.Length)
        {
            throw Error("MID$ start must be between 1 and the string length");
        }

        if (count is null)
        {
            return Value.FromText(text[(start - 1)..]);
        }

        if (count < 1 || start - 1 + count > text.Length)
        {
            throw Error("MID$ length is outside the string");
        }

        return Value.FromText(text.Substring(start - 1, count.Value));
    }

    private double NumberArg(Value value) =>
        value.IsText ? throw Error("Numeric argument expected") : value.Number;

    private string TextArg(Value value) =>
        value.IsText ? value.Text : throw Error("String argument expected");

    private int IntegerArg(Value value)
    {
        var number = NumberArg(value);
        if (number is < int.MinValue or > int.MaxValue)
        {
            throw Error("Argument is out of range");
        }

        // BASIC truncates a fractional string-function argument instead of rejecting it.
        return (int)number;
    }

    private double EvaluateNumber(Expr expression)
    {
        var value = Evaluate(expression);
        if (value.IsText)
        {
            throw Error("Numeric expression expected");
        }

        return value.Number;
    }

    private int EvaluateInteger(Expr expression, string what)
    {
        var value = Evaluate(expression);
        if (value.IsText)
        {
            throw Error($"{what} must be numeric");
        }

        if (value.Number != Math.Truncate(value.Number) || value.Number is < int.MinValue or > int.MaxValue)
        {
            throw Error($"{what} must be a whole number");
        }

        return (int)value.Number;
    }

    private BasicArray GetArray(string name, bool isString)
    {
        if (!_arrays.TryGetValue(Key(name, isString), out var array))
        {
            throw Error($"Array {DisplayName(name, isString)} used before DIM");
        }

        return array;
    }

    private void InitializeRuntime()
    {
        var savedA = _variables.TryGetValue("A", out var a) ? a : (Value?)null;
        ResetState();
        if (savedA is not null)
        {
            _variables["A"] = savedA.Value;
        }

        _variables["HO"] = Value.FromNumber(39);
        _variables["VE"] = Value.FromNumber(23);
        _variables["HG"] = Value.FromNumber(319);
        _variables["VG"] = Value.FromNumber(199);
        _variables["IN"] = Value.FromNumber(0);
        _variables["IN$"] = Value.FromText(string.Empty);
    }

    private void ResetState()
    {
        _variables.Clear();
        _arrays.Clear();
        _functions.Clear();
        _loops.Clear();
        _callStack.Clear();
        _activeFunctions.Clear();
        _dataPointer = 0;
        GraphicsMode = false;
    }

    private int FirstAfterHeader()
    {
        if (_lineIndex.TryGetValue(1010, out var index))
        {
            return index;
        }

        return _program.Lines.FirstOrDefault(l => l.Number > BasicodeStandard.FirstProgramLine) is { } line &&
               _lineIndex.TryGetValue(line.Number, out var later)
            ? later
            : _code.Count;
    }

    private void CallRuntime(int line)
    {
        switch (line)
        {
            case 100:
                _terminal.ClearScreen();
                break;
            case 110:
                _terminal.SetCursor((int)ReadNumber("VE"), (int)ReadNumber("HO"));
                break;
            case 120:
                var (row, column) = _terminal.GetCursor();
                _variables["VE"] = Value.FromNumber(row);
                _variables["HO"] = Value.FromNumber(column);
                break;
            case 150:
                _terminal.Write("   " + ReadText("SR$") + "   ");
                break;
            case 200:
                ReadKey(_terminal.ReadKey());
                break;
            case 210:
                ReadKey(_terminal.ReadKeyBlocking());
                break;
            case 220:
                _variables["IN"] = Value.FromNumber(0);
                _variables["CN"] = Value.FromNumber(0);
                break;
            case 250:
                _terminal.Beep();
                break;
            case 260:
                _variables["RV"] = Value.FromNumber(_random.NextDouble());
                break;
            case 270:
                _variables["FR"] = Value.FromNumber(32767);
                break;
            case 280:
                break;
            case 300:
                _variables["SR$"] = Value.FromText(NumberText.Format(ReadNumber("SR")));
                break;
            case 310:
                _variables["SR$"] = Value.FromText(FormatFixed(ReadNumber("SR"), ReadNumber("CT"), ReadNumber("CN")));
                break;
            case 330:
                _variables["SR$"] = Value.FromText(ReadText("SR$").ToUpperInvariant());
                break;
            case 350:
                _terminal.WritePrinter(ReadText("SR$"));
                break;
            case 360:
                _terminal.WritePrinter("\n");
                break;
            case 400:
                _terminal.Tone((int)ReadNumber("SP"), (int)ReadNumber("SD"), (int)ReadNumber("SV"));
                break;
            case 450:
                ReadKey(_terminal.ReadKeyTimeout(ReadNumber("SD") / 10.0));
                break;
            case 500 or 540 or 560 or 580:
                throw Error($"BASICODE file routine {line} is not supported by BasiCode4");
            case 600:
                GraphicsMode = true;
                _terminal.ClearScreen();
                break;
            case 620 or 630:
                break;
            case 650:
                _terminal.Write(ReadText("SR$"));
                break;
        }
    }

    private void ReadKey(string key)
    {
        _variables["IN$"] = Value.FromText(key);
        _variables["IN"] = Value.FromNumber(key.Length == 0 ? 0 : key[0]);
    }

    private double ReadNumber(string name) =>
        _variables.TryGetValue(name, out var value) && !value.IsText ? value.Number : 0;

    private string ReadText(string name) =>
        _variables.TryGetValue(name, out var value) && value.IsText ? value.Text : string.Empty;

    public static string FormatFixed(double value, double widthValue, double decimalsValue)
    {
        var width = (int)widthValue;
        var decimals = (int)decimalsValue;
        if (width <= 0 || decimals < 0 || decimals >= width)
        {
            return new string('*', Math.Max(0, decimals));
        }

        var text = Math.Round(value, decimals, MidpointRounding.AwayFromZero)
            .ToString("F" + decimals.ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
        return text.Length > width ? new string('*', decimals) : text.PadLeft(width);
    }

    private static string Key(string name, bool isString) => isString ? name + "$" : name;

    private static string DisplayName(string name, bool isString) => isString ? name + "$" : name;

    private BasicRuntimeException Error(string message) => new(message, CurrentLine);

    private sealed class CodeItem(int line, int statementIndex, Statement? statement)
    {
        public int Line { get; } = line;

        public int StatementIndex { get; } = statementIndex;

        public Statement? Statement { get; } = statement;

        public int SkipTo { get; set; } = -1;

        public int BodyEnd { get; set; } = -1;

        public int ElseStart { get; set; } = -1;

        public int ElseEnd { get; set; } = -1;
    }

    private sealed record CallFrame(int CallerLine, int TargetLine, int ReturnIndex);

    private sealed class LoopFrame(string name, double limit, double step, int bodyStart, int line)
    {
        public string Name { get; } = name;

        public double Limit { get; } = limit;

        public double Step { get; } = step;

        public int BodyStart { get; } = bodyStart;

        public int Line { get; } = line;
    }

    private sealed record UserFunction(string Parameter, Expr Body);
}

/// <summary>
/// A dimensioned BASICODE array. Indices are zero-based and inclusive of the DIM bound.
/// </summary>
public sealed class BasicArray
{
    private readonly int[] _dimensions;
    private readonly Value[] _values;

    public BasicArray(bool isString, int[] dimensions)
    {
        IsString = isString;
        _dimensions = dimensions;
        var total = 1;
        foreach (var dimension in dimensions)
        {
            total *= dimension;
        }

        _values = new Value[total];
        if (isString)
        {
            Array.Fill(_values, Value.FromText(string.Empty));
        }
    }

    public bool IsString { get; }

    public int Rank => _dimensions.Length;

    public int TotalLength => _values.Length;

    public int GetLength(int dimension) => _dimensions[dimension];

    public Value GetByOffset(int offset) => _values[offset];

    public string GetIndexText(int offset)
    {
        var indices = new int[_dimensions.Length];
        var remaining = offset;
        for (var dimension = _dimensions.Length - 1; dimension >= 0; dimension--)
        {
            indices[dimension] = remaining % _dimensions[dimension];
            remaining /= _dimensions[dimension];
        }

        return string.Join(",", indices);
    }

    public Value Get(IReadOnlyList<int> indices, int line) => _values[Index(indices, line)];

    public void Set(IReadOnlyList<int> indices, Value value, int line)
    {
        if (value.IsText != IsString)
        {
            throw new BasicRuntimeException("Array element type mismatch", line);
        }

        _values[Index(indices, line)] = value;
    }

    private int Index(IReadOnlyList<int> indices, int line)
    {
        if (indices.Count != _dimensions.Length)
        {
            throw new BasicRuntimeException($"Array expects {_dimensions.Length} index(es)", line);
        }

        var index = 0;
        for (var i = 0; i < indices.Count; i++)
        {
            var value = indices[i];
            if (value < 0 || value >= _dimensions[i])
            {
                throw new BasicRuntimeException(
                    $"Array index {value} is outside 0..{_dimensions[i] - 1}",
                    line);
            }

            index = index * _dimensions[i] + value;
        }

        return index;
    }
}

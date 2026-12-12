namespace BasiCode4.Core;

/// <summary>
/// Recursive-descent parser for the BASICODE-3 statement subset.
/// </summary>
public sealed class Parser
{
    private readonly IReadOnlyList<Token> _tokens;
    private readonly DiagnosticBag _diagnostics;
    private readonly int _lineNumber;
    private int _index;

    private Parser(IReadOnlyList<Token> tokens, DiagnosticBag diagnostics, int lineNumber)
    {
        _tokens = tokens;
        _diagnostics = diagnostics;
        _lineNumber = lineNumber;
    }

    private Token Current => _tokens[_index];

    private Token Peek(int offset) => _tokens[Math.Min(_index + offset, _tokens.Count - 1)];

    public static IReadOnlyList<Statement> ParseLine(string content, int lineNumber, int contentColumn, DiagnosticBag diagnostics)
    {
        var trimmed = content.Trim();
        if (trimmed.Length > 0 && trimmed.All(c => c == '#'))
        {
            // Listings often decorate a program with a ruler of # between sections.
            diagnostics.Warning(
                "BC1010",
                "Line is decoration, not BASIC; it is kept as a comment",
                lineNumber,
                contentColumn);
            return [new RemStatement(trimmed)];
        }

        if (trimmed.StartsWith('*'))
        {
            // *GDUMP and friends call machine code; there is nothing to run here.
            diagnostics.Warning(
                "BC1011",
                $"Machine-specific command '{trimmed}' is not BASIC; it is kept as a comment",
                lineNumber,
                contentColumn);
            return [new RemStatement(trimmed)];
        }

        var tokens = Lexer.Tokenize(content, contentColumn, lineNumber, diagnostics);
        var parser = new Parser(tokens, diagnostics, lineNumber);
        return parser.ParseStatementList();
    }

    /// <summary>Keywords that begin a statement, so a separator is optional before them.</summary>
    private static readonly HashSet<string> StatementKeywords = new(StringComparer.Ordinal)
    {
        "PRINT", "INPUT", "GOTO", "GOSUB", "RETURN", "IF", "FOR", "NEXT", "REM", "END",
        "STOP", "RUN", "DIM", "READ", "DATA", "RESTORE", "ON", "DEF", "LET",
    };

    private static bool StartsStatement(string keyword) => StatementKeywords.Contains(keyword);

    private List<Statement> ParseStatementList(bool stopAtElse = false)
    {
        var statements = new List<Statement>();
        while (Current.Type != TokenType.EndOfLine && !(stopAtElse && IsElse()))
        {
            // Broadcast listings also separate statements with `;` and start a trailing comment
            // with a bare REM (`GOTO 20 REM name`), so both count as separators here.
            if (Current.Type is TokenType.Colon or TokenType.Semicolon)
            {
                _index++;
                continue;
            }

            try
            {
                statements.Add(ParseStatement());
            }
            catch (ParseFailure failure)
            {
                _diagnostics.Error(failure.Code, failure.Message, _lineNumber, failure.Column);
                SkipToEndOfStatement();
            }

            // `REM` and any statement keyword also start a new statement: archive listings write
            // `GOTO 20 REM name` and run statements together as `GOSUB100PRINT"X"`.
            if (Current.Type is TokenType.Colon or TokenType.Semicolon ||
                (Current.Type == TokenType.Keyword && StartsStatement(Current.Text)))
            {
                continue;
            }

            break;
        }

        if (Current.Type != TokenType.EndOfLine && !(stopAtElse && IsElse()))
        {
            _diagnostics.Error("BC1003", $"Unexpected token '{Current.Text}' after statement", _lineNumber, Current.Column);
            while (Current.Type != TokenType.EndOfLine)
            {
                _index++;
            }
        }

        return statements;
    }

    private Statement ParseStatement()
    {
        if (Current.Type == TokenType.Keyword)
        {
            switch (Current.Text)
            {
                case "PRINT":
                    return ParsePrint();
                case "INPUT":
                    return ParseInput();
                case "GOTO":
                    _index++;
                    return new GotoStatement(ParseLineNumber());
                case "GOSUB":
                    _index++;
                    return new GosubStatement(ParseLineNumber());
                case "RETURN":
                    _index++;
                    return new ReturnStatement();
                case "IF":
                    return ParseIf();
                case "FOR":
                    return ParseFor();
                case "NEXT":
                    return ParseNext();
                case "REM":
                    return ParseRem();
                case "END":
                    _index++;
                    return new EndStatement();
                case "STOP":
                    _index++;
                    return new StopStatement();
                case "RUN":
                    _index++;
                    return new RunStatement();
                case "DIM":
                    return ParseDim();
                case "READ":
                    return ParseRead();
                case "DATA":
                    return ParseData();
                case "RESTORE":
                    _index++;
                    return new RestoreStatement();
                case "ON":
                    return ParseOn();
                case "DEF":
                    return ParseDef();
                case "LET":
                    _index++;
                    return ParseAssignment();
            }
        }

        if (Current.Type == TokenType.Identifier)
        {
            return ParseAssignment();
        }

        throw Fail("Expected a statement", Current.Column);
    }

    private Statement ParseAssignment()
    {
        var (name, isString) = ParseVariable();
        IReadOnlyList<Expr>? indices = null;
        if (Current.Type == TokenType.LeftParen)
        {
            indices = ParseIndexList();
        }

        ExpectOperator("=");
        var value = ParseExpression();
        return new LetStatement(name, isString, indices, value);
    }

    private Statement ParsePrint()
    {
        _index++;
        var items = new List<PrintItem>();
        var newLine = true;

        while (Current.Type != TokenType.EndOfLine && Current.Type != TokenType.Colon && !IsElse())
        {
            // Broadcast listings write PRINT with no items (a blank line) and sometimes with a
            // leading separator, e.g. PRINT: or PRINT;N;" ".
            if (Current.Type is TokenType.Semicolon or TokenType.Comma)
            {
                WarnOnCommaSeparator();
                _index++;
                if (Current.Type is TokenType.EndOfLine or TokenType.Colon)
                {
                    newLine = false;
                }

                // `PRINT B$; GOSUB 100`: the separator ends this PRINT without a newline and the
                // next statement follows without its own colon.
                if (Current.Type == TokenType.Keyword && StartsStatement(Current.Text))
                {
                    newLine = false;
                    break;
                }

                continue;
            }

            if (Current.Type == TokenType.Keyword && Current.Text == "TAB")
            {
                _index++;
                Expect(TokenType.LeftParen, "Expected '(' after TAB");
                var column = ParseExpression();
                Expect(TokenType.RightParen, "Expected ')' after TAB argument");
                items.Add(new PrintItem(column, true));
            }
            else
            {
                items.Add(new PrintItem(ParseExpression(), false));
            }

            if (Current.Type is TokenType.Semicolon or TokenType.Comma)
            {
                WarnOnCommaSeparator();
                _index++;
                if (Current.Type == TokenType.EndOfLine || Current.Type == TokenType.Colon)
                {
                    newLine = false;
                }

                if (Current.Type == TokenType.Keyword && StartsStatement(Current.Text))
                {
                    newLine = false;
                    break;
                }
            }
        }

        return new PrintStatement(items, newLine);
    }

    private void WarnOnCommaSeparator()
    {
        if (Current.Type == TokenType.Comma)
        {
            _diagnostics.Warning(
                "BC3023",
                "BASICODE PRINT uses ';' as separator; the comma is read as ';'",
                _lineNumber,
                Current.Column);
        }
    }

    private Statement ParseInput()
    {
        _index++;
        string? prompt = null;
        if (Current.Type == TokenType.String)
        {
            prompt = Current.Text;
            _index++;
            Expect(TokenType.Semicolon, "Expected ';' after INPUT prompt");
        }

        var targets = new List<InputTarget>();
        while (true)
        {
            var (name, isString) = ParseVariable();
            IReadOnlyList<Expr>? indices = null;
            if (Current.Type == TokenType.LeftParen)
            {
                indices = ParseIndexList();
            }

            targets.Add(new InputTarget(name, isString, indices));
            if (Current.Type != TokenType.Comma)
            {
                break;
            }

            _index++;
        }

        return new InputStatement(prompt, targets);
    }

    private bool IsElse() => Current.Type == TokenType.Keyword && Current.Text == "ELSE";

    private Statement ParseIf()
    {
        _index++;
        var condition = ParseExpression();

        // Some listings drop THEN: IF A=B GOTO 100. Others end the line at THEN.
        if (Current.Type != TokenType.Keyword || Current.Text is not ("THEN" or "GOTO" or "GOSUB"))
        {
            throw Fail("Expected 'THEN'", Current.Column);
        }

        int? targetLine = null;
        List<Statement> body = [];
        if (Current.Text == "GOTO")
        {
            _index++;
            targetLine = ParseLineNumber();
        }
        else if (Current.Text == "GOSUB")
        {
            _index++;
            body.Add(new GosubStatement(ParseLineNumber()));
        }
        else
        {
            _index++;
            if (Current.Type == TokenType.Number)
            {
                targetLine = ParseLineNumber();
            }
            else
            {
                body = ParseStatementList(stopAtElse: true);
                if (body.Count == 0 && !IsElse())
                {
                    if (Current.Type == TokenType.EndOfLine)
                    {
                        return new IfStatement(condition, null, []);
                    }

                    throw Fail("IF THEN requires a statement or a line number", Current.Column);
                }
            }
        }

        // GW-BASIC style IF ... THEN ... ELSE ..., including THEN <line> ELSE <line>.
        int? elseTargetLine = null;
        List<Statement>? elseBody = null;
        if (IsElse())
        {
            _index++;
            if (Current.Type == TokenType.Number)
            {
                elseTargetLine = ParseLineNumber();
            }
            else
            {
                elseBody = ParseStatementList();
                if (elseBody.Count == 0)
                {
                    throw Fail("ELSE requires a statement or a line number", Current.Column);
                }
            }
        }

        return new IfStatement(condition, targetLine, body, elseTargetLine, elseBody);
    }

    private Statement ParseFor()
    {
        _index++;
        var (name, isString) = ParseVariable();
        if (isString)
        {
            throw Fail("FOR variable must be numeric", Current.Column);
        }

        ExpectOperator("=");
        var from = ParseExpression();
        ExpectKeyword("TO");
        var to = ParseExpression();
        Expr? step = null;
        if (Current.Type == TokenType.Keyword && Current.Text == "STEP")
        {
            _index++;
            step = ParseExpression();
        }

        return new ForStatement(name, from, to, step);
    }

    private Statement ParseNext()
    {
        _index++;
        var names = new List<string?>();
        while (Current.Type == TokenType.Identifier)
        {
            var (name, _) = ParseVariable();
            names.Add(name);
            if (Current.Type != TokenType.Comma)
            {
                break;
            }

            _index++;
        }

        return new NextStatement(names);
    }

    private Statement ParseRem()
    {
        var text = string.Empty;
        if (Peek(1).Type == TokenType.RemText)
        {
            text = Peek(1).Text;
        }

        _index = _tokens.Count - 1;
        return new RemStatement(text);
    }

    private Statement ParseDim()
    {
        _index++;
        var arrays = new List<ArrayDimension>();
        do
        {
            if (Current.Type == TokenType.Comma)
            {
                _index++;
            }

            var (name, isString) = ParseVariable();
            Expect(TokenType.LeftParen, "Expected '(' in DIM");
            var bounds = new List<Expr>();
            do
            {
                if (Current.Type == TokenType.Comma)
                {
                    _index++;
                }

                bounds.Add(ParseExpression());
            }
            while (Current.Type == TokenType.Comma);

            Expect(TokenType.RightParen, "Expected ')' in DIM");
            arrays.Add(new ArrayDimension(name, isString, bounds));
        }
        while (Current.Type == TokenType.Comma);

        return new DimStatement(arrays);
    }

    private Statement ParseRead()
    {
        _index++;
        var targets = new List<ReadTarget>();
        do
        {
            if (Current.Type == TokenType.Comma)
            {
                _index++;
            }

            var (name, isString) = ParseVariable();
            IReadOnlyList<Expr>? indices = null;
            if (Current.Type == TokenType.LeftParen)
            {
                indices = ParseIndexList();
            }

            targets.Add(new ReadTarget(name, isString, indices));
        }
        while (Current.Type == TokenType.Comma);

        return new ReadStatement(targets);
    }

    private Statement ParseData()
    {
        var text = Peek(1).Type == TokenType.DataText ? Peek(1).Text : string.Empty;
        _index = _tokens.Count - 1;
        return new DataStatement(ParseDataValues(text));
    }

    private List<Value> ParseDataValues(string text)
    {
        var values = new List<Value>();
        if (text.Length == 0)
        {
            return values;
        }

        var parts = new List<string>();
        var start = 0;
        var inQuote = false;
        for (var i = 0; i < text.Length; i++)
        {
            if (text[i] == '"')
            {
                inQuote = !inQuote;
            }
            else if (text[i] == ',' && !inQuote)
            {
                parts.Add(text[start..i]);
                start = i + 1;
            }
        }

        parts.Add(text[start..]);

        foreach (var raw in parts)
        {
            var part = raw.Trim();
            if (part.Length >= 2 && part[0] == '"' && part[^1] == '"')
            {
                values.Add(Value.FromText(part[1..^1]));
            }
            else if (NumberText.TryParse(part, out var number))
            {
                values.Add(Value.FromNumber(number));
            }
            else
            {
                values.Add(Value.FromText(part));
            }
        }

        return values;
    }

    private Statement ParseOn()
    {
        _index++;
        var selector = ParseExpression();
        if (Current.Type != TokenType.Keyword || (Current.Text != "GOTO" && Current.Text != "GOSUB"))
        {
            throw Fail("Expected GOTO or GOSUB after ON expression", Current.Column);
        }

        var isGosub = Current.Text == "GOSUB";
        _index++;
        var targets = new List<int>();
        do
        {
            if (Current.Type == TokenType.Comma)
            {
                _index++;
            }

            targets.Add(ReadLineNumberToken());
        }
        while (Current.Type == TokenType.Comma);

        return new OnStatement(selector, isGosub, targets);
    }

    private Statement ParseDef()
    {
        _index++;
        var name = ParseFunctionName();
        Expect(TokenType.LeftParen, "Expected '(' after function name");
        var (parameter, isString) = ParseVariable();
        if (isString)
        {
            throw Fail("DEF FN parameter must be numeric", Current.Column);
        }

        Expect(TokenType.RightParen, "Expected ')' after parameter");
        ExpectOperator("=");
        var body = ParseExpression();
        return new DefFnStatement(name, parameter, body);
    }

    private string ParseFunctionName()
    {
        if (Current.Type != TokenType.Identifier)
        {
            throw Fail("Expected a function name after DEF", Current.Column);
        }

        // Accept both "DEF FNA(X)" and the spaced form "DEF FN A(X)".
        var name = Current.Text;
        _index++;
        if (name == "FN" && Current.Type == TokenType.Identifier)
        {
            name += Current.Text;
            _index++;
        }

        return name.TrimEnd('$');
    }

    private (string Name, bool IsString) ParseVariable()
    {
        if (Current.Type != TokenType.Identifier)
        {
            throw Fail($"Expected a variable name but found '{Current.Text}'", Current.Column);
        }

        var text = Current.Text;
        _index++;
        var isString = text.EndsWith('$');
        var name = isString ? text[..^1] : text;
        return (name, isString);
    }

    private int ParseLineNumber() => ReadLineNumberToken();

    private int ReadLineNumberToken()
    {
        if (Current.Type != TokenType.Number)
        {
            throw Fail("Expected a line number", Current.Column);
        }

        var value = Current.NumberValue;
        if (value != Math.Truncate(value) || value < 1 || value > 32767)
        {
            throw Fail("Line number must be a whole number between 1 and 32767", Current.Column);
        }

        _index++;
        return (int)value;
    }

    private IReadOnlyList<Expr> ParseIndexList()
    {
        Expect(TokenType.LeftParen, "Expected '('");
        var indices = new List<Expr>();
        do
        {
            if (Current.Type == TokenType.Comma)
            {
                _index++;
            }

            indices.Add(ParseExpression());
        }
        while (Current.Type == TokenType.Comma);

        Expect(TokenType.RightParen, "Expected ')'");
        return indices;
    }

    private Expr ParseExpression() => ParseOr();

    private Expr ParseOr()
    {
        var left = ParseAnd();
        while (Current.Type == TokenType.Keyword && Current.Text == "OR")
        {
            _index++;
            left = new BinaryExpr(BinaryOperator.Or, left, ParseAnd());
        }

        return left;
    }

    private Expr ParseAnd()
    {
        var left = ParseNot();
        while (Current.Type == TokenType.Keyword && Current.Text == "AND")
        {
            _index++;
            left = new BinaryExpr(BinaryOperator.And, left, ParseNot());
        }

        return left;
    }

    private Expr ParseNot()
    {
        if (Current.Type == TokenType.Keyword && Current.Text == "NOT")
        {
            _index++;
            return new UnaryExpr(UnaryOperator.Not, ParseNot());
        }

        return ParseComparison();
    }

    private Expr ParseComparison()
    {
        var left = ParseAdditive();
        if (Current.Type != TokenType.Operator ||
            (Current.Text != "=" && Current.Text != "<>" && Current.Text != "<" && Current.Text != ">" &&
             Current.Text != "<=" && Current.Text != ">="))
        {
            return left;
        }

        var op = Current.Text == "<>" ? BinaryOperator.NotEqual
            : Current.Text == "<" ? BinaryOperator.Less
            : Current.Text == ">" ? BinaryOperator.Greater
            : Current.Text == "<=" ? BinaryOperator.LessOrEqual
            : Current.Text == ">=" ? BinaryOperator.GreaterOrEqual
            : BinaryOperator.Equal;
        _index++;
        return new BinaryExpr(op, left, ParseAdditive());
    }

    private Expr ParseAdditive()
    {
        var left = ParseMultiplicative();
        while (Current.Type == TokenType.Operator && (Current.Text == "+" || Current.Text == "-"))
        {
            var op = Current.Text == "+" ? BinaryOperator.Add : BinaryOperator.Subtract;
            _index++;
            left = new BinaryExpr(op, left, ParseMultiplicative());
        }

        return left;
    }

    private Expr ParseMultiplicative()
    {
        var left = ParsePower();
        while (Current.Type == TokenType.Operator && (Current.Text == "*" || Current.Text == "/"))
        {
            var op = Current.Text == "*" ? BinaryOperator.Multiply : BinaryOperator.Divide;
            _index++;
            left = new BinaryExpr(op, left, ParsePower());
        }

        return left;
    }

    private Expr ParsePower()
    {
        var left = ParseUnary();
        if (Current.Type == TokenType.Operator && Current.Text == "^")
        {
            _index++;
            return new BinaryExpr(BinaryOperator.Power, left, ParsePower());
        }

        return left;
    }

    private Expr ParseUnary()
    {
        if (Current.Type == TokenType.Operator && (Current.Text == "-" || Current.Text == "+"))
        {
            var op = Current.Text == "-" ? UnaryOperator.Negate : UnaryOperator.Plus;
            _index++;
            return new UnaryExpr(op, ParseUnary());
        }

        return ParsePrimary();
    }

    private Expr ParsePrimary()
    {
        var token = Current;
        switch (token.Type)
        {
            case TokenType.Number:
                _index++;
                return new NumberExpr(token.NumberValue);
            case TokenType.String:
                _index++;
                return new StringExpr(token.Text);
            case TokenType.LeftParen:
                _index++;
                var inner = ParseExpression();
                Expect(TokenType.RightParen, "Expected ')'");
                return inner;
            case TokenType.Keyword when BasicodeVocabulary.Functions.Contains(token.Text):
                return ParseCall(token.Text);
            case TokenType.Identifier:
                _index++;
                if (Current.Type == TokenType.LeftParen)
                {
                    if (token.Text.StartsWith("FN", StringComparison.Ordinal))
                    {
                        _index--;
                        return ParseCall(token.Text);
                    }

                    var indices = ParseIndexList();
                    var arrayIsString = token.Text.EndsWith('$');
                    return new ArrayExpr(
                        arrayIsString ? token.Text[..^1] : token.Text,
                        arrayIsString,
                        indices);
                }

                var isString = token.Text.EndsWith('$');
                return new VariableExpr(isString ? token.Text[..^1] : token.Text, isString);
            default:
                throw Fail($"Expected an expression but found '{token.Text}'", token.Column);
        }
    }

    private Expr ParseCall(string name)
    {
        var token = Current;
        _index++;
        Expect(TokenType.LeftParen, "Expected '(' after function name");
        var arguments = new List<Expr>();
        if (Current.Type != TokenType.RightParen)
        {
            do
            {
                if (Current.Type == TokenType.Comma)
                {
                    _index++;
                }

                arguments.Add(ParseExpression());
            }
            while (Current.Type == TokenType.Comma);
        }

        Expect(TokenType.RightParen, "Expected ')' after function arguments");

        var expected = name == "LEFT$" ? 2 : name is "MID$" or "RIGHT$" ? -1 : 1;

        if (expected > 0 && arguments.Count != expected)
        {
            throw Fail($"Function {name} expects {expected} argument(s) but got {arguments.Count}", token.Column);
        }

        if (name == "MID$" && arguments.Count is not (2 or 3))
        {
            throw Fail("Function MID$ expects 2 or 3 arguments", token.Column);
        }

        // RIGHT$(A$) is the last character; some listings omit the length.
        if (name == "RIGHT$" && arguments.Count is not (1 or 2))
        {
            throw Fail("Function RIGHT$ expects 1 or 2 arguments", token.Column);
        }

        return new CallExpr(name, arguments);
    }

    private void Expect(TokenType type, string message)
    {
        if (Current.Type != type)
        {
            throw Fail(message, Current.Column);
        }

        _index++;
    }

    private void ExpectKeyword(string keyword)
    {
        if (Current.Type != TokenType.Keyword || Current.Text != keyword)
        {
            throw Fail($"Expected '{keyword}'", Current.Column);
        }

        _index++;
    }

    private void ExpectOperator(string symbol)
    {
        if (Current.Type != TokenType.Operator || Current.Text != symbol)
        {
            throw Fail($"Expected '{symbol}'", Current.Column);
        }

        _index++;
    }

    private void SkipToEndOfStatement()
    {
        while (Current.Type != TokenType.EndOfLine && Current.Type != TokenType.Colon)
        {
            _index++;
        }
    }

    private ParseFailure Fail(string message, int column) => new("BC1004", message, column);

    private sealed class ParseFailure(string code, string message, int column) : Exception(message)
    {
        public string Code { get; } = code;

        public int Column { get; } = column;
    }
}

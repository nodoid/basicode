using BasiCode4.Core;

namespace BasiCode4.Tests;

public class LexerParserTests
{
    private static List<Token> Lex(string text)
    {
        var bag = new DiagnosticBag();
        return Lexer.Tokenize(text, 1, 1000, bag);
    }

    private static IReadOnlyList<Statement> Parse(string text, out DiagnosticBag bag, int line = 1000)
    {
        bag = new DiagnosticBag();
        return Parser.ParseLine(text, line, 1, bag);
    }

    [Fact]
    public void LexesKeywordsNumbersStringsAndOperators()
    {
        var tokens = Lex("PRINT A1$ ; 12.5 <= B <> \"HI\" + 2 ^ 3");
        Assert.Contains(tokens, t => t.Type == TokenType.Keyword && t.Text == "PRINT");
        Assert.Contains(tokens, t => t.Type == TokenType.Identifier && t.Text == "A1$");
        Assert.Contains(tokens, t => t.Type == TokenType.Number && t.NumberValue == 12.5);
        Assert.Contains(tokens, t => t.Type == TokenType.Operator && t.Text == "<=");
        Assert.Contains(tokens, t => t.Type == TokenType.Operator && t.Text == "<>");
        Assert.Contains(tokens, t => t.Type == TokenType.String && t.Text == "HI");
        Assert.Contains(tokens, t => t.Type == TokenType.Operator && t.Text == "^");
        Assert.Equal(TokenType.EndOfLine, tokens[^1].Type);
    }

    [Theory]
    [InlineData("<", "<")]
    [InlineData(">", ">")]
    [InlineData("=", "=")]
    [InlineData("<=", "<=")]
    [InlineData(">=", ">=")]
    [InlineData("<>", "<>")]
    [InlineData("+", "+")]
    [InlineData("-", "-")]
    [InlineData("*", "*")]
    [InlineData("/", "/")]
    [InlineData("^", "^")]
    public void LexesAllOperators(string input, string expected)
    {
        var tokens = Lex(input);
        Assert.Equal(TokenType.Operator, tokens[0].Type);
        Assert.Equal(expected, tokens[0].Text);
    }

    [Fact]
    public void LexesRemainderOfRemAndData()
    {
        var rem = Lex("REM HELLO: WORLD");
        Assert.Equal(TokenType.Keyword, rem[0].Type);
        Assert.Equal(TokenType.RemText, rem[1].Type);
        Assert.Equal("HELLO: WORLD", rem[1].Text);

        var data = Lex("DATA 1,\"A\",B");
        Assert.Equal(TokenType.DataText, data[1].Type);
        Assert.Equal("1,\"A\",B", data[1].Text);
    }

    [Fact]
    public void ReportsUnterminatedStringAndUnknownCharacters()
    {
        var bag = new DiagnosticBag();
        var tokens = Lexer.Tokenize("PRINT \"ABC", 1, 10, bag);
        Assert.Equal("BC1001", bag.Items[0].Code);
        Assert.Equal(TokenType.String, tokens[1].Type);

        var unknown = new DiagnosticBag();
        Lexer.Tokenize("PRINT @", 1, 10, unknown);
        Assert.Contains(unknown.Items, d => d.Code == "BC1002");
    }

    [Fact]
    public void ParsesAssignmentsWithAndWithoutLet()
    {
        var statements = Parse("LET A = 1", out var bag);
        Assert.Empty(bag.Items);
        var let = Assert.IsType<LetStatement>(statements[0]);
        Assert.Equal("A", let.Name);
        Assert.False(let.IsString);

        var plain = Assert.IsType<LetStatement>(Parse("B$ = \"X\"", out _)[0]);
        Assert.Equal("B", plain.Name);
        Assert.True(plain.IsString);

        var array = Assert.IsType<LetStatement>(Parse("C(1, 2) = 3", out _)[0]);
        Assert.NotNull(array.Indices);
        Assert.Equal(2, array.Indices!.Count);
    }

    [Fact]
    public void ParsesPrintForms()
    {
        var empty = Assert.IsType<PrintStatement>(Parse("PRINT", out _)[0]);
        Assert.Empty(empty.Items);
        Assert.True(empty.NewLine);

        var suppressed = Assert.IsType<PrintStatement>(Parse("PRINT 1; 2;", out _)[0]);
        Assert.Equal(2, suppressed.Items.Count);
        Assert.False(suppressed.NewLine);

        var tab = Assert.IsType<PrintStatement>(Parse("PRINT TAB(5); A", out _)[0]);
        Assert.True(tab.Items[0].IsTab);

        // Archived listings use ',' as a separator; it loads as ';' with a portability warning.
        var comma = Parse("PRINT 1, 2", out var bag);
        var commaPrint = Assert.IsType<PrintStatement>(Assert.Single(comma));
        Assert.Equal(2, commaPrint.Items.Count);
        Assert.Contains(bag.Items, d => d.Code == "BC3023");
        Assert.False(bag.HasErrors);

        // PRINT with a leading separator or with the items run together still loads.
        var leading = Assert.IsType<PrintStatement>(Parse("PRINT; N; \" \"", out var leadingBag)[0]);
        Assert.Equal(2, leading.Items.Count);
        Assert.Empty(leadingBag.Items);

        var joined = Assert.IsType<PrintStatement>(Parse("PRINT HU$RIGHT$(B$(U), 1)", out var joinedBag)[0]);
        Assert.Equal(2, joined.Items.Count);
        Assert.Empty(joinedBag.Items);
    }

    [Fact]
    public void ParsesBroadcastInputAndIfForms()
    {
        var array = Assert.IsType<InputStatement>(Parse("INPUT G(I)", out _)[0]);
        Assert.Equal("G", array.Targets[0].Name);
        Assert.NotNull(array.Targets[0].Indices);

        // Some listings drop THEN entirely.
        var noThen = Assert.IsType<IfStatement>(Parse("IF A=1 GOTO 100", out _)[0]);
        Assert.Equal(100, noThen.TargetLine);

        // Others end the line at THEN.
        var empty = Assert.IsType<IfStatement>(Parse("IF A>1 THEN", out _)[0]);
        Assert.Empty(empty.Body);
    }

    [Fact]
    public void LexesExponentNumbers()
    {
        var assignment = Assert.IsType<LetStatement>(Parse("X = 1E-11 + 2.5E5", out var bag)[0]);
        var sum = Assert.IsType<BinaryExpr>(assignment.Value);
        Assert.Equal(1E-11, Assert.IsType<NumberExpr>(sum.Left).Value);
        Assert.Equal(2.5E5, Assert.IsType<NumberExpr>(sum.Right).Value);
        Assert.Empty(bag.Items);
    }

    [Fact]
    public void ParsesInputForms()
    {
        var plain = Assert.IsType<InputStatement>(Parse("INPUT A$", out _)[0]);
        Assert.Null(plain.Prompt);
        Assert.True(plain.Targets[0].IsString);

        var prompt = Assert.IsType<InputStatement>(Parse("INPUT \"NAME\"; A$", out _)[0]);
        Assert.Equal("NAME", prompt.Prompt);

        var list = Assert.IsType<InputStatement>(Parse("INPUT U,M,S$", out _)[0]);
        Assert.Equal(3, list.Targets.Count);
        Assert.Equal(["U", "M", "S"], list.Targets.Select(t => t.Name));
        Assert.True(list.Targets[2].IsString);
    }

    [Fact]
    public void ParsesControlFlowStatements()
    {
        Assert.Equal(100, Assert.IsType<GotoStatement>(Parse("GOTO 100", out _)[0]).TargetLine);
        Assert.Equal(200, Assert.IsType<GosubStatement>(Parse("GOSUB 200", out _)[0]).TargetLine);
        Assert.IsType<ReturnStatement>(Parse("RETURN", out _)[0]);
        Assert.IsType<EndStatement>(Parse("END", out _)[0]);
        Assert.IsType<StopStatement>(Parse("STOP", out _)[0]);
        Assert.IsType<RunStatement>(Parse("RUN", out _)[0]);
        Assert.IsType<RestoreStatement>(Parse("RESTORE", out _)[0]);

        var jump = Assert.IsType<IfStatement>(Parse("IF A > 1 THEN 200", out _)[0]);
        Assert.Equal(200, jump.TargetLine);

        var body = Assert.IsType<IfStatement>(Parse("IF A THEN PRINT 1: PRINT 2", out _)[0]);
        Assert.Null(body.TargetLine);
        Assert.Equal(2, body.Body.Count);

        var choice = Assert.IsType<IfStatement>(Parse("IF A THEN PRINT 1 ELSE PRINT 2", out _)[0]);
        Assert.Null(choice.TargetLine);
        Assert.Single(choice.Body);
        Assert.Single(choice.ElseBody!);

        var jumpElse = Assert.IsType<IfStatement>(Parse("IF A THEN 100 ELSE 200", out _)[0]);
        Assert.Equal(100, jumpElse.TargetLine);
        Assert.Equal(200, jumpElse.ElseTargetLine);

        var onGoto = Assert.IsType<OnStatement>(Parse("ON A GOTO 100, 200", out _)[0]);
        Assert.False(onGoto.IsGosub);
        Assert.Equal(2, onGoto.Targets.Count);

        var onGosub = Assert.IsType<OnStatement>(Parse("ON 1 GOSUB 300", out _)[0]);
        Assert.True(onGosub.IsGosub);
    }

    [Fact]
    public void ParsesLoops()
    {
        var loop = Assert.IsType<ForStatement>(Parse("FOR I = 1 TO 10 STEP 2", out _)[0]);
        Assert.Equal("I", loop.Name);
        Assert.NotNull(loop.Step);

        var plain = Assert.IsType<ForStatement>(Parse("FOR J = 1 TO 2", out _)[0]);
        Assert.Null(plain.Step);

        Assert.Equal(["I"], Assert.IsType<NextStatement>(Parse("NEXT I", out _)[0]).Names);
        Assert.Empty(Assert.IsType<NextStatement>(Parse("NEXT", out _)[0]).Names);
        Assert.Equal(
            ["J", "I"],
            Assert.IsType<NextStatement>(Parse("NEXT J, I", out _)[0]).Names);
    }

    [Fact]
    public void DropsPrecisionMarkersFromNamesAndLiterals()
    {
        var tokens = Lex("SR#=36525!: PRINT SR!; 1.5#; Z$");

        Assert.DoesNotContain(tokens, t => t.Text.Contains('#') || t.Text.Contains('!'));
        Assert.Equal(2, tokens.Count(t => t.Type == TokenType.Identifier && t.Text == "SR"));
        Assert.Contains(tokens, t => t.Type == TokenType.Identifier && t.Text == "Z$");
        Assert.Contains(tokens, t => t.Type == TokenType.Number && t.NumberValue == 36525);
        Assert.Contains(tokens, t => t.Type == TokenType.Number && t.NumberValue == 1.5);
    }

    [Fact]
    public void KeepsDecorationAndMachineCommandsAsComments()
    {
        var decoration = Parse("##########", out var decorationBag);
        Assert.IsType<RemStatement>(Assert.Single(decoration));
        Assert.Contains(decorationBag.Items, d => d.Code == "BC1010");

        var command = Parse("*GDUMP", out var commandBag);
        Assert.Equal("*GDUMP", Assert.IsType<RemStatement>(Assert.Single(command)).Text);
        Assert.Contains(commandBag.Items, d => d.Code == "BC1011");
    }

    [Fact]
    public void SplitsAVariableFromTheKeywordThatFollowsIt()
    {
        var branch = Assert.IsType<IfStatement>(Parse("IFA3=ATHEN GOTO6690", out var bag)[0]);
        Assert.Equal(6690, Assert.IsType<GotoStatement>(branch.Body[0]).TargetLine);
        Assert.Empty(bag.Items);
    }

    [Fact]
    public void ParsesStatementsWrittenWithoutASeparator()
    {
        var statements = Parse("GOSUB100PRINT\"X\"", out var bag);

        Assert.Equal(2, statements.Count);
        Assert.IsType<GosubStatement>(statements[0]);
        Assert.IsType<PrintStatement>(statements[1]);
        Assert.Empty(bag.Items);
    }

    [Fact]
    public void PrintCanEndWhereAFollowingStatementStarts()
    {
        var statements = Parse("PRINT B$; GOSUB100", out var bag);

        Assert.Equal(2, statements.Count);
        Assert.False(Assert.IsType<PrintStatement>(statements[0]).NewLine);
        Assert.IsType<GosubStatement>(statements[1]);
        Assert.Empty(bag.Items);
    }

    [Fact]
    public void ParsesDimReadDataAndDef()
    {
        var dim = Assert.IsType<DimStatement>(Parse("DIM A(10), B$(2, 3)", out _)[0]);
        Assert.Equal(2, dim.Arrays.Count);
        Assert.True(dim.Arrays[1].IsString);
        Assert.Equal(2, dim.Arrays[1].Bounds.Count);

        var read = Assert.IsType<ReadStatement>(Parse("READ A, B$(1)", out _)[0]);
        Assert.Equal(2, read.Targets.Count);
        Assert.NotNull(read.Targets[1].Indices);

        var data = Assert.IsType<DataStatement>(Parse("DATA 1, \"X\", -2.5, HELLO", out _)[0]);
        Assert.Equal(4, data.Values.Count);
        Assert.Equal(1, data.Values[0].Number);
        Assert.Equal("X", data.Values[1].Text);
        Assert.Equal(-2.5, data.Values[2].Number);
        Assert.Equal("HELLO", data.Values[3].Text);

        var function = Assert.IsType<DefFnStatement>(Parse("DEF FNA(X) = X + 1", out _)[0]);
        Assert.Equal("FNA", function.Name);
        Assert.Equal("X", function.Parameter);

        var spaced = Assert.IsType<DefFnStatement>(Parse("DEF FN A(X) = X", out _)[0]);
        Assert.Equal("FNA", spaced.Name);

        var emptyData = Assert.IsType<DataStatement>(Parse("DATA", out _)[0]);
        Assert.Empty(emptyData.Values);
    }

    [Fact]
    public void ParsesRemComments()
    {
        Assert.Equal("HELLO", Assert.IsType<RemStatement>(Parse("REM HELLO", out _)[0]).Text);
        Assert.Equal(string.Empty, Assert.IsType<RemStatement>(Parse("REM", out _)[0]).Text);
    }

    [Fact]
    public void ParsesExpressionPrecedence()
    {
        var print = Assert.IsType<PrintStatement>(Parse("PRINT 1 + 2 * 3 ^ 2", out _)[0]);
        var add = Assert.IsType<BinaryExpr>(print.Items[0].Expression);
        Assert.Equal(BinaryOperator.Add, add.Operator);
        var multiply = Assert.IsType<BinaryExpr>(add.Right);
        Assert.Equal(BinaryOperator.Multiply, multiply.Operator);
        var power = Assert.IsType<BinaryExpr>(multiply.Right);
        Assert.Equal(BinaryOperator.Power, power.Operator);

        var logical = Assert.IsType<PrintStatement>(Parse("PRINT NOT A = 1 AND B OR C", out _)[0]);
        Assert.Equal(BinaryOperator.Or, Assert.IsType<BinaryExpr>(logical.Items[0].Expression).Operator);

        var grouped = Assert.IsType<PrintStatement>(Parse("PRINT (1 + 2) * 3", out _)[0]);
        Assert.Equal(BinaryOperator.Multiply, Assert.IsType<BinaryExpr>(grouped.Items[0].Expression).Operator);

        var unary = Assert.IsType<PrintStatement>(Parse("PRINT -A", out _)[0]);
        Assert.Equal(UnaryOperator.Negate, Assert.IsType<UnaryExpr>(unary.Items[0].Expression).Operator);

        var functions = Assert.IsType<PrintStatement>(Parse("PRINT ABS(-1); LEFT$(\"AB\", 1); MID$(\"ABC\", 2, 1)", out _)[0]);
        Assert.Equal(3, functions.Items.Count);
    }

    [Fact]
    public void ParsesArrayExpressionsAndCalls()
    {
        var print = Assert.IsType<PrintStatement>(Parse("PRINT A(1, 2); FNX(3)", out _)[0]);
        Assert.IsType<ArrayExpr>(print.Items[0].Expression);
        Assert.IsType<CallExpr>(print.Items[1].Expression);

        var call = Assert.IsType<PrintStatement>(Parse("PRINT FNX(3)", out _)[0]);
        var function = Assert.IsType<CallExpr>(call.Items[0].Expression);
        Assert.Equal("FNX", function.Name);
    }

    [Theory]
    [InlineData("X =")]
    [InlineData("GOTO")]
    [InlineData("GOSUB A")]
    [InlineData("FOR I$ = 1 TO 2")]
    [InlineData("FOR I = 1 TO 2 STEP")]
    [InlineData("DIM A")]
    [InlineData("DIM A(1")]
    [InlineData("READ")]
    [InlineData("ON A PRINT 1")]
    [InlineData("ON 1 GOTO")]
    [InlineData("DEF FNA(X)")]
    [InlineData("DEF FNA X = 1")]
    [InlineData("DEF FNA(X) =")]
    [InlineData("ABS(1, 2)")]
    [InlineData("MID$(\"A\")")]
    [InlineData("MID$(\"A\", 1, 2, 3)")]
    [InlineData("TAB(1)")]
    [InlineData("? 1")]
    [InlineData("PRINT 1 )")]
    public void ReportsSyntaxErrors(string source)
    {
        var bag = new DiagnosticBag();
        Parser.ParseLine(source, 1010, 1, bag);
        Assert.True(bag.HasErrors, $"Expected an error for '{source}'");
    }

    [Fact]
    public void SkipsLeadingColonsAndReportsFunctionArityInExpressions()
    {
        var leading = Parse(": PRINT 1", out var leadingBag);
        Assert.Empty(leadingBag.Items);
        Assert.Single(leading);

        var arity = new DiagnosticBag();
        Parser.ParseLine("PRINT ABS(1, 2)", 10, 1, arity);
        Assert.Contains(arity.Items, d => d.Code == "BC1004");

        var midArity = new DiagnosticBag();
        Parser.ParseLine("PRINT MID$(\"A\", 1, 2, 3)", 10, 1, midArity);
        Assert.Contains(midArity.Items, d => d.Code == "BC1004");

        var midTooFew = new DiagnosticBag();
        Parser.ParseLine("PRINT MID$(\"A\")", 10, 1, midTooFew);
        Assert.Contains(midTooFew.Items, d => d.Code == "BC1004");
    }

    [Fact]
    public void ReportsMissingKeywordsAndRangeViolations()
    {
        Assert.True(ErrorsOf("FOR I = 1 2").Count > 0);
        Assert.True(ErrorsOf("GOTO 0").Count > 0);
        Assert.True(ErrorsOf("GOTO 40000").Count > 0);
        Assert.True(ErrorsOf("DEF FNA(X$) = 1").Count > 0);
        Assert.True(ErrorsOf("DEF (X) = 1").Count > 0);
    }

    private static List<Diagnostic> ErrorsOf(string source)
    {
        var bag = new DiagnosticBag();
        Parser.ParseLine(source, 1010, 1, bag);
        return bag.Items.Where(d => d.Severity == DiagnosticSeverity.Error).ToList();
    }

    [Fact]
    public void StopsParsingAfterUnexpectedTrailingToken()
    {
        var bag = new DiagnosticBag();
        Parser.ParseLine("X = 1 Y", 10, 1, bag);
        Assert.Contains(bag.Items, d => d.Code == "BC1003");
    }

    [Fact]
    public void KeywordWithoutParensIsNotAFunctionCall()
    {
        var bag = new DiagnosticBag();
        Parser.ParseLine("PRINT ABS", 10, 1, bag);
        Assert.True(bag.HasErrors);
    }

    [Fact]
    public void SplitsUnspacedKeywordsVariablesAndLiterals()
    {
        var tokens = Lex("FORI=1TO10").Where(t => t.Type != TokenType.EndOfLine).ToArray();

        Assert.Equal(
            ["FOR", "I", "=", "1", "TO", "10"],
            tokens.Select(t => t.Text).ToArray());
        Assert.Equal(
            [
                TokenType.Keyword, TokenType.Identifier, TokenType.Operator,
                TokenType.Number, TokenType.Keyword, TokenType.Number,
            ],
            tokens.Select(t => t.Type).ToArray());
    }

    [Theory]
    [InlineData("GOTO20")]
    [InlineData("GOSUB6000")]
    [InlineData("PRINTA")]
    [InlineData("DIMM$(12)")]
    [InlineData("IFIN=74THEN1070")]
    [InlineData("NEXTI")]
    [InlineData("INPUTDA")]
    public void LexesUnspacedSourceWithoutErrors(string text)
    {
        var bag = new DiagnosticBag();
        var tokens = Lexer.Tokenize(text, 1, 1010, bag);

        Assert.False(bag.HasErrors);
        Assert.Contains(tokens, t => t.Type == TokenType.Keyword);
    }

    [Fact]
    public void KeepsUnknownWordsAsOneIdentifier()
    {
        var tokens = Lex("FOO");
        Assert.Contains(tokens, t => t.Type == TokenType.Identifier && t.Text == "FOO");
    }

    [Fact]
    public void LexesLeadingDecimalPointNumbers()
    {
        var tokens = Lex("X=.75*2");
        Assert.Contains(tokens, t => t.Type == TokenType.Number && t.NumberValue == 0.75);
    }

    [Fact]
    public void InterpretsUnspacedProgram()
    {
        var output = TestSupport.Run("1000 A=250:GOTO20:REM TEST\n1010 PRINT\"HI\":GOTO950", out _);
        Assert.Contains("HI", output);
    }
}

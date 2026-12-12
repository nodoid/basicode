using BasiCode4.Core;

namespace BasiCode4.Tests;

public class FunctionTests
{
    private static string Program(params string[] body) =>
        string.Join("\n", new[] { TestSupport.Header }.Concat(body).Append("1999 GOTO 950"));

    [Fact]
    public void EvaluatesEveryStandardFunction()
    {
        var output = TestSupport.Run(Program(
            "1010 PRINT ABS(-3)",
            "1020 PRINT ATN(0)",
            "1030 PRINT COS(0)",
            "1040 PRINT EXP(0)",
            "1050 PRINT INT(2.9)",
            "1060 PRINT LOG(1)",
            "1070 PRINT SGN(-5)",
            "1080 PRINT SIN(0)",
            "1090 PRINT SQR(9)",
            "1100 PRINT TAN(0)",
            "1110 PRINT ASC(\"A\")",
            "1120 PRINT CHR$(65)",
            "1130 PRINT LEN(\"ABC\")",
            "1140 PRINT VAL(\"12.5\")",
            "1150 PRINT LEFT$(\"ABCD\", 2)",
            "1160 PRINT RIGHT$(\"ABCD\", 2)",
            "1170 PRINT MID$(\"ABCD\", 2)",
            "1180 PRINT MID$(\"ABCD\", 2, 2)",
            "1190 PRINT +5",
            "1200 PRINT 2 ^ 3 ^ 2",
            "1210 PRINT 10 / 4; 10 <> 9; 1 < 2; 2 > 1; 1 <= 1; 2 >= 2",
            "1220 PRINT -(2 ^ 2)",
            "1230 PRINT NOT 1",
            "1240 DEF FNS(X) = X * X",
            "1250 PRINT FNS(7)"), out _);

        Assert.Equal(
            new[]
            {
                "3", "0", "1", "1", "2", "0", "-1", "0", "3", "0",
                "65", "A", "3", "12.5", "AB", "CD", "BCD", "BC", "5", "512",
                "2.511111", "-4", "0", "49",
            },
            output.TrimEnd('\n').Split('\n'));
    }

    [Fact]
    public void RightWithOneArgumentReturnsTheLastCharacter()
    {
        var output = TestSupport.Run(Program("1010 PRINT RIGHT$(\"ABCD\")"), out _);
        Assert.Equal("D\n", output);
    }

    [Theory]
    [InlineData("ABS(\"X\")", "Numeric argument")]
    [InlineData("ASC(1)", "String argument")]
    [InlineData("ASC(\"\")", "ASC")]
    [InlineData("CHR$(300)", "CHR$")]
    [InlineData("CHR$(-1)", "CHR$")]
    [InlineData("CHR$(1.5)", "CHR$")]
    [InlineData("LEN(1)", "String argument")]
    [InlineData("LOG(0)", "LOG")]
    [InlineData("SQR(-1)", "SQR")]
    [InlineData("RIGHT$(\"A\", 0)", "RIGHT$")]
    [InlineData("RIGHT$(\"A\", 300)", "RIGHT$")]
    [InlineData("MID$(\"ABC\", 0)", "MID$")]
    [InlineData("MID$(\"ABC\", 4)", "MID$")]
    [InlineData("MID$(\"ABC\", 1, 4)", "MID$")]
    [InlineData("MID$(\"ABC\", 1, 0)", "MID$")]
    public void ReportsFunctionErrors(string call, string message)
    {
        var error = TestSupport.RunFails(Program("1010 PRINT " + call));
        Assert.Contains(message, error.Message);
    }

    [Fact]
    public void ReadsValLikeBasicAndClampsLeft()
    {
        var output = TestSupport.Run(Program(
            "1010 PRINT VAL(\"12.5KG\"); VAL(\"\"); VAL(\"ABC\")",
            "1020 PRINT \"[\" + LEFT$(\"AB\", 0) + \"]\"",
            "1030 PRINT \"[\" + LEFT$(\"AB\", 9) + \"]\"",
            "1040 PRINT \"[\" + LEFT$(\"AB\", 1.5) + \"]\""), out _);
        Assert.Equal("12.500\n[]\n[AB]\n[A]\n", output);
    }

    [Fact]
    public void UserFunctionsRequireNumericArgumentsAndRestoreParameters()
    {
        var error = TestSupport.RunFails(Program(
            "1010 DEF FNS(X) = X * X",
            "1020 PRINT FNS(\"X\")"));
        Assert.Contains("Numeric argument", error.Message);

        var output = TestSupport.Run(Program(
            "1010 X = 9",
            "1020 DEF FNS(X) = X + 1",
            "1030 PRINT FNS(1); X"), out _);
        Assert.Equal("29\n", output);
    }

    [Fact]
    public void EndAndStopTerminate()
    {
        Assert.Equal("A\n", TestSupport.Run(Program("1010 PRINT \"A\": END"), out _));
        Assert.Equal("B\n", TestSupport.Run(Program("1010 PRINT \"B\": STOP"), out _));
    }

    [Fact]
    public void InitialisationFallsBackToTheFirstLineAfterTheHeader()
    {
        var output = TestSupport.Run(Program("1020 PRINT \"LATER\"", "1030 GOTO 950"), out _);
        Assert.Equal("LATER\n", output);
    }

    [Fact]
    public void ReportsNumericOperatorAndBoundTypeErrors()
    {
        var unary = TestSupport.RunFails(Program("1010 A$ = \"X\": PRINT -A$"));
        Assert.Contains("Numeric operator applied to a string", unary.Message);

        var bound = TestSupport.RunFails(
            "1000 A=1000: GOTO 20: REM T\n" +
            "1010 DIM A(\"X\")\n" +
            "1020 GOTO 950");
        Assert.Contains("must be numeric", bound.Message);
    }

    [Fact]
    public void SystemRandomSourceProducesFractions()
    {
        var seeded = new SystemRandomSource(new Random(1234));
        Assert.InRange(seeded.NextDouble(), 0, 0.999999);
        Assert.InRange(new SystemRandomSource().NextDouble(), 0, 0.999999);
    }

    [Fact]
    public void RuntimeErrorsCarryLineNumbers()
    {
        var error = TestSupport.RunFails(Program("1010 PRINT 1 / 0"));
        Assert.Equal(1010, error.LineNumber);
        Assert.Contains("Line 1010", error.Message);
    }

    [Fact]
    public void HandWrittenTreesCoverDefensiveFailures()
    {
        Assert.Contains("Unsupported statement", RunNode(new UnknownStatement()).Message);
        Assert.Contains(
            "Unsupported expression",
            RunNode(new LetStatement("A", false, null, new UnknownExpression())).Message);
        Assert.Contains(
            "Unknown unary operator",
            RunNode(new LetStatement("A", false, null, new UnaryExpr((UnaryOperator)99, new NumberExpr(1)))).Message);
        Assert.Contains(
            "Unknown binary operator",
            RunNode(new LetStatement(
                "A",
                false,
                null,
                new BinaryExpr((BinaryOperator)99, new NumberExpr(1), new NumberExpr(2)))).Message);
        Assert.Contains(
            "Unknown function NOPE",
            RunNode(new LetStatement("A", false, null, new CallExpr("NOPE", []))).Message);
    }

    private static BasicRuntimeException RunNode(Statement statement)
    {
        var program = new BasicProgram([new ProgramLine(1000, [statement], "1000")], []);
        var interpreter = new Interpreter(program, new StringTerminal());
        return Assert.Throws<BasicRuntimeException>(() => interpreter.Run());
    }

    private sealed record UnknownStatement : Statement;

    private sealed record UnknownExpression : Expr;
}

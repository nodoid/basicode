using BasiCode4.Core;

namespace BasiCode4.Tests;

public class FormatterTests
{
    private const string Source =
        "1000 A=1000:GOTO 20:REM TEST\n" +
        "1010 FOR I=1 TO 3\n" +
        "1020 PRINT I;\n" +
        "1030 NEXT I\n" +
        "1040 DATA \"A\",1\n" +
        "1050 GOTO 950";

    [Fact]
    public void RefusesToWriteElse()
    {
        var result = Formatter.Format(TestSupport.Program(
            TestSupport.Header,
            "1010 IF A THEN PRINT 1 ELSE PRINT 2",
            "1020 GOTO 950"), "\n");

        Assert.False(result.Success);
        Assert.Contains(result.Diagnostics, d => d.Code == "BC4002");
    }

    [Fact]
    public void FormatsCanonicalProgram()
    {
        var result = Formatter.Format(TestSupport.Program(Source), "\n");
        Assert.True(result.Success);
        Assert.Equal(
            "1000 A = 1000: GOTO 20: REM TEST\n" +
            "1010 FOR I = 1 TO 3\n" +
            "1020 PRINT I;\n" +
            "1030 NEXT I\n" +
            "1040 DATA \"A\", 1\n" +
            "1050 GOTO 950\n",
            result.Text);
    }

    [Theory]
    [InlineData(Formatter.CrLf)]
    [InlineData(Formatter.Cr)]
    [InlineData(Formatter.Lf)]
    public void UsesTheRequestedLineEnding(string newline)
    {
        var result = Formatter.Format(TestSupport.Program(Source), newline);
        Assert.True(result.Success);
        Assert.EndsWith(newline, result.Text);
        Assert.DoesNotContain("\n\n", result.Text);
    }

    [Fact]
    public void FormatsEveryStatementKind()
    {
        var source =
            "1000 A=1000:GOTO 20:REM T\n" +
            "1010 LET A=1: A(0)=2: A$(1)=\"X\"\n" +
            "1020 PRINT TAB(2); A; \"Y\";\n" +
            "1030 INPUT \"P\"; A$\n" +
            "1040 GOSUB 2000\n" +
            "1050 IF A THEN 2000\n" +
            "1060 IF A THEN PRINT \"T\": PRINT \"F\"\n" +
            "1070 FOR I=1 TO 2 STEP 1\n" +
            "1080 NEXT I\n" +
            "1090 REM COMMENT\n" +
            "1100 STOP\n" +
            "1110 RUN\n" +
            "1120 DIM A(2), B$(1)\n" +
            "1130 READ A, B$(1)\n" +
            "1140 DATA 1, \"X\"\n" +
            "1150 RESTORE\n" +
            "1160 ON 1 GOTO 2000, 2010\n" +
            "1170 DEF FNA(X) = X + 1\n" +
            "1180 IF 0 THEN PRINT \"NO\"\n" +
            "1190 GOTO 950\n" +
            "2000 RETURN\n" +
            "2010 REM UNUSED\n";

        var result = Formatter.Format(TestSupport.Program(source), "\n");
        Assert.True(result.Success);
        Assert.Contains("1010 A = 1: A(0) = 2: A$(1) = \"X\"", result.Text);
        Assert.Contains("1020 PRINT TAB(2); A; \"Y\";", result.Text);
        Assert.Contains("1030 INPUT \"P\"; A$", result.Text);
        Assert.Contains("1040 GOSUB 2000", result.Text);
        Assert.Contains("1050 IF A THEN 2000", result.Text);
        Assert.Contains("1060 IF A THEN PRINT \"T\": PRINT \"F\"", result.Text);
        Assert.Contains("1070 FOR I = 1 TO 2 STEP 1", result.Text);
        Assert.Contains("1080 NEXT I", result.Text);
        Assert.Contains("1090 REM COMMENT", result.Text);
        Assert.Contains("1100 STOP", result.Text);
        Assert.Contains("1110 RUN", result.Text);
        Assert.Contains("1120 DIM A(2), B$(1)", result.Text);
        Assert.Contains("1130 READ A, B$(1)", result.Text);
        Assert.Contains("1140 DATA 1, \"X\"", result.Text);
        Assert.Contains("1150 RESTORE", result.Text);
        Assert.Contains("1160 ON 1 GOTO 2000, 2010", result.Text);
        Assert.Contains("1170 DEF FNA(X) = X + 1", result.Text);
        Assert.Contains("2000 RETURN", result.Text);
    }

    [Fact]
    public void FormatsEmptyRemAndBareNext()
    {
        var result = Formatter.Format(TestSupport.Program(
            "1000 A=1000: GOTO 20: REM T\n" +
            "1010 REM\n" +
            "1020 NEXT\n" +
            "1030 GOTO 950"), "\n");
        Assert.Contains("1010 REM\n", result.Text);
        Assert.Contains("1020 NEXT\n", result.Text);
    }

    [Fact]
    public void FormattingPreservesExpressionSemantics()
    {
        var source =
            "1000 A=1000: GOTO 20: REM T\n" +
            "1010 PRINT 1 - (2 - 3)\n" +
            "1020 PRINT (1 + 2) * 3\n" +
            "1030 PRINT 2 ^ (3 ^ 2)\n" +
            "1040 PRINT -(2 ^ 2)\n" +
            "1050 PRINT 1 = 1 AND 2 = 2 OR 0\n" +
            "1060 PRINT NOT 1 = 2\n" +
            "1070 PRINT (1 + 2) ^ 2\n" +
            "1080 GOTO 950";

        var original = TestSupport.Program(source);
        var formatted = Formatter.Format(original, "\n");
        Assert.True(formatted.Success);

        var originalOutput = TestSupport.Run(source, out _);
        var formattedOutput = TestSupport.RunRaw(formatted.Text, out _);
        Assert.Equal(originalOutput, formattedOutput);
    }

    [Fact]
    public void FormatsArraysFunctionsUnaryAndAllBinaryOperators()
    {
        var source =
            "1000 A=1000: GOTO 20: REM T\n" +
            "1010 PRINT A(1, 2)\n" +
            "1020 PRINT ABS(-1); MID$(\"ABC\", 1, 2)\n" +
            "1030 PRINT +5\n" +
            "1040 PRINT (2 ^ 3) ^ 2\n" +
            "1050 PRINT 1 / 2; 1 <> 2; 1 < 2; 2 > 1; 1 <= 2; 2 >= 1\n" +
            "1060 END\n" +
            "1070 GOTO 950";

        var result = Formatter.Format(TestSupport.Program(source), "\n");
        Assert.True(result.Success);
        Assert.Contains("1010 PRINT A(1, 2)", result.Text);
        Assert.Contains("1020 PRINT ABS(-1); MID$(\"ABC\", 1, 2)", result.Text);
        Assert.Contains("1030 PRINT +5", result.Text);
        Assert.Contains("1040 PRINT (2 ^ 3) ^ 2", result.Text);
        Assert.Contains("1050 PRINT 1 / 2; 1 <> 2; 1 < 2; 2 > 1; 1 <= 2; 2 >= 1", result.Text);
        Assert.Contains("1060 END", result.Text);
    }

    [Fact]
    public void RejectsUnknownTreeNodes()
    {
        var statementLine = new ProgramLine(1000, [new UnknownStatement()], "1000");
        Assert.Throws<InvalidOperationException>(() => Formatter.FormatLine(statementLine));

        var expressionLine = new ProgramLine(1000, [new LetStatement("A", false, null, new UnknownExpression())], "1000");
        Assert.Throws<InvalidOperationException>(() => Formatter.FormatLine(expressionLine));

        var unaryLine = new ProgramLine(
            1000,
            [new LetStatement("A", false, null, new UnaryExpr((UnaryOperator)99, new NumberExpr(1)))],
            "1000");
        Assert.Throws<InvalidOperationException>(() => Formatter.FormatLine(unaryLine));

        var binaryLine = new ProgramLine(
            1000,
            [new LetStatement(
                "A",
                false,
                null,
                new BinaryExpr((BinaryOperator)99, new NumberExpr(1), new NumberExpr(2)))],
            "1000");
        Assert.Throws<InvalidOperationException>(() => Formatter.FormatLine(binaryLine));
    }

    private sealed record UnknownStatement : Statement;

    private sealed record UnknownExpression : Expr;

    [Fact]
    public void ReportsLinesThatCannotFitInSixtyCharacters()
    {
        var source =
            "1000 A=1000: GOTO 20: REM T\n" +
            "1010 PRINT \"" + new string('X', 55) + "\"\n" +
            "1020 GOTO 950";
        var program = TestSupport.Load(source).Program!;
        var result = Formatter.Format(program, "\n");
        Assert.False(result.Success);
        Assert.Contains("BC4001", result.Diagnostics.Select(d => d.Code));
    }

    [Fact]
    public void CanWriteLongLinesWhenTheCallerAllowsThem()
    {
        var source =
            "1000 A=1000: GOTO 20: REM T\n" +
            "1010 PRINT \"" + new string('X', 55) + "\"\n" +
            "1020 GOTO 950";
        var program = TestSupport.Load(source).Program!;

        var result = Formatter.Format(program, "\n", allowLongLines: true);

        Assert.True(result.Success);
        Assert.DoesNotContain("BC4001", result.Diagnostics.Select(d => d.Code));
        Assert.Contains(new string('X', 55), result.Text);
    }
}

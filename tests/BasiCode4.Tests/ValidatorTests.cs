using BasiCode4.Core;

namespace BasiCode4.Tests;

public class ValidatorTests
{
    private const string Header = "1000 A=1000: GOTO 20: REM TEST";

    private static LoadResult Load(params string[] lines) => TestSupport.Load(string.Join("\n", lines));

    [Fact]
    public void AcceptsAValidProgramWithoutDiagnostics()
    {
        var result = Load(
            Header,
            "1010 PRINT \"HI\"",
            "1020 GOTO 950");
        Assert.True(result.Success);
        Assert.Empty(result.Diagnostics);
    }

    [Fact]
    public void WarnsAboutHeaderAndStartLine()
    {
        Assert.Contains("BC3003", TestSupport.Warnings(Load("1010 GOTO 950")));
        Assert.Contains("BC3004", TestSupport.Warnings(Load(
            "1000 A$ = 1: GOTO 20",
            "1010 GOTO 950")));
        Assert.Contains("BC3005", TestSupport.Warnings(Load(
            Header,
            "1020 GOTO 950")));
        Assert.Contains("BC3002", TestSupport.Warnings(Load(
            Header,
            "1010 PRINT 1")));
    }

    [Fact]
    public void AcceptsTheStandardHeaderAndTerminator()
    {
        var result = Load(Header, "1010 GOTO 950");
        Assert.True(result.Success);
        Assert.Empty(result.Diagnostics);
    }

    [Theory]
    [InlineData("1010 GOTO 2000", "BC3020")]
    [InlineData("1010 GOSUB 999", "BC3021")]
    [InlineData("1010 GOTO 100", "BC3022")]
    [InlineData("1010 DIM A(1, 2, 3)", "BC3010")]
    [InlineData("1010 PRINT A(1, 2, 3)", "BC3010")]
    [InlineData("1010 READ A(1, 2, 3)", "BC3010")]
    [InlineData("1010 ON 1 GOTO 2000", "BC3020")]
    [InlineData("1010 O1 = 1", "BC3019")]
    [InlineData("1010 AS = 1", "BC3019")]
    [InlineData("1010 COUNT = 1", "BC3018")]
    [InlineData("1010 PRINT FNZ(1)", "BC3016")]
    [InlineData("1010 DEF ABC(X) = X", "BC3014")]
    public void ReportsPortabilityErrors(string line, string code)
    {
        var result = Load(Header, line, "1020 GOTO 950");
        Assert.Contains(code, TestSupport.Errors(result));
        Assert.False(result.Success);
    }

    [Theory]
    [InlineData("1010 NEXT", "BC3012")]
    [InlineData("1010 INPUT \"?\"; A", "BC3011")]
    [InlineData("1010 PRINT MID$(\"ABC\", 2)", "BC3017")]
    [InlineData("1010 DIM A(N)", "BC3013")]
    public void ReportsPortabilityWarnings(string line, string code)
    {
        var result = Load(Header, line, "1020 GOTO 950");
        Assert.Contains(code, TestSupport.Warnings(result));
        Assert.True(result.Success);
    }

    [Fact]
    public void RejectsDefFnAsPartOfACompoundLine()
    {
        var result = Load(Header, "1010 DEF FNA(X) = X: PRINT 1", "1020 GOTO 950");
        Assert.Contains("BC3001", TestSupport.Errors(result));
    }

    [Fact]
    public void RejectsOverlongStringLiterals()
    {
        var line = "1010 PRINT \"" + new string('A', 256) + "\"";
        var result = TestSupport.Load(Header + "\n" + line + "\n1030 GOTO 950");
        Assert.Contains("BC3015", TestSupport.Errors(result));
    }

    [Fact]
    public void RejectsAssignmentsWithMoreThanTwoIndices()
    {
        var result = Load(Header, "1010 A(1, 2, 3) = 1", "1020 GOTO 950");
        Assert.Contains("BC3010", TestSupport.Errors(result));
    }

    [Fact]
    public void RejectsEmptyNumberedLines()
    {
        var result = Load(Header, "1010", "1020 GOTO 950");
        Assert.Contains("BC3000", TestSupport.Errors(result));
    }

    [Fact]
    public void AllowsSystemVariablesAndRuntimeRoutines()
    {
        var result = Load(
            Header,
            "1010 HO = 1: VE = 2: SR$ = \"A\": IN$ = \"\"",
            "1020 GOSUB 300: GOSUB 400",
            "1030 GOTO 950");
        Assert.True(result.Success);
        Assert.Empty(TestSupport.Errors(result));
    }

    [Fact]
    public void AcceptsOnGotoAndOnGosubTargets()
    {
        var result = Load(
            Header,
            "1010 ON 1 GOTO 1020",
            "1020 ON 1 GOSUB 1030",
            "1030 GOTO 950");
        Assert.True(result.Success);
    }
}

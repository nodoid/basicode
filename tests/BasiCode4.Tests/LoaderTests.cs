using System.Text;
using BasiCode4.Core;

namespace BasiCode4.Tests;

public class LoaderTests
{
    [Fact]
    public void ParsesValidProgramWithAllLineEndings()
    {
        var text = "1000 A=1000: GOTO 20: REM T\r\n1010 PRINT \"HI\"\r\n1020 GOTO 950\r\n";
        var result = TestSupport.Load(text);
        Assert.True(result.Success);
        Assert.Equal(3, result.Program!.Lines.Count);
        Assert.Equal(3, result.Program.Lines[0].Statements.Count);
        Assert.Empty(result.Diagnostics);

        var cr = TestSupport.Load(text.Replace("\r\n", "\r", StringComparison.Ordinal));
        Assert.True(cr.Success);

        var lf = TestSupport.Load(text.Replace("\r\n", "\n", StringComparison.Ordinal));
        Assert.True(lf.Success);
    }

    [Fact]
    public void StripsByteOrderMark()
    {
        var result = TestSupport.Load("\uFEFF1000 A=1000: GOTO 20: REM T\n1010 GOTO 950");
        Assert.True(result.Success);
    }

    [Fact]
    public void AllowsLeadingSpacesBeforeLineNumbers()
    {
        var result = TestSupport.Load("  1000 A=1000: GOTO 20: REM T\n  1010 GOTO 950");
        Assert.True(result.Success);
    }

    [Fact]
    public void IgnoresBlankLines()
    {
        var result = TestSupport.Load("\n\n1000 A=1000: GOTO 20: REM T\n\n1010 GOTO 950\n\n");
        Assert.True(result.Success);
    }

    [Fact]
    public void ReportsLineLengthTabAndAsciiErrors()
    {
        var longLine = "1000 A=1000: GOTO 20: REM " + new string('X', 45);
        Assert.Contains("BC2003", TestSupport.Errors(TestSupport.Load(longLine)));
        Assert.Contains("BC2001", TestSupport.Errors(TestSupport.Load("1000\tA=1")));
        Assert.Contains("BC2002", TestSupport.Errors(TestSupport.Load("1000 REM \u00e9")));
    }

    [Theory]
    [InlineData("PRINT 1", "BC2004")]
    [InlineData("0 A=1", "BC2004")]
    [InlineData("40000 A=1", "BC2004")]
    [InlineData("999 A=1", "BC2005")]
    [InlineData("1000 A=1\n1000 B=2", "BC2006")]
    [InlineData("1020 A=1\n1010 B=2", "BC2007")]
    [InlineData("1010 print 1", "BC2008")]
    [InlineData("1010 rem hello", "BC2008")]
    public void ReportsLineFormatErrors(string source, string code) =>
        Assert.Contains(code, TestSupport.Errors(TestSupport.Load(source)));

    [Fact]
    public void AllowsLowercaseInStringsAndComments()
    {
        var result = TestSupport.Load("1000 A=1000: GOTO 20: REM lowercase comment\n1010 PRINT \"lowercase\"\n1020 GOTO 950");
        Assert.True(result.Success);
    }

    [Fact]
    public void ReportsEmptyProgram()
    {
        var result = TestSupport.Load("   \n\n");
        Assert.False(result.Success);
        Assert.Contains("BC2009", TestSupport.Errors(result));
        Assert.Null(result.Program);
    }

    [Fact]
    public void CollectsDataInProgramOrder()
    {
        var result = TestSupport.Load(
            "1000 A=1000: GOTO 20: REM T\n" +
            "1010 DATA 1, 2\n" +
            "1020 DATA \"A\"\n" +
            "1030 IF 1 THEN DATA 3\n" +
            "1040 GOTO 950");
        Assert.True(result.Success);
        Assert.Equal(4, result.Program!.Data.Count);
        Assert.Equal(1, result.Program.Data[0].Number);
        Assert.Equal("A", result.Program.Data[2].Text);
        Assert.Equal(3, result.Program.Data[3].Number);
    }

    [Fact]
    public void LoadsFileAndReportsMissingFiles()
    {
        var path = TestSupport.TempFile("1000 A=1000: GOTO 20: REM T\n1010 GOTO 950");
        try
        {
            Assert.True(BasicSource.LoadFile(path).Success);
            var missing = BasicSource.LoadFile(path + ".missing");
            Assert.False(missing.Success);
            Assert.Contains("BC2010", TestSupport.Errors(missing));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void LoadsFileWithBomAndRejectsNonAsciiBytes()
    {
        var path = TestSupport.TempFile(string.Empty);
        try
        {
            var bytes = new byte[] { 0xEF, 0xBB, 0xBF }
                .Concat(Encoding.ASCII.GetBytes("1000 A=1000: GOTO 20: REM T\n1010 GOTO 950"))
                .ToArray();
            File.WriteAllBytes(path, bytes);
            Assert.True(BasicSource.LoadFile(path).Success);

            File.WriteAllBytes(path, [0x31, 0x30, 0x30, 0x30, 0x20, 0x80]);
            Assert.Contains("BC2002", TestSupport.Errors(BasicSource.LoadFile(path)));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void RejectsNullAndBlankPaths()
    {
        Assert.Throws<ArgumentNullException>(() => BasicSource.Parse(null!));
        Assert.Throws<ArgumentException>(() => BasicSource.LoadFile(" "));
    }

    [Fact]
    public void ProgramExposesFirstLineAndLookup()
    {
        var program = TestSupport.Program(
            "1000 A=1000: GOTO 20: REM T",
            "1010 GOTO 950");
        Assert.Equal(1000, program.FirstLineNumber);
        Assert.True(program.TryGetLine(1010, out var line));
        Assert.Equal(1010, line.Number);
        Assert.False(program.TryGetLine(9999, out _));
    }
}

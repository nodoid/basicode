using System.Text;
using System.Text.Json;
using BasiCode4.Cli;

namespace BasiCode4.Tests;

public class CliTests
{
    private static (int Code, string Out, string Err) Invoke(params string[] args) =>
        InvokeWithInput(string.Empty, args);

    private static (int Code, string Out, string Err) InvokeWithInput(string input, params string[] args)
    {
        var output = new StringWriter();
        var error = new StringWriter();
        var code = CliApp.Run(args, new StringReader(input), output, error);
        return (code, output.ToString(), error.ToString());
    }

    private static string ValidProgram() =>
        "1000 A=1000: GOTO 20: REM T\n1010 PRINT \"HI\"\n1020 GOTO 950";

    [Fact]
    public void NoArgumentsPrintsUsage()
    {
        var result = Invoke();
        Assert.Equal(0, result.Code);
        Assert.Contains("Usage:", result.Out);
    }

    [Theory]
    [InlineData("help")]
    [InlineData("--help")]
    [InlineData("-h")]
    public void HelpPrintsUsage(string command)
    {
        var result = Invoke(command);
        Assert.Equal(0, result.Code);
        Assert.Contains("BASICODE", result.Out);
    }

    [Theory]
    [InlineData("version")]
    [InlineData("--version")]
    public void VersionIsPrinted(string command)
    {
        var result = Invoke(command);
        Assert.Equal(0, result.Code);
        Assert.Contains(CliApp.Version, result.Out);
    }

    [Fact]
    public void UnknownCommandFails()
    {
        var result = Invoke("nonsense");
        Assert.Equal(2, result.Code);
        Assert.Contains("Unknown command", result.Err);
    }

    [Fact]
    public void CheckReportsValidAndInvalidPrograms()
    {
        var path = TestSupport.TempFile(ValidProgram());
        try
        {
            var valid = Invoke("check", path);
            Assert.Equal(0, valid.Code);
            Assert.Contains("OK", valid.Out);

            File.WriteAllText(path, "1000 A=1000: GOTO 20: REM T\n1010 GOTO 2000\n1020 GOTO 950");
            var invalid = Invoke("check", path);
            Assert.Equal(1, invalid.Code);
            Assert.Contains("BC3020", invalid.Out);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void CheckCanEmitJson()
    {
        var path = TestSupport.TempFile("1000 A=1000: GOTO 20: REM T\n1010 GOTO 2000\n1020 GOTO 950");
        try
        {
            var result = Invoke("check", path, "--json");
            Assert.Equal(1, result.Code);
            using var document = JsonDocument.Parse(result.Out);
            var first = document.RootElement[0];
            Assert.Equal("error", first.GetProperty("severity").GetString());
            Assert.Equal("BC3020", first.GetProperty("code").GetString());
            Assert.True(first.GetProperty("line").GetInt32() > 0);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void CheckMissingFileFails()
    {
        var result = Invoke("check", "/definitely/not/here.bas");
        Assert.Equal(1, result.Code);
        Assert.Contains("BC2010", result.Out);
    }

    [Fact]
    public void CheckWithoutFileIsUsageError()
    {
        var result = Invoke("check");
        Assert.Equal(2, result.Code);
        Assert.Contains("Usage", result.Err);
    }

    [Fact]
    public void RunExecutesProgramsAndReadsInput()
    {
        var path = TestSupport.TempFile(ValidProgram());
        try
        {
            var result = Invoke("run", path);
            Assert.Equal(0, result.Code);
            Assert.Equal("HI\n", result.Out);
        }
        finally
        {
            File.Delete(path);
        }

        var inputPath = TestSupport.TempFile(
            "1000 A=1000: GOTO 20: REM T\n1010 INPUT A$\n1020 PRINT A$\n1030 GOTO 950");
        try
        {
            var result = InvokeWithInput("HELLO\n", "run", inputPath);
            Assert.Equal(0, result.Code);
            Assert.Equal("HELLO\n", result.Out);
        }
        finally
        {
            File.Delete(inputPath);
        }
    }

    [Fact]
    public void RunReportsRuntimeErrors()
    {
        var path = TestSupport.TempFile(
            "1000 A=1000: GOTO 20: REM T\n1010 PRINT 1 / 0\n1020 GOTO 950");
        try
        {
            var result = Invoke("run", path);
            Assert.Equal(3, result.Code);
            Assert.Contains("Division by zero", result.Err);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void RunHonoursAndValidatesMaxSteps()
    {
        var path = TestSupport.TempFile(
            "1000 A=1000: GOTO 20: REM T\n1010 GOTO 1010\n1020 GOTO 950");
        try
        {
            var limited = Invoke("run", path, "--max-steps", "50");
            Assert.Equal(3, limited.Code);
            Assert.Contains("step limit", limited.Err);

            Assert.Equal(2, Invoke("run", path, "--max-steps", "0").Code);
            Assert.Equal(2, Invoke("run", path, "--max-steps", "nope").Code);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void RunWithoutFileIsUsageError()
    {
        var result = Invoke("run");
        Assert.Equal(2, result.Code);
        Assert.Contains("Usage", result.Err);
    }

    [Fact]
    public void FormatWritesToStandardOutput()
    {
        var path = TestSupport.TempFile("1000 A=1000:GOTO 20:REM T\n1010 PRINT \"HI\"\n1020 GOTO 950");
        try
        {
            var result = Invoke("format", path);
            Assert.Equal(0, result.Code);
            Assert.Contains("1000 A = 1000: GOTO 20: REM T", result.Out);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void FormatWritesCanonicalFiles()
    {
        var path = TestSupport.TempFile("1000 A=1000:GOTO 20:REM T\n1010 PRINT \"HI\"\n1020 GOTO 950");
        try
        {
            var result = Invoke("format", path, "--write");
            Assert.Equal(0, result.Code);
            var bytes = File.ReadAllBytes(path);
            var text = Encoding.ASCII.GetString(bytes);
            Assert.Contains("\r\n", text);
            Assert.Contains("1000 A = 1000: GOTO 20: REM T", text);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Theory]
    [InlineData("cr", "\r")]
    [InlineData("lf", "\n")]
    public void FormatSupportsLineEndingOptions(string option, string expected)
    {
        var path = TestSupport.TempFile("1000 A=1000:GOTO 20:REM T\n1010 GOTO 950");
        try
        {
            var result = Invoke("format", path, "--eol", option);
            Assert.Equal(0, result.Code);
            Assert.Contains(expected, result.Out);
            if (option == "cr")
            {
                Assert.DoesNotContain("\r\n", result.Out);
            }
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void FormatRejectsInvalidOptionsAndPrograms()
    {
        var path = TestSupport.TempFile("1000 A=1000:GOTO 20:REM T\n1010 GOTO 2000\n1020 GOTO 950");
        try
        {
            Assert.Equal(2, Invoke("format", path, "--eol", "wat").Code);
            Assert.Equal(1, Invoke("format", path).Code);
            Assert.Equal(2, Invoke("format").Code);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void FormatWriteFailuresReturnFour()
    {
        var path = TestSupport.TempFile("1000 A=1000:GOTO 20:REM T\n1010 GOTO 950");
        try
        {
            File.SetAttributes(path, FileAttributes.ReadOnly);
            var result = Invoke("format", path, "--write");
            Assert.Equal(4, result.Code);
            Assert.Contains("Access denied", result.Err);
        }
        finally
        {
            File.SetAttributes(path, FileAttributes.Normal);
            File.Delete(path);
        }
    }

    [Fact]
    public void RunRejectsInvalidPrograms()
    {
        var path = TestSupport.TempFile("1000 A=1000: GOTO 20: REM T\n1010 GOTO 2000\n1020 GOTO 950");
        try
        {
            var result = Invoke("run", path);
            Assert.Equal(1, result.Code);
            Assert.Contains("BC3020", result.Err);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void FormatReportsExpansionErrors()
    {
        var expression = string.Join("+", Enumerable.Repeat("1", 18));
        var path = TestSupport.TempFile("1000 A=1000: GOTO 20: REM T\n1010 PRINT " + expression + "\n1020 GOTO 950");
        try
        {
            var result = Invoke("format", path);
            Assert.Equal(1, result.Code);
            Assert.Contains("BC4001", result.Err);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void WriterFailuresReturnFour()
    {
        var path = TestSupport.TempFile(ValidProgram());
        try
        {
            var error = new StringWriter();
            var code = CliApp.Run(
                ["check", path],
                new StringReader(string.Empty),
                new ThrowingWriter(),
                error);
            Assert.Equal(4, code);
            Assert.Contains("I/O error", error.ToString());
        }
        finally
        {
            File.Delete(path);
        }
    }

    private sealed class ThrowingWriter : TextWriter
    {
        public override Encoding Encoding => Encoding.UTF8;

        public override void Write(char value) => throw new IOException("boom");

        public override void Write(string? value) => throw new IOException("boom");
    }

    [Fact]
    public void DebugWithoutStreamsFails()
    {
        var result = Invoke("debug");
        Assert.Equal(2, result.Code);
        Assert.Contains("Debug Adapter Protocol", result.Err);
    }

    [Fact]
    public void DebugWithEmptyStreamsExitsCleanly()
    {
        var output = new StringWriter();
        var error = new StringWriter();
        using var input = new MemoryStream();
        using var dapOutput = new MemoryStream();
        var code = CliApp.Run(["debug"], new StringReader(string.Empty), output, error, input, dapOutput);
        Assert.Equal(0, code);
    }

    [Fact]
    public void ProgramEntryPointRuns()
    {
        var original = Console.Out;
        var writer = new StringWriter();
        try
        {
            Console.SetOut(writer);
            Assert.Equal(0, Program.Main(["version"]));
        }
        finally
        {
            Console.SetOut(original);
        }

        Assert.Contains(CliApp.Version, writer.ToString());
    }
}

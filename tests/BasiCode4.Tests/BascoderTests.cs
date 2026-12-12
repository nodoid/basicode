using BasiCode4.Core;

namespace BasiCode4.Tests;

public class BascoderTests
{
    private static string Program(params string[] body) =>
        string.Join("\n", new[] { TestSupport.Header }.Concat(body).Append("1999 GOTO 950"));

    private sealed class FixedRandom(double value) : IRandomSource
    {
        public double NextDouble() => value;
    }

    [Fact]
    public void ScreenCursorAndInitialisationRoutinesWork()
    {
        var terminal = new StringTerminal();
        var output = TestSupport.Run(Program(
            "1010 GOSUB 100",
            "1020 HO = 2: VE = 1: GOSUB 110",
            "1030 GOSUB 120",
            "1040 PRINT HO; VE"), terminal, out _);

        Assert.Equal("21\n", output);
        Assert.True(terminal.ScreenCleared);
    }

    [Fact]
    public void CursorRoutineUsesTheInitialisedScreenSize()
    {
        var terminal = new StringTerminal();
        TestSupport.Run(Program("1010 GOSUB 110"), terminal, out _);
        Assert.Equal((23, 39), terminal.GetCursor());
    }

    [Fact]
    public void KeyRoutinesReturnScriptedKeys()
    {
        var terminal = new StringTerminal([], ["A", "B"]);
        var output = TestSupport.Run(Program(
            "1010 GOSUB 200",
            "1020 GOSUB 210",
            "1030 GOSUB 220",
            "1040 PRINT IN; IN$"), terminal, out _);

        Assert.Equal("0B\n", output);
    }

    [Fact]
    public void KeyRoutinesReturnEmptyWhenNoKeyIsPressed()
    {
        var output = TestSupport.Run(Program(
            "1010 GOSUB 200",
            "1020 PRINT \"[\"; IN$; \"]\"; IN"), out _);
        Assert.Equal("[]0\n", output);
    }

    [Fact]
    public void KeyTimeoutRoutineUsesTheEnteredKey()
    {
        var terminal = new StringTerminal([], ["Z"]);
        var output = TestSupport.Run(Program(
            "1010 SD = 5",
            "1020 GOSUB 450",
            "1030 PRINT IN$"), terminal, out _);
        Assert.Equal("Z\n", output);
    }

    [Fact]
    public void PrinterAndSoundRoutinesWork()
    {
        var terminal = new StringTerminal();
        TestSupport.Run(Program(
            "1010 SR$ = \"PRINT\"",
            "1020 GOSUB 350",
            "1030 GOSUB 360",
            "1040 SP = 60: SD = 2: SV = 7: GOSUB 400",
            "1050 GOSUB 250",
            "1060 GOSUB 280"), terminal, out _);

        Assert.Equal("PRINT\n", terminal.PrinterOutput);
        Assert.Equal(new[] { (60, 2, 7) }, terminal.Tones);
        Assert.Equal(1, terminal.BeepCount);
    }

    [Fact]
    public void SoundRoutineUsesDefaultsWhenVariablesAreUnset()
    {
        var terminal = new StringTerminal();
        TestSupport.Run(Program("1010 GOSUB 400"), terminal, out _);
        Assert.Equal(new[] { (0, 0, 0) }, terminal.Tones);
    }

    [Fact]
    public void NumberConversionRoutinesWork()
    {
        var terminal = new StringTerminal();
        var output = TestSupport.Run(
            Program(
                "1010 SR = 12.5: GOSUB 300: PRINT SR$",
                "1020 SR = 12.345: CT = 8: CN = 2: GOSUB 310: PRINT SR$",
                "1030 SR = 123456: CT = 4: CN = 2: GOSUB 310: PRINT SR$",
                "1040 CT = 0: GOSUB 310: PRINT SR$",
                "1050 SR$ = \"abc\": GOSUB 330: PRINT SR$",
                "1060 GOSUB 270: PRINT FR",
                "1070 GOSUB 260: PRINT RV"),
            terminal,
            out _,
            new InterpreterOptions { Random = new FixedRandom(0.25) });

        Assert.Equal("12.5\n   12.35\n**\n**\nABC\n32767\n0.25\n", output);
    }

    [Fact]
    public void NumberConversionUsesDefaultsWhenVariablesAreUnset()
    {
        var output = TestSupport.Run(Program(
            "1010 GOSUB 300",
            "1020 PRINT SR$",
            "1030 GOSUB 310",
            "1040 PRINT \"[\"; SR$; \"]\""), out _);
        Assert.Equal("0\n[]\n", output);
    }

    [Theory]
    [InlineData(12.345, 8, 2, "   12.35")]
    [InlineData(123456, 4, 2, "**")]
    [InlineData(1, 2, 3, "***")]
    [InlineData(1, 0, 2, "**")]
    public void FormatFixedMatchesTheStandard(double value, double width, double decimals, string expected) =>
        Assert.Equal(expected, Interpreter.FormatFixed(value, width, decimals));

    [Fact]
    public void EmphasisedPrintAndGraphicsRoutinesWork()
    {
        var terminal = new StringTerminal();
        var output = TestSupport.Run(
            Program(
                "1010 SR$ = \"X\"",
                "1020 GOSUB 150",
                "1030 PRINT",
                "1040 GOSUB 600",
                "1050 SR$ = \"G\": GOSUB 650",
                "1060 GOSUB 620: GOSUB 630",
                "1070 GOSUB 100"),
            terminal,
            out var interpreter);

        Assert.Equal("   X   \nG", output);
        Assert.True(interpreter.GraphicsMode);
        Assert.True(terminal.ScreenCleared);
    }

    [Fact]
    public void FileRoutinesAreReportedAsUnsupported()
    {
        var error = TestSupport.RunFails(Program("1010 GOSUB 500"));
        Assert.Contains("not supported", error.Message);
    }

    [Fact]
    public void InvalidRuntimeRoutinesAreReported()
    {
        Assert.Contains("runtime routine", TestSupport.RunFails(Program("1010 GOSUB 10")).Message);
        Assert.Contains("runtime routine", TestSupport.RunFails(Program("1010 GOSUB 999")).Message);
    }

    [Fact]
    public void GosubToTheInitialisationAndEndEntriesWorks()
    {
        var output = TestSupport.Run(
            Program(
                "1010 GOSUB 20",
                "1020 PRINT \"AFTER\"",
                "1030 GOSUB 950",
                "1040 PRINT \"NEVER\""),
            new StringTerminal(),
            out _);

        Assert.Equal("AFTER\n", output);
    }
}

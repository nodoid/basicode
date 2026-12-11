using BasiCode4.Core;

namespace BasiCode4.Tests;

public class ConsoleTerminalTests
{
    private sealed class FakeKeys(bool available, char key, bool throws = false) : IConsoleKeys
    {
        public bool KeyAvailable => throws ? throw new InvalidOperationException() : available;

        public char ReadKey() => throws ? throw new InvalidOperationException() : key;
    }

    [Fact]
    public void WritesTrackTheCursor()
    {
        var writer = new StringWriter();
        var terminal = new ConsoleTerminal(writer, new StringReader(string.Empty), supportsAnsi: false, new FakeKeys(false, ' '));
        terminal.Write("AB\nCD");
        Assert.Equal("AB\nCD", writer.ToString());
        Assert.Equal((1, 2), terminal.GetCursor());
    }

    [Fact]
    public void AnsiCursorAndClearAreEmittedWhenEnabled()
    {
        var writer = new StringWriter();
        var terminal = new ConsoleTerminal(writer, new StringReader(string.Empty), supportsAnsi: true, new FakeKeys(false, ' '));
        terminal.SetCursor(2, 3);
        Assert.Equal((2, 3), terminal.GetCursor());
        Assert.Contains("\u001b[3;4H", writer.ToString());
        terminal.ClearScreen();
        Assert.Equal((0, 0), terminal.GetCursor());
        Assert.Contains("\u001b[2J", writer.ToString());
    }

    [Fact]
    public void RedirectedOutputOmitsAnsiSequences()
    {
        var writer = new StringWriter();
        var terminal = new ConsoleTerminal(writer, new StringReader(string.Empty), supportsAnsi: false, new FakeKeys(false, ' '));
        terminal.SetCursor(1, 1);
        terminal.ClearScreen();
        Assert.Equal(string.Empty, writer.ToString());
        Assert.Equal((0, 0), terminal.GetCursor());
    }

    [Fact]
    public void CarriageReturnsResetTheColumn()
    {
        var stringTerminal = new StringTerminal();
        stringTerminal.Write("AB\rCD");
        Assert.Equal((0, 2), stringTerminal.GetCursor());

        var writer = new StringWriter();
        var console = new ConsoleTerminal(writer, new StringReader(string.Empty), false, new FakeKeys(false, ' '));
        console.Write("AB\rCD");
        Assert.Equal("AB\rCD", writer.ToString());
        Assert.Equal((0, 2), console.GetCursor());
    }

    [Fact]
    public void DefaultConstructorIsUsable()
    {
        var terminal = new ConsoleTerminal();
        Assert.NotNull(terminal);
    }

    [Fact]
    public void SystemConsoleKeysMirrorTheConsole()
    {
        if (!Console.IsInputRedirected)
        {
            return;
        }

        var keys = new SystemConsoleKeys();
        Assert.Throws<InvalidOperationException>(() => _ = keys.KeyAvailable);
        Assert.Throws<InvalidOperationException>(() => keys.ReadKey());
    }

    [Fact]
    public void ReadsLinesAndKeys()
    {
        var terminal = new ConsoleTerminal(
            new StringWriter(),
            new StringReader("LINE\n"),
            supportsAnsi: false,
            new FakeKeys(true, 'K'));

        Assert.Equal("LINE", terminal.ReadLine());
        Assert.Equal("K", terminal.ReadKey());
        Assert.Equal("K", terminal.ReadKeyBlocking());
        Assert.Equal("K", terminal.ReadKeyTimeout(0.01));
    }

    [Fact]
    public void FallsBackWhenTheConsoleHasNoKeyboard()
    {
        var terminal = new ConsoleTerminal(
            new StringWriter(),
            new StringReader("FALLBACK\n"),
            supportsAnsi: false,
            new FakeKeys(false, ' ', throws: true));

        Assert.Equal(string.Empty, terminal.ReadKey());
        Assert.Equal("FALLBACK", terminal.ReadKeyBlocking());
        Assert.Equal(string.Empty, terminal.ReadKeyTimeout(0.01));
    }

    [Fact]
    public void BeepsAndPrinterOutputAreWritten()
    {
        var writer = new StringWriter();
        var terminal = new ConsoleTerminal(writer, new StringReader(string.Empty), supportsAnsi: false, new FakeKeys(false, ' '));
        terminal.Beep();
        terminal.Tone(60, 2, 7);
        terminal.Tone(60, 2, 0);
        terminal.WritePrinter("PRINT");
        Assert.Equal("\a\aPRINT", writer.ToString());
    }
}

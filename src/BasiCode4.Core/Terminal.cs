using System.Text;

namespace BasiCode4.Core;

/// <summary>
/// The machine-specific surface used by BASICODE programs. The interpreter never talks to the console
/// directly, which keeps it testable and lets the debug adapter capture output.
/// </summary>
public interface ITerminal
{
    void Write(string text);

    string? ReadLine();

    string ReadKey();

    string ReadKeyBlocking();

    string ReadKeyTimeout(double seconds);

    void ClearScreen();

    void SetCursor(int row, int column);

    (int Row, int Column) GetCursor();

    void Beep();

    void Tone(int pitch, int durationTenths, int volume);

    void WritePrinter(string text);
}

/// <summary>
/// Captures output and replays scripted input. Used by tests and by the debug adapter's input script.
/// </summary>
public sealed class StringTerminal : ITerminal
{
    private readonly Queue<string> _lines = new();
    private readonly Queue<string> _keys = new();
    private readonly StringBuilder _output = new();
    private readonly StringBuilder _printer = new();
    private int _row;
    private int _column;

    public StringTerminal()
    {
    }

    public StringTerminal(IEnumerable<string> lines, IEnumerable<string>? keys = null)
    {
        foreach (var line in lines)
        {
            _lines.Enqueue(line);
        }

        if (keys is not null)
        {
            foreach (var key in keys)
            {
                _keys.Enqueue(key);
            }
        }
    }

    public string Output => _output.ToString();

    public string PrinterOutput => _printer.ToString();

    public int BeepCount { get; private set; }

    public List<(int Pitch, int Duration, int Volume)> Tones { get; } = [];

    public bool ScreenCleared { get; private set; }

    public void Write(string text)
    {
        _output.Append(text);
        foreach (var character in text)
        {
            switch (character)
            {
                case '\n':
                    _row++;
                    _column = 0;
                    break;
                case '\r':
                    _column = 0;
                    break;
                default:
                    _column++;
                    break;
            }
        }
    }

    public string? ReadLine() => _lines.Count > 0 ? _lines.Dequeue() : null;

    public string ReadKey() => _keys.Count > 0 ? _keys.Dequeue() : string.Empty;

    public string ReadKeyBlocking() => ReadKey();

    public string ReadKeyTimeout(double seconds) => ReadKey();

    public void ClearScreen()
    {
        ScreenCleared = true;
        _row = 0;
        _column = 0;
    }

    public void SetCursor(int row, int column)
    {
        _row = row;
        _column = column;
    }

    public (int Row, int Column) GetCursor() => (_row, _column);

    public void Beep() => BeepCount++;

    public void Tone(int pitch, int durationTenths, int volume) => Tones.Add((pitch, durationTenths, volume));

    public void WritePrinter(string text) => _printer.Append(text);
}

public interface IConsoleKeys
{
    bool KeyAvailable { get; }

    char ReadKey();
}

public sealed class SystemConsoleKeys : IConsoleKeys
{
    public bool KeyAvailable => Console.KeyAvailable;

    public char ReadKey() => Console.ReadKey(intercept: true).KeyChar;
}

/// <summary>
/// Console terminal. ANSI cursor control is only emitted when output is not being redirected.
/// </summary>
public sealed class ConsoleTerminal : ITerminal
{
    private readonly TextWriter _output;
    private readonly TextReader _input;
    private readonly IConsoleKeys _keys;
    private readonly bool _supportsAnsi;
    private int _row;
    private int _column;

    public ConsoleTerminal()
        : this(Console.Out, Console.In)
    {
    }

    public ConsoleTerminal(
        TextWriter output,
        TextReader input,
        bool? supportsAnsi = null,
        IConsoleKeys? keys = null)
    {
        _output = output;
        _input = input;
        _keys = keys ?? new SystemConsoleKeys();
        _supportsAnsi = supportsAnsi ?? !Console.IsOutputRedirected;
    }

    private bool SupportsAnsi => _supportsAnsi;

    public void Write(string text)
    {
        _output.Write(text);
        _output.Flush();
        foreach (var character in text)
        {
            switch (character)
            {
                case '\n':
                    _row++;
                    _column = 0;
                    break;
                case '\r':
                    _column = 0;
                    break;
                default:
                    _column++;
                    break;
            }
        }
    }

    public string? ReadLine() => _input.ReadLine();

    public string ReadKey()
    {
        try
        {
            return _keys.KeyAvailable ? _keys.ReadKey().ToString() : string.Empty;
        }
        catch (InvalidOperationException)
        {
            return string.Empty;
        }
    }

    public string ReadKeyBlocking()
    {
        try
        {
            return _keys.ReadKey().ToString();
        }
        catch (InvalidOperationException)
        {
            return _input.ReadLine() ?? string.Empty;
        }
    }

    public string ReadKeyTimeout(double seconds)
    {
        var deadline = DateTime.UtcNow.AddSeconds(seconds);
        while (DateTime.UtcNow < deadline)
        {
            var key = ReadKey();
            if (key.Length > 0)
            {
                return key;
            }

            Thread.Sleep(10);
        }

        return string.Empty;
    }

    public void ClearScreen()
    {
        if (SupportsAnsi)
        {
            _output.Write("\u001b[2J\u001b[H");
            _output.Flush();
        }

        _row = 0;
        _column = 0;
    }

    public void SetCursor(int row, int column)
    {
        _row = Math.Max(0, row);
        _column = Math.Max(0, column);
        if (SupportsAnsi)
        {
            _output.Write($"\u001b[{_row + 1};{_column + 1}H");
            _output.Flush();
        }
    }

    public (int Row, int Column) GetCursor() => (_row, _column);

    public void Beep() => _output.Write("\a");

    public void Tone(int pitch, int durationTenths, int volume)
    {
        if (volume > 0)
        {
            Beep();
        }
    }

    public void WritePrinter(string text) => _output.Write(text);
}

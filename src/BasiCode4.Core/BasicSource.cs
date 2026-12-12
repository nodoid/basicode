using System.Text;

namespace BasiCode4.Core;

public static class BasicodeStandard
{
    public const int MaxLineLength = 60;
    public const int MaxLineNumber = 32767;
    public const int FirstProgramLine = 1000;
    public const int MaxStringLength = 255;
    public const int MaxArrayDimensions = 2;
}

public sealed record LoadResult(BasicProgram? Program, IReadOnlyList<Diagnostic> Diagnostics)
{
    public bool Success => Program is not null && !Diagnostics.Any(d => d.Severity == DiagnosticSeverity.Error);
}

/// <summary>
/// Reads the classic BASICODE interchange format: plain 7-bit ASCII, one numbered program line per
/// physical line, no lines below 1000, at most 60 characters per line.
/// </summary>
public static class BasicSource
{
    /// <summary>
    /// Loads and validates a program. <paramref name="allowLongLines"/> skips the 60-column rule
    /// for text that never travels through the tape interchange format, such as the program embedded
    /// in a bundled executable.
    /// </summary>
    public static LoadResult Parse(string source, bool allowLongLines = false)
    {
        ArgumentNullException.ThrowIfNull(source);
        var diagnostics = new DiagnosticBag();

        if (source.Length > 0 && source[0] == '\uFEFF')
        {
            source = source[1..];
        }

        foreach (var character in source)
        {
            if (character is '\r' or '\n')
            {
                continue;
            }

            if (character == '\t')
            {
                diagnostics.Error("BC2001", "Tabs are not allowed in BASICODE source; use spaces");
                break;
            }

            if (character < 32 || character > 126)
            {
                diagnostics.Error("BC2002", $"Non-ASCII character U+{(int)character:X4} is not allowed in BASICODE source");
                break;
            }
        }

        var lines = source.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n').Split('\n');
        var programLines = new List<ProgramLine>();
        var data = new List<Value>();
        var previousNumber = 0;

        foreach (var raw in lines)
        {
            if (raw.Trim().Length == 0)
            {
                continue;
            }

            var line = raw;
            var position = 0;
            while (position < line.Length && line[position] == ' ')
            {
                position++;
            }

            var numberStart = position;
            while (position < line.Length && char.IsAsciiDigit(line[position]))
            {
                position++;
            }

            if (position == numberStart ||
                !int.TryParse(line[numberStart..position], out var number) ||
                number < 1 ||
                number > BasicodeStandard.MaxLineNumber)
            {
                diagnostics.Error("BC2004", "Line must begin with a line number between 1 and 32767", previousNumber);
                continue;
            }

            if (!allowLongLines && line.Length > BasicodeStandard.MaxLineLength)
            {
                diagnostics.Error(
                    "BC2003",
                    $"Line is {line.Length} characters long; BASICODE limits lines to 60 characters",
                    number);
            }

            if (number < BasicodeStandard.FirstProgramLine)
            {
                diagnostics.Error(
                    "BC2005",
                    $"Line {number} is below 1000; lines below 1000 are reserved for the BASICODE runtime",
                    number);
            }

            if (number == previousNumber)
            {
                diagnostics.Error("BC2006", $"Duplicate line number {number}", number);
            }
            else if (number < previousNumber)
            {
                diagnostics.Error("BC2007", $"Line {number} is out of order; BASICODE lines must ascend", number);
            }

            previousNumber = Math.Max(previousNumber, number);

            if (HasLowercaseOutsideStrings(line, out var column))
            {
                diagnostics.Error(
                    "BC2008",
                    "BASICODE source must be uppercase outside string literals and comments",
                    number,
                    column);
            }

            var statements = Parser.ParseLine(line[position..], number, position + 1, diagnostics);
            programLines.Add(new ProgramLine(number, statements, line));
            CollectData(statements, data);
        }

        if (programLines.Count == 0)
        {
            diagnostics.Error("BC2009", "Program contains no numbered lines");
            return new LoadResult(null, diagnostics.Items);
        }

        var program = new BasicProgram(programLines, data);
        ProgramValidator.Validate(program, diagnostics);
        return new LoadResult(program, diagnostics.Items);
    }

    public static LoadResult LoadFile(string path, bool allowLongLines = false)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        if (!File.Exists(path))
        {
            var missing = new DiagnosticBag();
            missing.Error("BC2010", $"File not found: {path}");
            return new LoadResult(null, missing.Items);
        }

        var bytes = File.ReadAllBytes(path);
        var diagnostics = new DiagnosticBag();
        if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
        {
            bytes = bytes[3..];
        }

        foreach (var value in bytes)
        {
            if (value > 127)
            {
                diagnostics.Error("BC2002", "File is not plain ASCII; BASICODE programs must use 7-bit ASCII");
                break;
            }
        }

        var text = Encoding.Latin1.GetString(bytes);
        var result = Parse(text, allowLongLines);
        if (diagnostics.Items.Count == 0)
        {
            return result;
        }

        diagnostics.AddRange(result.Diagnostics);
        return new LoadResult(result.Program, diagnostics.Items);
    }

    private static void CollectData(IReadOnlyList<Statement> statements, List<Value> data)
    {
        foreach (var statement in statements)
        {
            switch (statement)
            {
                case DataStatement dataStatement:
                    data.AddRange(dataStatement.Values);
                    break;
                case IfStatement ifStatement:
                    CollectData(ifStatement.Body, data);
                    if (ifStatement.ElseBody is not null)
                    {
                        CollectData(ifStatement.ElseBody, data);
                    }

                    break;
            }
        }
    }

    private static bool HasLowercaseOutsideStrings(string line, out int column)
    {
        var inString = false;
        for (var i = 0; i < line.Length; i++)
        {
            var character = line[i];
            if (character == '"')
            {
                inString = !inString;
                continue;
            }

            if (inString)
            {
                continue;
            }

            if ((i == 0 || line[i - 1] is ' ' or ':') &&
                i + 3 <= line.Length &&
                line.AsSpan(i, 3).Equals("REM", StringComparison.OrdinalIgnoreCase))
            {
                if (line[i] == 'r' || line[i + 1] == 'e' || line[i + 2] == 'm')
                {
                    column = i + 1;
                    return true;
                }

                break;
            }

            if (char.IsAsciiLetterLower(character))
            {
                column = i + 1;
                return true;
            }
        }

        column = 0;
        return false;
    }
}

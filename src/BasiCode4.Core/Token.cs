namespace BasiCode4.Core;

public enum TokenType
{
    Number,
    Identifier,
    String,
    Keyword,
    Operator,
    Comma,
    Semicolon,
    Colon,
    LeftParen,
    RightParen,
    EndOfLine,
    RemText,
    DataText,
}

public readonly record struct Token(TokenType Type, string Text, double NumberValue, int Column);

/// <summary>
/// The keyword vocabulary of BASICODE-3 (including the BASICODE-3 second edition DEF FN extension).
/// </summary>
public static class BasicodeVocabulary
{
    public static readonly HashSet<string> Keywords = new(StringComparer.Ordinal)
    {
        "LET", "PRINT", "INPUT", "GOTO", "GOSUB", "RETURN", "IF", "THEN", "ELSE", "FOR", "TO", "STEP",
        "NEXT", "REM", "END", "STOP", "DIM", "READ", "DATA", "RESTORE", "ON", "DEF", "RUN",
        "AND", "OR", "NOT", "TAB",
        "ABS", "ASC", "ATN", "CHR$", "COS", "EXP", "INT", "LEFT$", "LEN", "LOG", "MID$",
        "RIGHT$", "SGN", "SIN", "SQR", "TAN", "VAL",
    };

    public static readonly HashSet<string> Functions = new(StringComparer.Ordinal)
    {
        "ABS", "ASC", "ATN", "CHR$", "COS", "EXP", "INT", "LEFT$", "LEN", "LOG", "MID$",
        "RIGHT$", "SGN", "SIN", "SQR", "TAN", "VAL",
    };

    public static readonly HashSet<string> NumericFunctions = new(StringComparer.Ordinal)
    {
        "ABS", "ATN", "COS", "EXP", "INT", "SGN", "SIN", "SQR", "TAN",
    };

    public static readonly HashSet<string> StringFunctions = new(StringComparer.Ordinal)
    {
        "ASC", "LEFT$", "LEN", "MID$", "RIGHT$", "VAL",
    };

    /// <summary>Variable names that must not be used in BASICODE programs.</summary>
    public static readonly HashSet<string> ReservedVariables = new(StringComparer.Ordinal)
    {
        "AS", "AT", "FN", "GR", "IF", "PI", "ST", "TI", "TO", "LN", "DI", "EI", "GO", "SQ",
    };

    /// <summary>Runtime entry points below line 1000 that BASICODE-3 defines.</summary>
    public static readonly HashSet<int> RuntimeRoutines =
    [
        100, 110, 120, 150, 200, 210, 220, 250, 260, 270, 280, 300, 310, 330, 350, 360,
        400, 450, 500, 540, 560, 580, 600, 620, 630, 650,
    ];
}

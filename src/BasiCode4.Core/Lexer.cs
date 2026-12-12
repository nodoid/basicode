namespace BasiCode4.Core;

/// <summary>
/// Tokenizes one BASICODE program line (without its line number). The dialect is deliberately small:
/// there are no multi-character variable names, no exponent literals and no ELSE keyword.
/// </summary>
public sealed class Lexer
{
    private readonly string _text;
    private readonly int _startColumn;
    private readonly int _lineNumber;
    private readonly DiagnosticBag _diagnostics;
    private readonly List<Token> _tokens = [];
    private int _position;

    private Lexer(string text, int startColumn, int lineNumber, DiagnosticBag diagnostics)
    {
        _text = text;
        _startColumn = startColumn;
        _lineNumber = lineNumber;
        _diagnostics = diagnostics;
    }

    public static List<Token> Tokenize(string text, int startColumn, int lineNumber, DiagnosticBag diagnostics)
    {
        var lexer = new Lexer(text, startColumn, lineNumber, diagnostics);
        lexer.Scan();
        return lexer._tokens;
    }

    private char Current => _position < _text.Length ? _text[_position] : '\0';

    private char Peek(int offset) => _position + offset < _text.Length ? _text[_position + offset] : '\0';

    private int Column => _startColumn + _position;

    private void Scan()
    {
        while (_position < _text.Length)
        {
            var character = Current;
            if (character == ' ')
            {
                _position++;
                continue;
            }

            if (character == '"')
            {
                ReadString();
                continue;
            }

            if (char.IsAsciiDigit(character) || (character == '.' && char.IsAsciiDigit(Peek(1))))
            {
                ReadNumber();
                continue;
            }

            if (char.IsAsciiLetter(character))
            {
                ReadWord();
                continue;
            }

            ReadSymbol(character);
        }

        _tokens.Add(new Token(TokenType.EndOfLine, string.Empty, 0, Column));
    }

    private void ReadString()
    {
        var column = Column;
        _position++;
        var start = _position;
        while (_position < _text.Length && _text[_position] != '"')
        {
            _position++;
        }

        var text = _text[start.._position];
        if (Current == '"')
        {
            _position++;
        }
        else
        {
            // Classic BASIC closes an unterminated string at the end of the line.
            _diagnostics.Warning("BC1001", "Unterminated string literal; it is closed at the end of the line", _lineNumber, column);
        }

        _tokens.Add(new Token(TokenType.String, text, 0, column));
    }

    private void ReadNumber()
    {
        var column = Column;
        var start = _position;
        while (char.IsAsciiDigit(Current))
        {
            _position++;
        }

        if (Current == '.')
        {
            _position++;
            while (char.IsAsciiDigit(Current))
            {
                _position++;
            }
        }

        // Archived listings sometimes keep a machine's exponent notation (1E-11, 1E5).
        if (Current is 'E' or 'e' &&
            (char.IsAsciiDigit(Peek(1)) || ((Peek(1) is '+' or '-') && char.IsAsciiDigit(Peek(2)))))
        {
            _position += char.IsAsciiDigit(Peek(1)) ? 1 : 2;
            while (char.IsAsciiDigit(Current))
            {
                _position++;
            }
        }

        var end = _position;
        // A machine's single/double precision marker may follow the literal (36525!, 1.5#).
        if (Current is '!' or '#')
        {
            _position++;
        }

        var text = _text[start..end];
        var value = double.Parse(text, System.Globalization.CultureInfo.InvariantCulture);
        _tokens.Add(new Token(TokenType.Number, text, value, column));
    }

    /// <summary>Words that can be split out of a run written without spaces.</summary>
    private static readonly HashSet<string> SplitWords =
        new(BasicodeVocabulary.Keywords, StringComparer.Ordinal);

    private void ReadWord()
    {
        var column = Column;
        var start = _position;
        while (char.IsAsciiLetterOrDigit(Current))
        {
            _position++;
        }

        // A trailing $ belongs to the name; a # or ! precision marker does not, so SR# is SR.
        var end = _position;
        if (Current is '$' or '#' or '!')
        {
            if (Current == '$')
            {
                end = _position + 1;
            }

            _position++;
        }

        var text = _text[start..end];
        var upper = text.ToUpperInvariant();

        // BASICODE needs no spaces between keywords and variables, so a run that is not a single
        // word is split, e.g. GOTO20, FORI=1TO10 or DIMM$(12).
        if (IsSingleWord(upper) ||
            (LongestSplitWord(upper) is null && !TrySplitVariableAndKeyword(upper, out _, out _)))
        {
            EmitWord(upper, column);
            return;
        }

        _position = start;
        EmitJoinedWords(start + text.Length);
    }

    private static bool IsSingleWord(string upper) =>
        BasicodeVocabulary.Keywords.Contains(upper) || IsVariableName(upper);

    private static bool IsVariableName(string name)
    {
        var stem = name.EndsWith('$') ? name[..^1] : name;
        if (stem.Length is < 1 or > 2 || !char.IsAsciiLetter(stem[0]))
        {
            return false;
        }

        return stem.Length == 1 || char.IsAsciiLetterOrDigit(stem[1]);
    }

    /// <summary>
    /// Splits a run that starts with a variable and ends with a keyword, as compact listings write
    /// <c>IFA3=ATHEN GOTO6690</c> for <c>IF A3=A THEN GOTO 6690</c>.
    /// </summary>
    private static bool TrySplitVariableAndKeyword(string upper, out string variable, out string keyword)
    {
        variable = string.Empty;
        keyword = string.Empty;
        foreach (var length in (int[])[1, 2])
        {
            if (upper.Length <= length)
            {
                return false;
            }

            var name = upper[..length];
            if (!IsVariableName(name))
            {
                continue;
            }

            var following = LongestSplitWord(upper[length..]);
            if (following is not null)
            {
                variable = name;
                keyword = following;
                return true;
            }
        }

        return false;
    }

    private static string? LongestSplitWord(string upper)
    {
        string? match = null;
        foreach (var word in SplitWords)
        {
            if (word.Length > (match?.Length ?? 0) && upper.StartsWith(word, StringComparison.Ordinal))
            {
                match = word;
            }
        }

        return match;
    }

    private void EmitWord(string upper, int column)
    {
        if (upper is "REM" or "DATA")
        {
            var rest = _text[_position..].Trim();
            _tokens.Add(new Token(TokenType.Keyword, upper, 0, column));
            _tokens.Add(new Token(
                upper == "REM" ? TokenType.RemText : TokenType.DataText,
                rest,
                0,
                Column));
            _position = _text.Length;
            return;
        }

        _tokens.Add(BasicodeVocabulary.Keywords.Contains(upper)
            ? new Token(TokenType.Keyword, upper, 0, column)
            : new Token(TokenType.Identifier, upper, 0, column));
    }

    private void EmitJoinedWords(int end)
    {
        while (_position < end)
        {
            var tokenColumn = _startColumn + _position;
            var remaining = _text[_position..end];
            if (char.IsAsciiDigit(remaining[0]))
            {
                // A number follows the keyword; the main loop reads it.
                return;
            }

            var keyword = LongestSplitWord(remaining.ToUpperInvariant());
            if (keyword is not null)
            {
                _position += keyword.Length;
                if (keyword is "REM" or "DATA")
                {
                    EmitWord(keyword, tokenColumn);
                    return;
                }

                _tokens.Add(new Token(TokenType.Keyword, keyword, 0, tokenColumn));
                continue;
            }

            if (TrySplitVariableAndKeyword(remaining.ToUpperInvariant(), out var variable, out var following))
            {
                _position += variable.Length;
                _tokens.Add(new Token(TokenType.Identifier, variable, 0, tokenColumn));
                _position += following.Length;
                if (following is "REM" or "DATA")
                {
                    EmitWord(following, tokenColumn + variable.Length);
                    return;
                }

                _tokens.Add(new Token(TokenType.Keyword, following, 0, tokenColumn + variable.Length));
                continue;
            }

            var length = remaining.Length > 1 && char.IsAsciiLetterOrDigit(remaining[1]) ? 2 : 1;
            var name = _text.Substring(_position, length);
            _position += length;
            if (_position < end && _text[_position] is '$' or '#' or '!')
            {
                if (_text[_position] == '$')
                {
                    name += "$";
                }

                _position++;
            }

            _tokens.Add(new Token(TokenType.Identifier, name.ToUpperInvariant(), 0, tokenColumn));
        }
    }

    private void ReadSymbol(char character)
    {
        var column = Column;
        switch (character)
        {
            case '<' when Peek(1) == '=':
                _position += 2;
                _tokens.Add(new Token(TokenType.Operator, "<=", 0, column));
                return;
            case '<' when Peek(1) == '>':
                _position += 2;
                _tokens.Add(new Token(TokenType.Operator, "<>", 0, column));
                return;
            case '>' when Peek(1) == '=':
                _position += 2;
                _tokens.Add(new Token(TokenType.Operator, ">=", 0, column));
                return;
            case '=' or '<' or '>' or '+' or '-' or '*' or '/' or '^':
                _position++;
                _tokens.Add(new Token(TokenType.Operator, character.ToString(), 0, column));
                return;
            case ',':
                _position++;
                _tokens.Add(new Token(TokenType.Comma, ",", 0, column));
                return;
            case ';':
                _position++;
                _tokens.Add(new Token(TokenType.Semicolon, ";", 0, column));
                return;
            case ':':
                _position++;
                _tokens.Add(new Token(TokenType.Colon, ":", 0, column));
                return;
            case '(':
                _position++;
                _tokens.Add(new Token(TokenType.LeftParen, "(", 0, column));
                return;
            case ')':
                _position++;
                _tokens.Add(new Token(TokenType.RightParen, ")", 0, column));
                return;
            default:
                _diagnostics.Error("BC1002", $"Unexpected character '{character}'", _lineNumber, column);
                _position++;
                return;
        }
    }
}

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

            if (char.IsAsciiDigit(character))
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
            _diagnostics.Error("BC1001", "Unterminated string literal", _lineNumber, column);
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

        var text = _text[start.._position];
        var value = double.Parse(text, System.Globalization.CultureInfo.InvariantCulture);
        _tokens.Add(new Token(TokenType.Number, text, value, column));
    }

    private void ReadWord()
    {
        var column = Column;
        var start = _position;
        while (char.IsAsciiLetterOrDigit(Current))
        {
            _position++;
        }

        if (Current == '$')
        {
            _position++;
        }

        var text = _text[start.._position];
        var upper = text.ToUpperInvariant();

        if (upper == "REM")
        {
            var rest = _text[_position..].Trim();
            _tokens.Add(new Token(TokenType.Keyword, upper, 0, column));
            _tokens.Add(new Token(TokenType.RemText, rest, 0, Column));
            _position = _text.Length;
            return;
        }

        if (upper == "DATA")
        {
            var rest = _text[_position..].Trim();
            _tokens.Add(new Token(TokenType.Keyword, upper, 0, column));
            _tokens.Add(new Token(TokenType.DataText, rest, 0, Column));
            _position = _text.Length;
            return;
        }

        _tokens.Add(BasicodeVocabulary.Keywords.Contains(upper)
            ? new Token(TokenType.Keyword, upper, 0, column)
            : new Token(TokenType.Identifier, upper, 0, column));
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

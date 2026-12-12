package com.basicode4.rider;

import com.intellij.lexer.LexerBase;
import com.intellij.psi.TokenType;
import com.intellij.psi.tree.IElementType;
import org.jetbrains.annotations.NotNull;
import org.jetbrains.annotations.Nullable;

/**
 * Incremental lexer for canonical BASICODE-3 program text.
 *
 * <p>Every statement line starts with a decimal line number, followed by keywords, single-letter
 * variables (optionally suffixed with {@code $}), numeric literals, double-quoted strings and a
 * fixed set of operators. {@code REM} comments run to the end of the line.
 */
public final class BasiCode4Lexer extends LexerBase {
    private CharSequence buffer = "";
    private int bufferEnd;
    private int position;
    private int tokenStart;
    private IElementType tokenType;

    @Override
    public void start(@NotNull CharSequence buffer, int startOffset, int endOffset, int initialState) {
        this.buffer = buffer;
        this.position = startOffset;
        this.tokenStart = startOffset;
        this.bufferEnd = endOffset;
        this.tokenType = null;
        advance();
    }

    @Override
    public int getState() {
        return 0;
    }

    @Override
    public @Nullable IElementType getTokenType() {
        return tokenType;
    }

    @Override
    public int getTokenStart() {
        return tokenStart;
    }

    @Override
    public int getTokenEnd() {
        return position;
    }

    @Override
    public void advance() {
        tokenStart = position;
        tokenType = scan();
    }

    @Override
    public @NotNull CharSequence getBufferSequence() {
        return buffer;
    }

    @Override
    public int getBufferEnd() {
        return bufferEnd;
    }

    private char charAt(int index) {
        return index < bufferEnd ? buffer.charAt(index) : '\0';
    }

    private static boolean isLetter(char c) {
        return (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z');
    }

    private static boolean isDigit(char c) {
        return c >= '0' && c <= '9';
    }

    private boolean atLineStart() {
        if (position == 0) {
            return true;
        }
        char previous = buffer.charAt(position - 1);
        return previous == '\n' || previous == '\r';
    }

    private @Nullable IElementType scan() {
        if (position >= bufferEnd) {
            return null;
        }

        char c = charAt(position);

        if (c == ' ' || c == '\t') {
            while (position < bufferEnd && (charAt(position) == ' ' || charAt(position) == '\t')) {
                position++;
            }
            return TokenType.WHITE_SPACE;
        }

        if (c == '\r' || c == '\n') {
            if (c == '\r' && charAt(position + 1) == '\n') {
                position += 2;
            } else {
                position++;
            }
            return TokenType.WHITE_SPACE;
        }

        if (atLineStart() && isDigit(c)) {
            int digits = position;
            while (isDigit(charAt(digits))) {
                digits++;
            }
            if (!isLetter(charAt(digits)) && charAt(digits) != '.') {
                position = digits;
                return BasiCode4TokenTypes.LINE_NUMBER;
            }
        }

        if (c == '"') {
            position++;
            while (position < bufferEnd && charAt(position) != '"' && charAt(position) != '\n' && charAt(position) != '\r') {
                position++;
            }
            if (charAt(position) == '"') {
                position++;
            }
            return BasiCode4TokenTypes.STRING;
        }

        if (isDigit(c)) {
            while (isDigit(charAt(position))) {
                position++;
            }
            if (charAt(position) == '.') {
                position++;
                while (isDigit(charAt(position))) {
                    position++;
                }
            }
            return BasiCode4TokenTypes.NUMBER;
        }

        if (isLetter(c)) {
            int start = position;
            while (isLetter(charAt(position)) || isDigit(charAt(position))) {
                position++;
            }
            if (charAt(position) == '$') {
                position++;
            }

            String word = buffer.subSequence(start, position).toString().toUpperCase(java.util.Locale.ROOT);
            if ("REM".equals(word)) {
                while (position < bufferEnd && charAt(position) != '\n' && charAt(position) != '\r') {
                    position++;
                }
                return BasiCode4TokenTypes.COMMENT;
            }
            if (BasiCode4TokenTypes.KEYWORDS.contains(word)) {
                return BasiCode4TokenTypes.KEYWORD;
            }
            if (BasiCode4TokenTypes.FUNCTIONS.contains(word)) {
                return BasiCode4TokenTypes.FUNCTION;
            }
            return BasiCode4TokenTypes.IDENTIFIER;
        }

        char next = charAt(position + 1);
        if ((c == '<' && (next == '=' || next == '>')) || (c == '>' && next == '=')) {
            position += 2;
            return BasiCode4TokenTypes.OPERATOR;
        }

        if (c == '=' || c == '<' || c == '>' || c == '+' || c == '-' || c == '*' || c == '/' || c == '^') {
            position++;
            return BasiCode4TokenTypes.OPERATOR;
        }

        if (c == ',' || c == ';' || c == ':' || c == '(' || c == ')') {
            position++;
            return BasiCode4TokenTypes.PUNCTUATION;
        }

        position++;
        return TokenType.BAD_CHARACTER;
    }
}

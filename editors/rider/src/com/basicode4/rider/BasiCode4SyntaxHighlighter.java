package com.basicode4.rider;

import com.intellij.lexer.Lexer;
import com.intellij.openapi.editor.colors.TextAttributesKey;
import com.intellij.openapi.fileTypes.SyntaxHighlighterBase;
import com.intellij.psi.tree.IElementType;
import org.jetbrains.annotations.NotNull;

/** Maps BASICODE lexer tokens onto the platform colour keys. */
public final class BasiCode4SyntaxHighlighter extends SyntaxHighlighterBase {
    @Override
    public @NotNull Lexer getHighlightingLexer() {
        return new BasiCode4Lexer();
    }

    @Override
    public @NotNull TextAttributesKey[] getTokenHighlights(IElementType tokenType) {
        if (tokenType == BasiCode4TokenTypes.LINE_NUMBER) {
            return pack(BasiCode4TokenTypes.LINE_NUMBER_KEY);
        }
        if (tokenType == BasiCode4TokenTypes.KEYWORD) {
            return pack(BasiCode4TokenTypes.KEYWORD_KEY);
        }
        if (tokenType == BasiCode4TokenTypes.FUNCTION) {
            return pack(BasiCode4TokenTypes.FUNCTION_KEY);
        }
        if (tokenType == BasiCode4TokenTypes.IDENTIFIER) {
            return pack(BasiCode4TokenTypes.IDENTIFIER_KEY);
        }
        if (tokenType == BasiCode4TokenTypes.NUMBER) {
            return pack(BasiCode4TokenTypes.NUMBER_KEY);
        }
        if (tokenType == BasiCode4TokenTypes.STRING) {
            return pack(BasiCode4TokenTypes.STRING_KEY);
        }
        if (tokenType == BasiCode4TokenTypes.COMMENT) {
            return pack(BasiCode4TokenTypes.COMMENT_KEY);
        }
        if (tokenType == BasiCode4TokenTypes.OPERATOR) {
            return pack(BasiCode4TokenTypes.OPERATOR_KEY);
        }
        if (tokenType == BasiCode4TokenTypes.PUNCTUATION) {
            return pack(BasiCode4TokenTypes.PUNCTUATION_KEY);
        }
        return EMPTY;
    }
}

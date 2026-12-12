package com.basicode4.rider;

import com.intellij.openapi.editor.DefaultLanguageHighlighterColors;
import com.intellij.openapi.editor.colors.TextAttributesKey;
import com.intellij.psi.tree.IElementType;

import java.util.Set;

/**
 * Lexical token types and colour keys used by the BASICODE syntax highlighter.
 *
 * <p>The keyword and function sets mirror {@code BasiCode4.Core.BasicodeVocabulary} so the editor
 * colours exactly what the compiler accepts.
 */
public final class BasiCode4TokenTypes {
    private BasiCode4TokenTypes() {
    }

    public static final Set<String> KEYWORDS = Set.of(
            "LET", "PRINT", "INPUT", "GOTO", "GOSUB", "RETURN", "IF", "THEN", "FOR", "TO", "STEP",
            "NEXT", "REM", "END", "STOP", "DIM", "READ", "DATA", "RESTORE", "ON", "DEF", "RUN",
            "AND", "OR", "NOT", "TAB");

    public static final Set<String> FUNCTIONS = Set.of(
            "ABS", "ASC", "ATN", "CHR$", "COS", "EXP", "INT", "LEFT$", "LEN", "LOG", "MID$",
            "RIGHT$", "SGN", "SIN", "SQR", "TAN", "VAL");

    public static final IElementType LINE_NUMBER =
            new IElementType("BASICODE_LINE_NUMBER", BasiCode4Language.INSTANCE);
    public static final IElementType KEYWORD =
            new IElementType("BASICODE_KEYWORD", BasiCode4Language.INSTANCE);
    public static final IElementType FUNCTION =
            new IElementType("BASICODE_FUNCTION", BasiCode4Language.INSTANCE);
    public static final IElementType IDENTIFIER =
            new IElementType("BASICODE_IDENTIFIER", BasiCode4Language.INSTANCE);
    public static final IElementType NUMBER =
            new IElementType("BASICODE_NUMBER", BasiCode4Language.INSTANCE);
    public static final IElementType STRING =
            new IElementType("BASICODE_STRING", BasiCode4Language.INSTANCE);
    public static final IElementType COMMENT =
            new IElementType("BASICODE_COMMENT", BasiCode4Language.INSTANCE);
    public static final IElementType OPERATOR =
            new IElementType("BASICODE_OPERATOR", BasiCode4Language.INSTANCE);
    public static final IElementType PUNCTUATION =
            new IElementType("BASICODE_PUNCTUATION", BasiCode4Language.INSTANCE);

    public static final TextAttributesKey LINE_NUMBER_KEY = TextAttributesKey.createTextAttributesKey(
            "BASICODE_LINE_NUMBER", DefaultLanguageHighlighterColors.LINE_COMMENT);
    public static final TextAttributesKey KEYWORD_KEY = TextAttributesKey.createTextAttributesKey(
            "BASICODE_KEYWORD", DefaultLanguageHighlighterColors.KEYWORD);
    public static final TextAttributesKey FUNCTION_KEY = TextAttributesKey.createTextAttributesKey(
            "BASICODE_FUNCTION", DefaultLanguageHighlighterColors.FUNCTION_CALL);
    public static final TextAttributesKey IDENTIFIER_KEY = TextAttributesKey.createTextAttributesKey(
            "BASICODE_IDENTIFIER", DefaultLanguageHighlighterColors.IDENTIFIER);
    public static final TextAttributesKey NUMBER_KEY = TextAttributesKey.createTextAttributesKey(
            "BASICODE_NUMBER", DefaultLanguageHighlighterColors.NUMBER);
    public static final TextAttributesKey STRING_KEY = TextAttributesKey.createTextAttributesKey(
            "BASICODE_STRING", DefaultLanguageHighlighterColors.STRING);
    public static final TextAttributesKey COMMENT_KEY = TextAttributesKey.createTextAttributesKey(
            "BASICODE_COMMENT", DefaultLanguageHighlighterColors.LINE_COMMENT);
    public static final TextAttributesKey OPERATOR_KEY = TextAttributesKey.createTextAttributesKey(
            "BASICODE_OPERATOR", DefaultLanguageHighlighterColors.OPERATION_SIGN);
    public static final TextAttributesKey PUNCTUATION_KEY = TextAttributesKey.createTextAttributesKey(
            "BASICODE_PUNCTUATION", DefaultLanguageHighlighterColors.BRACES);
}

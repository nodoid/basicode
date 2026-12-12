package com.basicode4.rider;

import com.intellij.icons.AllIcons;
import com.intellij.openapi.editor.colors.TextAttributesKey;
import com.intellij.openapi.fileTypes.SyntaxHighlighter;
import com.intellij.openapi.options.colors.AttributesDescriptor;
import com.intellij.openapi.options.colors.ColorDescriptor;
import com.intellij.openapi.options.colors.ColorSettingsPage;
import org.jetbrains.annotations.NotNull;
import org.jetbrains.annotations.Nullable;

import javax.swing.Icon;
import java.util.Map;

/** Adds a BASICODE page to Settings | Editor | Color Scheme. */
public final class BasiCode4ColorSettingsPage implements ColorSettingsPage {
    private static final AttributesDescriptor[] DESCRIPTORS = {
            new AttributesDescriptor("Line number", BasiCode4TokenTypes.LINE_NUMBER_KEY),
            new AttributesDescriptor("Keyword", BasiCode4TokenTypes.KEYWORD_KEY),
            new AttributesDescriptor("Built-in function", BasiCode4TokenTypes.FUNCTION_KEY),
            new AttributesDescriptor("Variable", BasiCode4TokenTypes.IDENTIFIER_KEY),
            new AttributesDescriptor("Number", BasiCode4TokenTypes.NUMBER_KEY),
            new AttributesDescriptor("String", BasiCode4TokenTypes.STRING_KEY),
            new AttributesDescriptor("Comment", BasiCode4TokenTypes.COMMENT_KEY),
            new AttributesDescriptor("Operator", BasiCode4TokenTypes.OPERATOR_KEY),
            new AttributesDescriptor("Punctuation", BasiCode4TokenTypes.PUNCTUATION_KEY),
    };

    private static final String DEMO_TEXT =
            "10 REM BasiCode4 colour demo\n"
            + "20 LET COUNT = 0\n"
            + "30 FOR I = 1 TO 3 STEP 1\n"
            + "40   PRINT \"ITEM \"; I; TAB(8); CHR$(65)\n"
            + "50   IF I > 2 THEN GOSUB 100\n"
            + "60 NEXT I\n"
            + "70 END\n"
            + "100 LET COUNT = COUNT + SIN(0.5) * 2\n"
            + "110 RETURN\n";

    @Override
    public @Nullable Icon getIcon() {
        return AllIcons.FileTypes.Text;
    }

    @Override
    public @NotNull SyntaxHighlighter getHighlighter() {
        return new BasiCode4SyntaxHighlighter();
    }

    @Override
    public @NotNull String getDemoText() {
        return DEMO_TEXT;
    }

    @Override
    public @Nullable Map<String, TextAttributesKey> getAdditionalHighlightingTagToDescriptorMap() {
        return null;
    }

    @Override
    public @NotNull AttributesDescriptor[] getAttributeDescriptors() {
        return DESCRIPTORS;
    }

    @Override
    public @NotNull ColorDescriptor[] getColorDescriptors() {
        return ColorDescriptor.EMPTY_ARRAY;
    }

    @Override
    public @NotNull String getDisplayName() {
        return "BASICODE";
    }
}

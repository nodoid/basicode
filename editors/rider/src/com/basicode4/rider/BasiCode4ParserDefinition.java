package com.basicode4.rider;

import com.intellij.extapi.psi.ASTWrapperPsiElement;
import com.intellij.extapi.psi.PsiFileBase;
import com.intellij.lang.ASTNode;
import com.intellij.lang.ParserDefinition;
import com.intellij.lang.PsiBuilder;
import com.intellij.lang.PsiParser;
import com.intellij.lexer.Lexer;
import com.intellij.openapi.fileTypes.FileType;
import com.intellij.openapi.project.Project;
import com.intellij.psi.FileViewProvider;
import com.intellij.psi.PsiElement;
import com.intellij.psi.PsiFile;
import com.intellij.psi.tree.IFileElementType;
import com.intellij.psi.tree.TokenSet;
import org.jetbrains.annotations.NotNull;

/**
 * Token-level parser definition. BASICODE has no structural PSI in this plugin; the parser simply
 * consumes every token so the platform can build a file view and run the highlighting lexer.
 */
public final class BasiCode4ParserDefinition implements ParserDefinition {
    private static final IFileElementType FILE = new IFileElementType(BasiCode4Language.INSTANCE);
    private static final TokenSet COMMENTS = TokenSet.create(BasiCode4TokenTypes.COMMENT);
    private static final TokenSet STRINGS = TokenSet.create(BasiCode4TokenTypes.STRING);

    @Override
    public @NotNull Lexer createLexer(Project project) {
        return new BasiCode4Lexer();
    }

    @Override
    public @NotNull PsiParser createParser(Project project) {
        return (root, builder) -> {
            PsiBuilder.Marker marker = builder.mark();
            while (builder.getTokenType() != null) {
                builder.advanceLexer();
            }
            marker.done(root);
            return builder.getTreeBuilt();
        };
    }

    @Override
    public @NotNull IFileElementType getFileNodeType() {
        return FILE;
    }

    @Override
    public @NotNull TokenSet getWhitespaceTokens() {
        return TokenSet.WHITE_SPACE;
    }

    @Override
    public @NotNull TokenSet getCommentTokens() {
        return COMMENTS;
    }

    @Override
    public @NotNull TokenSet getStringLiteralElements() {
        return STRINGS;
    }

    @Override
    public @NotNull PsiElement createElement(ASTNode node) {
        return new ASTWrapperPsiElement(node);
    }

    @Override
    public @NotNull PsiFile createFile(FileViewProvider viewProvider) {
        return new BasiCode4File(viewProvider);
    }

    /** Minimal PSI file for a BASICODE document. */
    public static final class BasiCode4File extends PsiFileBase {
        public BasiCode4File(@NotNull FileViewProvider viewProvider) {
            super(viewProvider, BasiCode4Language.INSTANCE);
        }

        @Override
        public @NotNull FileType getFileType() {
            return BasiCode4FileType.INSTANCE;
        }
    }
}

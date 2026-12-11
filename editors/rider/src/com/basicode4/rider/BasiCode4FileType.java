package com.basicode4.rider;

import com.intellij.icons.AllIcons;
import com.intellij.openapi.fileTypes.LanguageFileType;
import org.jetbrains.annotations.NotNull;

import javax.swing.Icon;

public final class BasiCode4FileType extends LanguageFileType {
    public static final BasiCode4FileType INSTANCE = new BasiCode4FileType();

    private BasiCode4FileType() {
        super(BasiCode4Language.INSTANCE);
    }

    @Override
    public @NotNull String getName() {
        return "BASICODE";
    }

    @Override
    public @NotNull String getDescription() {
        return "BASICODE-3 portable BASIC program";
    }

    @Override
    public @NotNull String getDefaultExtension() {
        return "bas";
    }

    @Override
    public @NotNull Icon getIcon() {
        return AllIcons.FileTypes.Text;
    }
}

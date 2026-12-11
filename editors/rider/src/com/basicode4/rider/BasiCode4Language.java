package com.basicode4.rider;

import com.intellij.lang.Language;

public final class BasiCode4Language extends Language {
    public static final BasiCode4Language INSTANCE = new BasiCode4Language();

    private BasiCode4Language() {
        super("BASICODE");
    }
}

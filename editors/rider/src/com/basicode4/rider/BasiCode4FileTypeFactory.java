package com.basicode4.rider;

import com.intellij.openapi.fileTypes.FileTypeConsumer;
import com.intellij.openapi.fileTypes.FileTypeFactory;
import org.jetbrains.annotations.NotNull;

public final class BasiCode4FileTypeFactory extends FileTypeFactory {
    @Override
    public void createFileTypes(@NotNull FileTypeConsumer consumer) {
        // bc1/bc2/bc3 are the extensions used by the BASICODE broadcast archive.
        consumer.consume(BasiCode4FileType.INSTANCE, "bas;bascode;bc1;bc2;bc3");
    }
}

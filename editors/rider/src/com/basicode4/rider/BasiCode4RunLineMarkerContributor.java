package com.basicode4.rider;

import com.intellij.execution.lineMarker.RunLineMarkerContributor;
import com.intellij.icons.AllIcons;
import com.intellij.openapi.vfs.VirtualFile;
import com.intellij.psi.PsiElement;
import com.intellij.psi.PsiFile;
import org.jetbrains.annotations.NotNull;
import org.jetbrains.annotations.Nullable;

/**
 * Puts the IDE's Run and Debug actions in the gutter of a BASICODE program. The actions come from
 * the executors, so they create or reuse the configuration the producer offers.
 */
public final class BasiCode4RunLineMarkerContributor extends RunLineMarkerContributor {
    @Override
    public @Nullable Info getInfo(@NotNull PsiElement element) {
        PsiFile file = element.getContainingFile();
        VirtualFile virtualFile = file == null ? null : file.getVirtualFile();
        if (virtualFile == null || !BasiCode4FileType.INSTANCE.equals(virtualFile.getFileType())) {
            return null;
        }

        if (element.getTextRange().getStartOffset() != 0) {
            return null;
        }

        return withExecutorActions(AllIcons.RunConfigurations.TestState.Run);
    }
}

package com.basicode4.rider;

import com.intellij.execution.actions.ConfigurationContext;
import com.intellij.execution.actions.LazyRunConfigurationProducer;
import com.intellij.execution.configurations.ConfigurationFactory;
import com.intellij.execution.configurations.ConfigurationTypeUtil;
import com.intellij.openapi.util.Ref;
import com.intellij.openapi.vfs.VirtualFile;
import com.intellij.psi.PsiElement;
import com.intellij.psi.PsiFile;
import org.jetbrains.annotations.NotNull;

/** Offers "BASICODE" for an open program, which is what puts the Run and Debug icons in the gutter. */
public final class BasiCode4RunConfigurationProducer extends LazyRunConfigurationProducer<BasiCode4RunConfiguration> {
    @Override
    public @NotNull ConfigurationFactory getConfigurationFactory() {
        return ConfigurationTypeUtil.findConfigurationType(BasiCode4ConfigurationType.class)
                .getConfigurationFactories()[0];
    }

    @Override
    protected boolean setupConfigurationFromContext(
            @NotNull BasiCode4RunConfiguration configuration,
            @NotNull ConfigurationContext context,
            @NotNull Ref<PsiElement> sourceElement) {
        VirtualFile file = programFile(context);
        if (file == null) {
            return false;
        }

        configuration.setProgramPath(file.getPath());
        return true;
    }

    @Override
    public boolean isConfigurationFromContext(
            @NotNull BasiCode4RunConfiguration configuration,
            @NotNull ConfigurationContext context) {
        VirtualFile file = programFile(context);
        return file != null && file.getPath().equals(configuration.getProgramPath());
    }

    private static VirtualFile programFile(ConfigurationContext context) {
        PsiElement location = context.getPsiLocation();
        PsiFile file = location == null ? null : location.getContainingFile();
        VirtualFile virtualFile = file == null ? null : file.getVirtualFile();
        if (virtualFile == null || !BasiCode4FileType.INSTANCE.equals(virtualFile.getFileType())) {
            return null;
        }

        return virtualFile;
    }
}

package com.basicode4.rider;

import com.intellij.execution.RunManager;
import com.intellij.execution.RunnerAndConfigurationSettings;
import com.intellij.execution.configurations.ConfigurationTypeUtil;
import com.intellij.execution.configurations.RunConfiguration;
import com.intellij.openapi.application.ApplicationManager;
import com.intellij.openapi.fileEditor.FileEditorManager;
import com.intellij.openapi.fileEditor.FileEditorManagerListener;
import com.intellij.openapi.project.Project;
import com.intellij.openapi.startup.ProjectActivity;
import com.intellij.openapi.vfs.VirtualFile;
import kotlin.Unit;
import kotlin.coroutines.Continuation;
import org.jetbrains.annotations.NotNull;
import org.jetbrains.annotations.Nullable;

/**
 * Selects the configuration for a BASICODE program when it opens, so the toolbar Run and Debug
 * buttons point at it instead of staying disabled with no configuration chosen.
 */
public final class BasiCode4AutoConfiguration implements ProjectActivity {
    @Override
    public @Nullable Object execute(@NotNull Project project, @NotNull Continuation<? super Unit> continuation) {
        ApplicationManager.getApplication().invokeLater(() -> {
            for (VirtualFile file : FileEditorManager.getInstance(project).getOpenFiles()) {
                if (BasiCode4FileType.INSTANCE.equals(file.getFileType())) {
                    select(project, file);
                }
            }

            project.getMessageBus().connect(project).subscribe(
                    FileEditorManagerListener.FILE_EDITOR_MANAGER,
                    new FileEditorManagerListener() {
                        @Override
                        public void fileOpened(@NotNull FileEditorManager source, @NotNull VirtualFile file) {
                            if (BasiCode4FileType.INSTANCE.equals(file.getFileType())) {
                                select(project, file);
                            }
                        }
                    });
        });
        return Unit.INSTANCE;
    }

    private static void select(Project project, VirtualFile file) {
        RunManager runManager = RunManager.getInstance(project);
        for (RunnerAndConfigurationSettings settings : runManager.getAllSettings()) {
            if (settings.getConfiguration() instanceof BasiCode4RunConfiguration basicode &&
                    file.getPath().equals(basicode.getProgramPath())) {
                runManager.setSelectedConfiguration(settings);
                return;
            }
        }

        BasiCode4ConfigurationType type = ConfigurationTypeUtil.findConfigurationType(BasiCode4ConfigurationType.class);
        RunnerAndConfigurationSettings settings = runManager.createConfiguration(
                "BASICODE: " + file.getName(), type.getConfigurationFactories()[0]);
        ((BasiCode4RunConfiguration) settings.getConfiguration()).setProgramPath(file.getPath());
        runManager.addConfiguration(settings);
        runManager.setSelectedConfiguration(settings);
    }
}

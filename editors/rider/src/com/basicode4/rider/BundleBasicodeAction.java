package com.basicode4.rider;

import com.intellij.execution.configurations.GeneralCommandLine;
import com.intellij.execution.process.CapturingProcessHandler;
import com.intellij.execution.process.ProcessOutput;
import com.intellij.openapi.actionSystem.ActionUpdateThread;
import com.intellij.openapi.actionSystem.AnAction;
import com.intellij.openapi.actionSystem.AnActionEvent;
import com.intellij.openapi.actionSystem.CommonDataKeys;
import com.intellij.openapi.application.ApplicationManager;
import com.intellij.openapi.project.Project;
import com.intellij.openapi.ui.Messages;
import com.intellij.openapi.vfs.VirtualFile;
import org.jetbrains.annotations.NotNull;

import java.nio.charset.StandardCharsets;

public final class BundleBasicodeAction extends AnAction {
    @Override
    public void actionPerformed(@NotNull AnActionEvent event) {
        VirtualFile file = event.getData(CommonDataKeys.VIRTUAL_FILE);
        Project project = event.getProject();
        if (file == null || !BasiCode4FileType.INSTANCE.equals(file.getFileType())) {
            Messages.showWarningDialog(project, "Open a BASICODE file (.bas, .bascode, .bc1, .bc2 or .bc3) first.", "BasiCode4");
            return;
        }

        ApplicationManager.getApplication().executeOnPooledThread(() -> {
            try {
                GeneralCommandLine command = new GeneralCommandLine(BasiCode4Cli.path(), "bundle", file.getPath());
                command.setCharset(StandardCharsets.UTF_8);
                CapturingProcessHandler handler = new CapturingProcessHandler(command);
                ProcessOutput output = handler.runProcess(300_000);
                String stdout = output.getStdout().trim();
                String stderr = output.getStderr().trim();

                ApplicationManager.getApplication().invokeLater(() -> {
                    VirtualFile parent = file.getParent();
                    if (parent != null) {
                        parent.refresh(false, false);
                    }

                    if (output.getExitCode() == 0) {
                        Messages.showInfoMessage(project, stdout.isEmpty() ? "Runnable file created." : stdout, "BASICODE");
                    } else {
                        String message = stderr.isEmpty() ? stdout : stderr;
                        if (message.isEmpty()) {
                            message = "Bundle failed (exit " + output.getExitCode() + ").";
                        }

                        Messages.showErrorDialog(project, message, "BasiCode4");
                    }
                });
            } catch (Exception exception) {
                ApplicationManager.getApplication().invokeLater(() ->
                        Messages.showErrorDialog(
                                project,
                                "Could not run " + BasiCode4Cli.path() + ": " + exception.getMessage(),
                                "BasiCode4"));
            }
        });
    }

    @Override
    public void update(@NotNull AnActionEvent event) {
        VirtualFile file = event.getData(CommonDataKeys.VIRTUAL_FILE);
        event.getPresentation().setEnabled(file != null && BasiCode4FileType.INSTANCE.equals(file.getFileType()));
    }

    @Override
    public @NotNull ActionUpdateThread getActionUpdateThread() {
        return ActionUpdateThread.BGT;
    }
}

package com.basicode4.rider;

import com.intellij.execution.configurations.GeneralCommandLine;
import com.intellij.execution.process.CapturingProcessHandler;
import com.intellij.execution.process.ProcessOutput;
import com.intellij.notification.Notification;
import com.intellij.notification.NotificationGroupManager;
import com.intellij.notification.NotificationType;
import com.intellij.openapi.fileEditor.FileDocumentManager;
import com.intellij.openapi.fileEditor.FileDocumentManagerListener;
import com.intellij.openapi.vfs.VirtualFile;
import org.jetbrains.annotations.NotNull;

import java.nio.charset.StandardCharsets;

public final class BasiCode4SaveChecker implements FileDocumentManagerListener {
    @Override
    public void beforeDocumentSaving(@NotNull com.intellij.openapi.editor.Document document) {
        VirtualFile file = FileDocumentManager.getInstance().getFile(document);
        if (file == null || !BasiCode4FileType.INSTANCE.equals(file.getFileType())) {
            return;
        }

        try {
            GeneralCommandLine command = new GeneralCommandLine(BasiCode4Cli.path(), "check", file.getPath());
            command.setCharset(StandardCharsets.UTF_8);
            ProcessOutput output = new CapturingProcessHandler(command).runProcess(15_000);
            if (output.getExitCode() == 0) {
                return;
            }

            String message = (output.getStdout() + output.getStderr()).trim();
            if (message.isEmpty()) {
                message = "The BASICODE checker exited with code " + output.getExitCode() + ".";
            }

            Notification notification = NotificationGroupManager.getInstance()
                    .getNotificationGroup("BASICODE")
                    .createNotification("BASICODE portability check", message, NotificationType.WARNING);
            notification.notify(null);
        } catch (Exception exception) {
            NotificationGroupManager.getInstance()
                    .getNotificationGroup("BASICODE")
                    .createNotification(
                            "BASICODE checker unavailable",
                            "Could not run " + BasiCode4Cli.path() + ": " + exception.getMessage(),
                            NotificationType.ERROR)
                    .notify(null);
        }
    }
}

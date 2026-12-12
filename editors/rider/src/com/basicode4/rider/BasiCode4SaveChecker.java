package com.basicode4.rider;

import com.intellij.execution.configurations.GeneralCommandLine;
import com.intellij.execution.process.CapturingProcessHandler;
import com.intellij.execution.process.ProcessOutput;
import com.intellij.notification.Notification;
import com.intellij.notification.NotificationGroupManager;
import com.intellij.notification.NotificationType;
import com.intellij.openapi.editor.Document;
import com.intellij.openapi.fileEditor.FileDocumentManager;
import com.intellij.openapi.fileEditor.FileDocumentManagerListener;
import com.intellij.openapi.vfs.VirtualFile;
import com.intellij.util.concurrency.AppExecutorUtil;
import org.jetbrains.annotations.NotNull;

import java.nio.charset.StandardCharsets;

/**
 * Runs the portability checker once a BASICODE document has been saved.
 *
 * <p>The check launches the CLI, so it runs after the save (to see the saved bytes) and on a
 * background thread: spawning a process from {@code beforeDocumentSaving} blocks the EDT and is
 * reported as a slow operation.
 */
public final class BasiCode4SaveChecker implements FileDocumentManagerListener {
    @Override
    public void afterDocumentSaved(@NotNull Document document) {
        VirtualFile file = FileDocumentManager.getInstance().getFile(document);
        if (file == null || !BasiCode4FileType.INSTANCE.equals(file.getFileType())) {
            return;
        }

        String path = file.getPath();
        AppExecutorUtil.getAppExecutorService().execute(() -> check(path));
    }

    private static void check(@NotNull String path) {
        try {
            GeneralCommandLine command = new GeneralCommandLine(BasiCode4Cli.path(), "check", path);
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

package com.basicode4.rider;

import com.intellij.execution.ExecutionException;
import com.intellij.openapi.actionSystem.ActionUpdateThread;
import com.intellij.openapi.actionSystem.AnAction;
import com.intellij.openapi.actionSystem.AnActionEvent;
import com.intellij.openapi.actionSystem.CommonDataKeys;
import com.intellij.openapi.project.Project;
import com.intellij.openapi.ui.Messages;
import com.intellij.openapi.vfs.VirtualFile;
import com.intellij.xdebugger.XDebugProcess;
import com.intellij.xdebugger.XDebugProcessStarter;
import com.intellij.xdebugger.XDebugSession;
import com.intellij.xdebugger.XDebuggerManager;
import org.jetbrains.annotations.NotNull;

/**
 * Starts a Rider debug session for the active program. Breakpoints set with the IDE's own line
 * breakpoint action (F9) are sent to the adapter when the session starts.
 */
public final class DebugBasicodeAction extends AnAction {
    @Override
    public void actionPerformed(@NotNull AnActionEvent event) {
        VirtualFile file = event.getData(CommonDataKeys.VIRTUAL_FILE);
        Project project = event.getProject();
        if (file == null || project == null || !BasiCode4FileType.INSTANCE.equals(file.getFileType())) {
            Messages.showWarningDialog(project, "Open a BASICODE file (.bas, .bascode, .bc1, .bc2 or .bc3) first.", "BasiCode4");
            return;
        }

        try {
            XDebuggerManager.getInstance(project)
                    .newSessionBuilder(new XDebugProcessStarter() {
                        @Override
                        public @NotNull XDebugProcess start(final @NotNull XDebugSession session) throws ExecutionException {
                            return new BasiCode4DebugProcess(session, project, file);
                        }
                    })
                    .sessionName("BASICODE: " + file.getName())
                    // No run configuration backs this session, so the tab must be created explicitly.
                    .showTab(true)
                    .startSession();
        } catch (ExecutionException exception) {
            Messages.showErrorDialog(
                    project,
                    "Could not start " + BasiCode4Cli.path() + " debug: " + exception.getMessage(),
                    "BasiCode4");
        }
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

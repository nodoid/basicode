package com.basicode4.rider;

import com.intellij.execution.ExecutionException;
import com.intellij.openapi.project.Project;
import com.intellij.openapi.vfs.LocalFileSystem;
import com.intellij.openapi.vfs.VirtualFile;
import com.intellij.xdebugger.XDebugProcess;
import com.intellij.xdebugger.XDebugProcessStarter;
import com.intellij.xdebugger.XDebugSession;
import com.intellij.xdebugger.XDebuggerManager;
import org.jetbrains.annotations.NotNull;

import java.io.File;

/** Starts the DAP session shared by the debug run configuration and the Tools action. */
final class BasiCode4DebugSession {
    private BasiCode4DebugSession() {
    }

    static void start(@NotNull Project project, @NotNull File program) throws ExecutionException {
        VirtualFile file = LocalFileSystem.getInstance().refreshAndFindFileByIoFile(program);
        if (file == null) {
            throw new ExecutionException("Program not found: " + program);
        }

        start(project, file);
    }

    static void start(@NotNull Project project, @NotNull VirtualFile file) throws ExecutionException {
        XDebuggerManager.getInstance(project)
                .newSessionBuilder(new XDebugProcessStarter() {
                    @Override
                    public @NotNull XDebugProcess start(final @NotNull XDebugSession session) throws ExecutionException {
                        return new BasiCode4DebugProcess(session, project, file);
                    }
                })
                .sessionName("BASICODE: " + file.getName())
                // No run configuration backs the Tools action, so the tab must be created explicitly.
                .showTab(true)
                .startSession();
    }
}

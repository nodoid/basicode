package com.basicode4.rider;

import com.intellij.execution.ExecutionException;
import com.intellij.execution.configurations.GeneralCommandLine;
import com.intellij.execution.filters.TextConsoleBuilderFactory;
import com.intellij.execution.process.ProcessHandler;
import com.intellij.execution.ui.ConsoleView;
import com.intellij.execution.ui.ConsoleViewContentType;
import com.intellij.execution.ui.ExecutionConsole;
import com.intellij.openapi.application.ApplicationManager;
import com.intellij.openapi.project.Project;
import com.intellij.openapi.vfs.VirtualFile;
import com.intellij.xdebugger.XDebugProcess;
import com.intellij.xdebugger.XDebugSession;
import com.intellij.xdebugger.evaluation.XDebuggerEditorsProvider;
import org.jetbrains.annotations.NotNull;
import org.jetbrains.annotations.Nullable;

import java.nio.charset.StandardCharsets;

/** Rider's side of a BASICODE debug session: the adapter process plus the DAP client above it. */
final class BasiCode4DebugProcess extends XDebugProcess {
    private final ConsoleView console;
    private final BasiCode4ProcessHandler handler;
    private final BasiCode4Dap dap;
    private final XDebuggerEditorsProvider editorsProvider;

    BasiCode4DebugProcess(XDebugSession session, Project project, VirtualFile file) throws ExecutionException {
        super(session);
        this.console = TextConsoleBuilderFactory.getInstance().createBuilder(project).getConsole();
        this.editorsProvider = new XDebuggerEditorsProvider() {
            @Override
            public @NotNull com.intellij.openapi.fileTypes.FileType getFileType() {
                return BasiCode4FileType.INSTANCE;
            }

            @Override
            public @NotNull com.intellij.openapi.editor.Document createDocument(
                    @NotNull Project project,
                    @NotNull String text,
                    @Nullable com.intellij.xdebugger.XSourcePosition position,
                    @NotNull com.intellij.xdebugger.evaluation.EvaluationMode mode) {
                return com.intellij.openapi.editor.EditorFactory.getInstance().createDocument(text);
            }
        };

        GeneralCommandLine command = new GeneralCommandLine(BasiCode4Cli.path(), "debug", file.getPath());
        command.setCharset(StandardCharsets.UTF_8);
        if (project.getBasePath() != null) {
            command.setWorkDirectory(project.getBasePath());
        }

        Process nativeProcess = command.createProcess();
        this.handler = new BasiCode4ProcessHandler(nativeProcess);
        this.dap = new BasiCode4Dap(
                this,
                project,
                session,
                file,
                nativeProcess.getInputStream(),
                nativeProcess.getOutputStream());
    }

    @Override
    public @NotNull ExecutionConsole createConsole() {
        return console;
    }

    @Override
    protected @NotNull ProcessHandler doGetProcessHandler() {
        return handler;
    }

    @Override
    public @NotNull XDebuggerEditorsProvider getEditorsProvider() {
        return editorsProvider;
    }

    @Override
    public void sessionInitialized() {
        handler.startNotify();
        dap.start();
    }

    @Override
    public void resume() {
        dap.resume();
    }

    @Override
    public void startStepOver() {
        dap.stepOver();
    }

    @Override
    public void startStepInto() {
        dap.stepInto();
    }

    @Override
    public void startStepOut() {
        dap.stepOut();
    }

    @Override
    public void stop() {
        dap.disconnect();
    }

    void printOutput(String text) {
        ApplicationManager.getApplication().invokeLater(() ->
                console.print(text, ConsoleViewContentType.NORMAL_OUTPUT));
    }

    void sessionTerminated() {
        handler.destroyProcess();
        getSession().stop();
    }

    void dispose() {
        handler.destroyProcess();
    }
}

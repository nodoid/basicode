package com.basicode4.rider;

import com.intellij.openapi.actionSystem.ActionUpdateThread;
import com.intellij.openapi.actionSystem.AnAction;
import com.intellij.openapi.actionSystem.AnActionEvent;
import com.intellij.openapi.actionSystem.CommonDataKeys;
import com.intellij.openapi.editor.Editor;
import com.intellij.openapi.project.Project;
import com.intellij.openapi.vfs.VirtualFile;
import com.intellij.xdebugger.XDebuggerManager;
import com.intellij.xdebugger.breakpoints.XBreakpointManager;
import com.intellij.xdebugger.breakpoints.XBreakpointProperties;
import com.intellij.xdebugger.breakpoints.XBreakpointType;
import com.intellij.xdebugger.breakpoints.XLineBreakpoint;
import org.jetbrains.annotations.NotNull;

/**
 * Toggles a BASICODE line breakpoint at the caret. Rider's generic Toggle Breakpoint action only
 * offers breakpoint types whose debugger is registered for the file, so the plugin provides its own.
 */
public final class ToggleBreakpointAction extends AnAction {
    @Override
    public void actionPerformed(@NotNull AnActionEvent event) {
        VirtualFile file = event.getData(CommonDataKeys.VIRTUAL_FILE);
        Project project = event.getProject();
        Editor editor = event.getData(CommonDataKeys.EDITOR);
        if (file == null || project == null || editor == null ||
                !BasiCode4FileType.INSTANCE.equals(file.getFileType())) {
            return;
        }

        BasiCode4BreakpointType type = XBreakpointType.EXTENSION_POINT_NAME
                .findExtension(BasiCode4BreakpointType.class);
        if (type == null) {
            return;
        }

        int line = editor.getCaretModel().getLogicalPosition().getLine();
        XBreakpointManager manager = XDebuggerManager.getInstance(project).getBreakpointManager();
        XLineBreakpoint<XBreakpointProperties<?>> existing = manager.findBreakpointAtLine(type, file, line);
        if (existing != null) {
            manager.removeBreakpoint(existing);
            return;
        }

        manager.addLineBreakpoint(type, file.getUrl(), line, new BasiCode4BreakpointType.Properties());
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

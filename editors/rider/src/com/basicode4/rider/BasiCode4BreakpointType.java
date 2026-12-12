package com.basicode4.rider;

import com.intellij.openapi.project.Project;
import com.intellij.openapi.vfs.VirtualFile;
import com.intellij.xdebugger.breakpoints.XBreakpointProperties;
import com.intellij.xdebugger.breakpoints.XLineBreakpointType;
import org.jetbrains.annotations.NotNull;

/**
 * Makes the IDE's own line-breakpoint action work in BASICODE files. The lines are physical editor
 * lines, which is what the BasiCode4 adapter maps to BASIC line numbers.
 */
public final class BasiCode4BreakpointType extends XLineBreakpointType<XBreakpointProperties<?>> {
    public BasiCode4BreakpointType() {
        super("basicode-line", "BASICODE Line Breakpoint");
    }

    @Override
    public boolean canPutAt(@NotNull VirtualFile file, int line, @NotNull Project project) {
        return BasiCode4FileType.INSTANCE.equals(file.getFileType());
    }

    @Override
    public @NotNull XBreakpointProperties<?> createBreakpointProperties(@NotNull VirtualFile file, int line) {
        return new Properties();
    }

    /** Breakpoints here have no extra settings; the line number is all the adapter needs. */
    public static final class Properties extends XBreakpointProperties<Object> {
        @Override
        public Object getState() {
            return null;
        }

        @Override
        public void loadState(@NotNull Object state) {
            // Nothing to restore: the breakpoint is its line.
        }
    }
}

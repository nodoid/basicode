package com.basicode4.rider;

import com.intellij.xdebugger.frame.XExecutionStack;
import com.intellij.xdebugger.frame.XStackFrame;
import com.intellij.xdebugger.frame.XSuspendContext;
import org.jetbrains.annotations.NotNull;
import org.jetbrains.annotations.Nullable;

import java.util.List;

/**
 * The paused state of a BASICODE debug session: one execution stack whose frames come from the DAP
 * <code>stackTrace</code> response.
 */
final class BasiCode4SuspendContext extends XSuspendContext {
    private final BasiCode4ExecutionStack stack;

    BasiCode4SuspendContext(List<XStackFrame> frames) {
        this.stack = new BasiCode4ExecutionStack(frames);
    }

    @Override
    public @NotNull XExecutionStack getActiveExecutionStack() {
        return stack;
    }

    @Override
    public @NotNull XExecutionStack[] getExecutionStacks() {
        return new XExecutionStack[]{stack};
    }

    private static final class BasiCode4ExecutionStack extends XExecutionStack {
        private final List<XStackFrame> frames;

        BasiCode4ExecutionStack(List<XStackFrame> frames) {
            super("BASICODE");
            this.frames = frames;
        }

        @Override
        public @Nullable XStackFrame getTopFrame() {
            return frames.isEmpty() ? null : frames.get(0);
        }

        @Override
        public void computeStackFrames(int firstFrameIndex, @NotNull XStackFrameContainer container) {
            if (firstFrameIndex >= frames.size()) {
                container.addStackFrames(List.of(), true);
                return;
            }

            container.addStackFrames(frames.subList(firstFrameIndex, frames.size()), true);
        }
    }
}

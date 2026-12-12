package com.basicode4.rider;

import com.intellij.execution.process.ProcessHandler;
import org.jetbrains.annotations.NotNull;
import org.jetbrains.annotations.Nullable;

import java.io.OutputStream;

/**
 * A process handler that leaves stdin/stdout to the DAP client: the platform must not read the
 * protocol stream as console text.
 */
final class BasiCode4ProcessHandler extends ProcessHandler {
    private final Process process;

    BasiCode4ProcessHandler(Process process) {
        this.process = process;
    }

    Process process() {
        return process;
    }

    @Override
    protected void destroyProcessImpl() {
        process.destroy();
        notifyProcessTerminated(1);
    }

    @Override
    protected void detachProcessImpl() {
        process.destroy();
        notifyProcessDetached();
    }

    @Override
    public boolean detachIsDefault() {
        return false;
    }

    @Override
    public @Nullable OutputStream getProcessInput() {
        return process.getOutputStream();
    }

    @Override
    public boolean isProcessTerminated() {
        return !process.isAlive();
    }

    @Override
    public @NotNull String toString() {
        return "BASICODE debug adapter";
    }
}

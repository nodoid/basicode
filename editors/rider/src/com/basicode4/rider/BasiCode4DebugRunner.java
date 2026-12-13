package com.basicode4.rider;

import com.intellij.execution.ExecutionException;
import com.intellij.execution.configurations.RunProfile;
import com.intellij.execution.configurations.RunProfileState;
import com.intellij.execution.configurations.RunnerSettings;
import com.intellij.execution.executors.DefaultDebugExecutor;
import com.intellij.execution.runners.ExecutionEnvironment;
import com.intellij.execution.runners.GenericProgramRunner;
import com.intellij.execution.ui.RunContentDescriptor;
import org.jetbrains.annotations.NotNull;
import org.jetbrains.annotations.Nullable;

import java.io.File;

/** Runs a BASICODE configuration through the debug adapter instead of a plain process. */
public final class BasiCode4DebugRunner extends GenericProgramRunner<RunnerSettings> {
    @Override
    public @NotNull String getRunnerId() {
        return DefaultDebugExecutor.EXECUTOR_ID;
    }

    @Override
    public boolean canRun(@NotNull String executorId, @NotNull RunProfile profile) {
        return DefaultDebugExecutor.EXECUTOR_ID.equals(executorId) && profile instanceof BasiCode4RunConfiguration;
    }

    @Override
    protected @Nullable RunContentDescriptor doExecute(
            @NotNull RunProfileState state,
            @NotNull ExecutionEnvironment environment) throws ExecutionException {
        BasiCode4RunConfiguration configuration = (BasiCode4RunConfiguration) environment.getRunProfile();
        // The session builds its own tab, so there is no descriptor to attach.
        BasiCode4DebugSession.start(environment.getProject(), new File(configuration.getProgramPath()));
        return null;
    }
}

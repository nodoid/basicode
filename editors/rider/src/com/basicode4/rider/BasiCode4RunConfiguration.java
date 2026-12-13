package com.basicode4.rider;

import com.intellij.execution.ExecutionException;
import com.intellij.execution.ExecutionManager;
import com.intellij.execution.Executor;
import com.intellij.execution.configurations.CommandLineState;
import com.intellij.execution.configurations.ConfigurationFactory;
import com.intellij.execution.configurations.RunConfigurationBase;
import com.intellij.execution.configurations.RunConfigurationOptions;
import com.intellij.execution.configurations.RunProfileState;
import com.intellij.execution.configurations.RuntimeConfigurationException;
import com.intellij.execution.process.OSProcessHandler;
import com.intellij.execution.process.ProcessHandler;
import com.intellij.execution.configurations.GeneralCommandLine;
import com.intellij.execution.runners.ExecutionEnvironment;
import com.intellij.openapi.fileChooser.FileChooserDescriptorFactory;
import com.intellij.openapi.options.SettingsEditor;
import com.intellij.openapi.project.Project;
import com.intellij.openapi.ui.TextFieldWithBrowseButton;
import com.intellij.util.execution.ParametersListUtil;
import org.jetbrains.annotations.NotNull;

import javax.swing.JLabel;
import javax.swing.JPanel;
import java.awt.BorderLayout;
import java.io.File;
import java.nio.charset.StandardCharsets;

/** A BASICODE program plus the host-platform CLI executable that runs it. */
public final class BasiCode4RunConfiguration extends RunConfigurationBase<BasiCode4RunConfiguration.Options> {
    public static final class Options extends RunConfigurationOptions {
        private String programPath = "";

        public String getProgramPath() {
            return programPath;
        }

        public void setProgramPath(String path) {
            programPath = path == null ? "" : path;
        }
    }

    BasiCode4RunConfiguration(@NotNull Project project, @NotNull ConfigurationFactory factory, String name) {
        super(project, factory, name);
    }

    @Override
    protected @NotNull Class<? extends RunConfigurationOptions> getOptionsClass() {
        return Options.class;
    }

    private Options options() {
        return (Options) getOptions();
    }

    public String getProgramPath() {
        return options().getProgramPath();
    }

    public void setProgramPath(String path) {
        options().setProgramPath(path);
        if (!path.isBlank()) {
            setName("BASICODE: " + new File(path).getName());
        }
    }

    @Override
    public void checkConfiguration() throws RuntimeConfigurationException {
        String path = getProgramPath();
        if (path.isBlank()) {
            throw new RuntimeConfigurationException("Choose a BASICODE program to run.");
        }

        if (!new File(path).isFile()) {
            throw new RuntimeConfigurationException("Program not found: " + path);
        }

        if (!BasiCode4Cli.isResolved()) {
            throw new RuntimeConfigurationException(
                    "The BasiCode4 CLI was not found. Install it with scripts/install-cli.sh or set BASICODE_CLI.");
        }
    }

    @Override
    public @NotNull SettingsEditor<? extends com.intellij.execution.configurations.RunConfiguration> getConfigurationEditor() {
        return new Editor();
    }

    @Override
    public @NotNull RunProfileState getState(@NotNull Executor executor, @NotNull ExecutionEnvironment environment)
            throws ExecutionException {
        String path = getProgramPath();
        if (path.isBlank()) {
            throw new ExecutionException("Choose a BASICODE program to run.");
        }

        // BasiCode4DebugRunner handles the debug executor and never asks this state for a process.
        return new CommandLineState(environment) {
            @Override
            protected @NotNull ProcessHandler startProcess() throws ExecutionException {
                GeneralCommandLine commandLine = new GeneralCommandLine(BasiCode4Cli.path(), "run", path);
                commandLine.setCharset(StandardCharsets.UTF_8);
                File directory = new File(path).getParentFile();
                if (directory != null) {
                    commandLine.setWorkDirectory(directory);
                }

                return new OSProcessHandler(commandLine);
            }
        };
    }

    private static final class Editor extends SettingsEditor<BasiCode4RunConfiguration> {
        private final TextFieldWithBrowseButton field = new TextFieldWithBrowseButton();
        private final JPanel panel = new JPanel(new BorderLayout(8, 0));

        Editor() {
            panel.add(new JLabel("Program:"), BorderLayout.WEST);
            panel.add(field, BorderLayout.CENTER);
            field.addBrowseFolderListener(
                    "Select BASICODE Program",
                    null,
                    null,
                    FileChooserDescriptorFactory.createSingleFileDescriptor(BasiCode4FileType.INSTANCE));
        }

        @Override
        protected void resetEditorFrom(@NotNull BasiCode4RunConfiguration configuration) {
            field.setText(configuration.getProgramPath());
        }

        @Override
        protected void applyEditorTo(@NotNull BasiCode4RunConfiguration configuration) {
            configuration.setProgramPath(ParametersListUtil.parse(field.getText()).stream().findFirst().orElse(""));
        }

        @Override
        protected @NotNull javax.swing.JComponent createEditor() {
            return panel;
        }
    }
}

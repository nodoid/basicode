package com.basicode4.rider;

import com.intellij.execution.configurations.ConfigurationFactory;
import com.intellij.execution.configurations.ConfigurationTypeBase;
import com.intellij.execution.configurations.RunConfiguration;
import com.intellij.icons.AllIcons;
import com.intellij.openapi.project.Project;
import org.jetbrains.annotations.NotNull;

/**
 * The run configuration type that gives BASICODE files the IDE's Run and Debug actions: the gutter
 * icons, the toolbar buttons and the run widget all need a configuration type to build on.
 */
public final class BasiCode4ConfigurationType extends ConfigurationTypeBase {
    public static final String ID = "BasiCode4RunConfiguration";

    public BasiCode4ConfigurationType() {
        super(ID, "BASICODE", "Runs a BASICODE program with the BasiCode4 CLI", AllIcons.RunConfigurations.Application);
        addFactory(new Factory(this));
    }

    public static final class Factory extends ConfigurationFactory {
        Factory(@NotNull ConfigurationTypeBase type) {
            super(type);
        }

        @Override
        public @NotNull RunConfiguration createTemplateConfiguration(@NotNull Project project) {
            return new BasiCode4RunConfiguration(project, this, "BASICODE");
        }
    }
}

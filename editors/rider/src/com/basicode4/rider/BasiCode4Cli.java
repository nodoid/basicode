package com.basicode4.rider;

import java.nio.file.Files;
import java.nio.file.Path;

final class BasiCode4Cli {
    private BasiCode4Cli() {
    }

    static String path() {
        String configured = System.getenv("BASICODE_CLI");
        if (configured != null && !configured.isBlank()) {
            return configured;
        }

        String local = System.getenv("LOCALAPPDATA");
        if (local != null && !local.isBlank()) {
            Path installed = Path.of(local, "BasiCode4", "basicode.exe");
            if (Files.isRegularFile(installed)) {
                return installed.toString();
            }
        }

        return "basicode";
    }
}

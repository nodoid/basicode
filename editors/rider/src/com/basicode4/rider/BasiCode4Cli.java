package com.basicode4.rider;

import com.intellij.openapi.util.SystemInfoRt;

import java.nio.file.Files;
import java.nio.file.Path;
import java.util.ArrayList;
import java.util.List;

final class BasiCode4Cli {
    private BasiCode4Cli() {
    }

    static String path() {
        String configured = System.getenv("BASICODE_CLI");
        if (configured != null && !configured.isBlank()) {
            return configured;
        }

        for (Path installed : perUserInstalls()) {
            if (Files.isRegularFile(installed)) {
                return installed.toString();
            }
        }

        return executableName();
    }

    /** The CLI file name on this host, so a PATH lookup finds the platform executable. */
    static String executableName() {
        return SystemInfoRt.isWindows ? "basicode.exe" : "basicode";
    }

    static boolean isResolved() {
        String path = path();
        return path.equals(executableName()) || Files.isRegularFile(Path.of(path));
    }

    /** The per-user install locations used by the documentation, most specific first. */
    private static List<Path> perUserInstalls() {
        List<Path> installs = new ArrayList<>();

        String localAppData = System.getenv("LOCALAPPDATA");
        if (localAppData != null && !localAppData.isBlank()) {
            installs.add(Path.of(localAppData, "BasiCode4", "basicode.exe"));
        }

        String home = System.getProperty("user.home");
        if (home != null && !home.isBlank()) {
            if (SystemInfoRt.isMac) {
                installs.add(Path.of(home, "Library", "Application Support", "BasiCode4", "basicode"));
            } else if (SystemInfoRt.isUnix) {
                String dataHome = System.getenv("XDG_DATA_HOME");
                Path share = dataHome != null && !dataHome.isBlank()
                        ? Path.of(dataHome)
                        : Path.of(home, ".local", "share");
                installs.add(share.resolve("BasiCode4").resolve("basicode"));
            }
        }

        return installs;
    }
}

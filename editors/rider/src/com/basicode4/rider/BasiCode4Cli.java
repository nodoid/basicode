package com.basicode4.rider;

final class BasiCode4Cli {
    private BasiCode4Cli() {
    }

    static String path() {
        String configured = System.getenv("BASICODE_CLI");
        return configured == null || configured.isBlank() ? "basicode" : configured;
    }
}

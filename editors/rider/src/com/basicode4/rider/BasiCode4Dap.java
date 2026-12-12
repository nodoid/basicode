package com.basicode4.rider;

import com.google.gson.JsonArray;
import com.google.gson.JsonObject;
import com.google.gson.JsonParser;
import com.intellij.openapi.application.ApplicationManager;
import com.intellij.openapi.vfs.VfsUtilCore;
import com.intellij.openapi.vfs.VirtualFile;
import com.intellij.xdebugger.XDebugSession;
import com.intellij.xdebugger.breakpoints.XBreakpointManager;
import com.intellij.xdebugger.breakpoints.XLineBreakpoint;
import com.intellij.xdebugger.frame.XNamedValue;
import com.intellij.xdebugger.frame.XStackFrame;
import com.intellij.xdebugger.frame.XValueNode;
import com.intellij.xdebugger.frame.XValuePlace;
import org.jetbrains.annotations.NotNull;

import java.io.BufferedInputStream;
import java.io.IOException;
import java.io.InputStream;
import java.io.OutputStream;
import java.nio.charset.StandardCharsets;
import java.util.ArrayList;
import java.util.List;
import java.util.Map;
import java.util.concurrent.ConcurrentHashMap;
import java.util.function.Consumer;

/**
 * Minimal Debug Adapter Protocol client for <code>basicode debug</code>. Requests are correlated by
 * sequence number and handled on the reader thread, so nothing blocks the protocol stream.
 */
final class BasiCode4Dap {
    private final BasiCode4DebugProcess process;
    private final XDebugSession session;
    private final com.intellij.xdebugger.breakpoints.XBreakpointManager breakpointManager;
    private final VirtualFile file;
    private final InputStream input;
    private final OutputStream output;
    private final String program;
    private final Map<Integer, Consumer<JsonObject>> pending = new ConcurrentHashMap<>();
    private final Object writeLock = new Object();
    private int nextSequence = 1;
    private volatile int nextRequestId = 1;
    private volatile boolean closed;

    BasiCode4Dap(
            BasiCode4DebugProcess process,
            com.intellij.openapi.project.Project project,
            XDebugSession session,
            VirtualFile file,
            InputStream input,
            OutputStream output) {
        this.process = process;
        this.session = session;
        this.breakpointManager = com.intellij.xdebugger.XDebuggerManager.getInstance(project).getBreakpointManager();
        this.file = file;
        this.input = input;
        this.output = output;
        this.program = file.getPath();
    }

    void start() {
        Thread reader = new Thread(this::readLoop, "BASICODE DAP reader");
        reader.setDaemon(true);
        reader.start();

        request("initialize", new JsonObject(), response -> {
            JsonObject launch = new JsonObject();
            launch.addProperty("program", program);
            launch.addProperty("stopOnEntry", true);
            send("launch", launch);
        });
    }

    void resume() {
        send("continue", threadArguments());
    }

    void stepOver() {
        send("next", threadArguments());
    }

    void stepInto() {
        send("stepIn", threadArguments());
    }

    void stepOut() {
        send("stepOut", threadArguments());
    }

    void disconnect() {
        closed = true;
        JsonObject arguments = new JsonObject();
        arguments.addProperty("terminateDebuggee", true);
        send("disconnect", arguments);
        process.dispose();
    }

    private static JsonObject threadArguments() {
        JsonObject arguments = new JsonObject();
        arguments.addProperty("threadId", 1);
        return arguments;
    }

    private void request(String command, JsonObject arguments, Consumer<JsonObject> callback) {
        int id = nextRequestId++;
        if (callback != null) {
            pending.put(id, callback);
        }

        send(command, arguments, id);
    }

    private void send(String command, JsonObject arguments) {
        send(command, arguments, nextRequestId++);
    }

    private void send(String command, JsonObject arguments, int id) {
        JsonObject message = new JsonObject();
        message.addProperty("seq", nextSequence++);
        message.addProperty("type", "request");
        message.addProperty("command", command);
        message.add("arguments", arguments);
        // The adapter answers with this id in request_seq.
        message.addProperty("id", id);

        byte[] body = message.toString().getBytes(StandardCharsets.UTF_8);
        byte[] header = ("Content-Length: " + body.length + "\r\n\r\n").getBytes(StandardCharsets.UTF_8);
        synchronized (writeLock) {
            try {
                output.write(header);
                output.write(body);
                output.flush();
            } catch (IOException ignored) {
                closed = true;
            }
        }
    }

    private void readLoop() {
        try (BufferedInputStream stream = new BufferedInputStream(input)) {
            while (!closed) {
                int length = readHeader(stream);
                if (length < 0) {
                    break;
                }

                byte[] body = stream.readNBytes(length);
                if (body.length < length) {
                    break;
                }

                handle(JsonParser.parseString(new String(body, StandardCharsets.UTF_8)).getAsJsonObject());
            }
        } catch (IOException ignored) {
            // The adapter closed the stream: the session is over.
        } finally {
            ApplicationManager.getApplication().invokeLater(process::sessionTerminated);
        }
    }

    private static int readHeader(InputStream stream) throws IOException {
        int length = -1;
        StringBuilder line = new StringBuilder();
        int character;
        while ((character = stream.read()) >= 0) {
            if (character == '\r') {
                continue;
            }

            if (character != '\n') {
                line.append((char) character);
                continue;
            }

            String header = line.toString();
            line.setLength(0);
            if (header.isEmpty()) {
                return length;
            }

            if (header.startsWith("Content-Length:")) {
                try {
                    length = Integer.parseInt(header.substring("Content-Length:".length()).trim());
                } catch (NumberFormatException ignored) {
                    return -1;
                }
            }
        }

        return -1;
    }

    private void handle(JsonObject message) {
        String type = message.has("type") ? message.get("type").getAsString() : "";
        if ("response".equals(type) && message.has("request_seq")) {
            Consumer<JsonObject> callback = pending.remove(message.get("request_seq").getAsInt());
            if (callback != null) {
                callback.accept(message);
            }

            return;
        }

        if ("event".equals(type) && message.has("event")) {
            handleEvent(
                    message.get("event").getAsString(),
                    message.has("body") ? message.getAsJsonObject("body") : new JsonObject());
        }
    }

    private void handleEvent(String event, JsonObject body) {
        switch (event) {
            case "initialized" -> {
                setBreakpoints();
                send("configurationDone", new JsonObject());
            }
            case "stopped" -> paused();
            case "output" -> {
                if (body.has("output")) {
                    process.printOutput(body.get("output").getAsString());
                }
            }
            case "exited", "terminated" -> {
                process.printOutput("\n[BASICODE session finished]\n");
                process.sessionTerminated();
            }
            default -> {
                // ignored capabilities the adapter may add later
            }
        }
    }

    private void setBreakpoints() {
        JsonArray lines = new JsonArray();
        for (XLineBreakpoint<?> breakpoint : breakpointManager.getBreakpoints(BasiCode4BreakpointType.class)) {
            if (breakpoint.isEnabled() && program.equals(pathOf(breakpoint.getFileUrl()))) {
                // Rider reports zero-based lines; the adapter expects editor lines.
                lines.add(breakpoint.getLine() + 1);
            }
        }

        JsonArray breakpoints = new JsonArray();
        for (var line : lines) {
            JsonObject breakpoint = new JsonObject();
            breakpoint.addProperty("line", line.getAsInt());
            breakpoints.add(breakpoint);
        }

        JsonObject source = new JsonObject();
        source.addProperty("path", program);
        JsonObject arguments = new JsonObject();
        arguments.add("breakpoints", breakpoints);
        arguments.add("source", source);
        send("setBreakpoints", arguments);
    }

    private static String pathOf(String url) {
        VirtualFile found = com.intellij.openapi.vfs.VirtualFileManager.getInstance().findFileByUrl(url);
        return found == null ? url : found.getPath();
    }

    private void paused() {
        request("stackTrace", threadArguments(), stackResponse -> {
            JsonObject body = stackResponse.has("body") ? stackResponse.getAsJsonObject("body") : new JsonObject();
            JsonArray frames = body.has("stackFrames") ? body.getAsJsonArray("stackFrames") : new JsonArray();
            if (frames.isEmpty()) {
                publish(frames, List.of());
                return;
            }

            int frameId = frames.get(0).getAsJsonObject().get("id").getAsInt();
            JsonObject scopeArguments = new JsonObject();
            scopeArguments.addProperty("frameId", frameId);
            request("scopes", scopeArguments, scopesResponse -> {
                JsonObject scopeBody = scopesResponse.has("body")
                        ? scopesResponse.getAsJsonObject("body")
                        : new JsonObject();
                JsonArray scopes = scopeBody.has("scopes") ? scopeBody.getAsJsonArray("scopes") : new JsonArray();
                if (scopes.isEmpty()) {
                    publish(frames, List.of());
                    return;
                }

                int reference = scopes.get(0).getAsJsonObject().get("variablesReference").getAsInt();
                JsonObject variableArguments = new JsonObject();
                variableArguments.addProperty("variablesReference", reference);
                request("variables", variableArguments, variablesResponse -> {
                    JsonObject variableBody = variablesResponse.has("body")
                            ? variablesResponse.getAsJsonObject("body")
                            : new JsonObject();
                    JsonArray variables = variableBody.has("variables")
                            ? variableBody.getAsJsonArray("variables")
                            : new JsonArray();
                    List<XNamedValue> values = new ArrayList<>();
                    for (var element : variables) {
                        JsonObject variable = element.getAsJsonObject();
                        String name = variable.has("name") ? variable.get("name").getAsString() : "?";
                        String value = variable.has("value") ? variable.get("value").getAsString() : "";
                        values.add(new NamedValue(name, value));
                    }

                    publish(frames, values);
                });
            });
        });
    }

    private void publish(JsonArray frames, List<XNamedValue> values) {
        List<XStackFrame> stackFrames = new ArrayList<>();
        for (int index = 0; index < frames.size(); index++) {
            JsonObject frame = frames.get(index).getAsJsonObject();
            int basicLine = frame.has("line") ? frame.get("line").getAsInt() : 0;
            stackFrames.add(new BasiCode4StackFrame(
                    file,
                    physicalLine(basicLine),
                    "Line " + basicLine,
                    index == 0 ? values : List.of()));
        }

        ApplicationManager.getApplication().invokeLater(() ->
                session.positionReached(new BasiCode4SuspendContext(stackFrames)));
    }

    /** Maps a BASIC line number to the physical editor line that starts it. */
    private int physicalLine(int basicLine) {
        if (basicLine <= 0) {
            return 0;
        }

        String text;
        try {
            text = VfsUtilCore.loadText(file);
        } catch (IOException exception) {
            return 0;
        }

        String[] lines = text.split("\n", -1);
        for (int index = 0; index < lines.length; index++) {
            String line = lines[index].trim();
            int space = line.indexOf(' ');
            String head = space < 0 ? line : line.substring(0, space);
            try {
                if (Integer.parseInt(head) == basicLine) {
                    return index + 1;
                }
            } catch (NumberFormatException ignored) {
                // not a numbered line
            }
        }

        return 0;
    }

    private static final class NamedValue extends XNamedValue {
        private final String value;

        NamedValue(String name, String value) {
            super(name);
            this.value = value;
        }

        @Override
        public void computePresentation(@NotNull XValueNode node, @NotNull XValuePlace place) {
            node.setPresentation(null, "BASICODE", value, false);
        }
    }
}

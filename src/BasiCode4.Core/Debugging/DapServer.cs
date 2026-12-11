using System.Text;
using System.Text.Json.Nodes;

namespace BasiCode4.Core.Debugging;

/// <summary>
/// A small, dependency-free Debug Adapter Protocol server. Editors launch it on stdin/stdout with the
/// "debug" command; F5 then starts the program, stops on entry or at breakpoints, and supports stepping.
/// </summary>
public sealed class DapServer
{
    private readonly Stream _input;
    private readonly Stream _output;
    private readonly TextWriter _log;
    private readonly string? _defaultProgram;
    private readonly object _writeLock = new();
    private int _sequence;
    private DebugSession? _session;
    private bool _terminated;

    public DapServer(Stream input, Stream output, TextWriter log, string? defaultProgram = null)
    {
        _input = input;
        _output = output;
        _log = log;
        _defaultProgram = defaultProgram;
    }

    public void Run()
    {
        while (!_terminated && TryReadMessage(out var message))
        {
            ProcessMessage(message);
        }

        _session?.Stop();
    }

    internal void SendEvent(string name, JsonObject? body = null)
    {
        var message = new JsonObject
        {
            ["type"] = "event",
            ["event"] = name,
        };
        if (body is not null)
        {
            message["body"] = body;
        }

        Send(message);
    }

    internal void SendOutput(string text, string category = "stdout") =>
        SendEvent("output", new JsonObject
        {
            ["category"] = category,
            ["output"] = text,
        });

    internal void SendStopped(string reason) =>
        SendEvent("stopped", new JsonObject
        {
            ["reason"] = reason,
            ["threadId"] = 1,
            ["allThreadsStopped"] = true,
        });

    internal void SendThread(string reason) =>
        SendEvent("thread", new JsonObject
        {
            ["reason"] = reason,
            ["threadId"] = 1,
        });

    internal void SendExited(int exitCode) =>
        SendEvent("exited", new JsonObject { ["exitCode"] = exitCode });

    internal void SendTerminated() => SendEvent("terminated");

    private void ProcessMessage(JsonObject message)
    {
        var requestSeq = GetInt(message, "seq");
        var command = GetString(message, "command");
        var arguments = message["arguments"] as JsonObject ?? [];
        Action? afterResponse = null;

        try
        {
            var body = Handle(command, arguments, ref afterResponse);
            SendResponse(requestSeq, command, true, body);
        }
        catch (DapException exception)
        {
            SendResponse(requestSeq, command, false, null, exception.Message);
        }
        catch (Exception exception)
        {
            _log.WriteLine(exception);
            SendResponse(requestSeq, command, false, null, "Internal debugger error: " + exception.Message);
        }

        afterResponse?.Invoke();
    }

    private JsonObject? Handle(string command, JsonObject arguments, ref Action? afterResponse)
    {
        switch (command)
        {
            case "initialize":
                return new JsonObject
                {
                    ["supportsConfigurationDoneRequest"] = true,
                    ["supportsEvaluateForHovers"] = true,
                    ["supportsTerminateRequest"] = true,
                    ["supportsRestartRequest"] = false,
                    ["supportsStepBack"] = false,
                    ["exceptionBreakpointFilters"] = new JsonArray(),
                };

            case "launch":
                Launch(arguments);
                SendEvent("initialized", new JsonObject());
                return null;

            case "configurationDone":
                afterResponse = () => _session?.Start();
                return null;

            case "setBreakpoints":
                return SetBreakpoints(arguments);

            case "setExceptionBreakpoints":
                return new JsonObject { ["breakpoints"] = new JsonArray() };

            case "setFunctionBreakpoints":
                return new JsonObject { ["breakpoints"] = new JsonArray() };

            case "threads":
                return new JsonObject
                {
                    ["threads"] = new JsonArray(new JsonObject { ["id"] = 1, ["name"] = "BASICODE" }),
                };

            case "stackTrace":
                return RequireSession().GetStackTrace(
                    GetInt(arguments, "startFrame"),
                    arguments["levels"] is null ? 0 : GetInt(arguments, "levels"));

            case "scopes":
                return new JsonObject
                {
                    ["scopes"] = new JsonArray(
                        new JsonObject
                        {
                            ["name"] = "Variables",
                            ["variablesReference"] = 1,
                            ["expensive"] = false,
                        },
                        new JsonObject
                        {
                            ["name"] = "Arrays",
                            ["variablesReference"] = 2,
                            ["expensive"] = false,
                        }),
                };

            case "variables":
                return new JsonObject
                {
                    ["variables"] = RequireSession().GetVariables(GetInt(arguments, "variablesReference")),
                };

            case "continue":
                RequireSession().Resume(StepMode.Continue);
                return new JsonObject { ["allThreadsContinued"] = true };

            case "next":
                RequireSession().Resume(StepMode.Over);
                return null;

            case "stepIn":
                RequireSession().Resume(StepMode.Into);
                return null;

            case "stepOut":
                RequireSession().Resume(StepMode.Out);
                return null;

            case "pause":
                RequireSession().RequestPause();
                return null;

            case "evaluate":
                return Evaluate(arguments);

            case "loadedSources":
                return new JsonObject { ["sources"] = new JsonArray() };

            case "disconnect":
            case "terminate":
                _session?.Stop();
                _terminated = true;
                return null;

            default:
                throw new DapException($"Unsupported request '{command}'");
        }
    }

    private void Launch(JsonObject arguments)
    {
        var program = GetString(arguments, "program");
        if (string.IsNullOrWhiteSpace(program))
        {
            program = _defaultProgram;
        }

        if (string.IsNullOrWhiteSpace(program))
        {
            throw new DapException("No BASICODE program was specified");
        }

        var path = Path.GetFullPath(program);
        var result = BasicSource.LoadFile(path);
        if (result.Program is null || result.Diagnostics.Any(d => d.Severity == DiagnosticSeverity.Error))
        {
            var errors = result.Diagnostics
                .Where(d => d.Severity == DiagnosticSeverity.Error)
                .Select(d => d.ToString());
            throw new DapException("The program cannot be started because it has errors:\n" + string.Join("\n", errors));
        }

        var stopOnEntry = arguments["stopOnEntry"] is null || arguments["stopOnEntry"]!.GetValue<bool>();
        var maxSteps = arguments["maxSteps"] is null ? 10_000_000 : arguments["maxSteps"]!.GetValue<int>();
        var input = new List<string>();
        if (arguments["input"] is JsonArray script)
        {
            input.AddRange(script.Select(node => node?.GetValue<string>() ?? string.Empty));
        }

        _session = new DebugSession(this, result.Program, path, stopOnEntry, maxSteps, input);
    }

    private JsonObject SetBreakpoints(JsonObject arguments)
    {
        var verified = new JsonArray();
        var lines = new List<int>();
        if (arguments["breakpoints"] is JsonArray breakpoints)
        {
            foreach (var breakpoint in breakpoints)
            {
                if (breakpoint?["line"] is JsonNode lineNode)
                {
                    lines.Add(lineNode.GetValue<int>());
                }
            }
        }

        foreach (var line in lines)
        {
            verified.Add(new JsonObject { ["verified"] = true, ["line"] = line });
        }

        RequireSession().SetBreakpoints(lines);
        return new JsonObject { ["breakpoints"] = verified };
    }

    private JsonObject Evaluate(JsonObject arguments)
    {
        var expression = GetString(arguments, "expression");
        return RequireSession().Evaluate(expression);
    }

    private DebugSession RequireSession() =>
        _session ?? throw new DapException("The debugger has not been launched yet");

    private void SendResponse(int requestSeq, string command, bool success, JsonObject? body, string? message = null)
    {
        var response = new JsonObject
        {
            ["type"] = "response",
            ["request_seq"] = requestSeq,
            ["success"] = success,
            ["command"] = command,
        };
        if (message is not null)
        {
            response["message"] = message;
        }

        if (body is not null)
        {
            response["body"] = body;
        }

        Send(response);
    }

    private void Send(JsonObject message)
    {
        message["seq"] = ++_sequence;
        var payload = Encoding.UTF8.GetBytes(message.ToJsonString());
        var header = Encoding.ASCII.GetBytes($"Content-Length: {payload.Length}\r\n\r\n");
        lock (_writeLock)
        {
            _output.Write(header, 0, header.Length);
            _output.Write(payload, 0, payload.Length);
            _output.Flush();
        }
    }

    private bool TryReadMessage(out JsonObject message)
    {
        message = null!;
        int? contentLength = null;
        while (true)
        {
            var line = ReadHeaderLine();
            if (line is null)
            {
                return false;
            }

            if (line.Length == 0)
            {
                break;
            }

            if (line.StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase) &&
                int.TryParse(line["Content-Length:".Length..].Trim(), out var length))
            {
                contentLength = length;
            }
        }

        if (contentLength is null or <= 0)
        {
            return false;
        }

        var buffer = new byte[contentLength.Value];
        if (!ReadExact(buffer, buffer.Length))
        {
            return false;
        }

        var text = Encoding.UTF8.GetString(buffer);
        message = JsonNode.Parse(text) as JsonObject ?? throw new DapException("Malformed DAP message");
        return true;
    }

    private string? ReadHeaderLine()
    {
        var builder = new StringBuilder();
        while (true)
        {
            var value = _input.ReadByte();
            if (value < 0)
            {
                return builder.Length == 0 ? null : builder.ToString();
            }

            if (value == '\n')
            {
                if (builder.Length > 0 && builder[^1] == '\r')
                {
                    builder.Length--;
                }

                return builder.ToString();
            }

            builder.Append((char)value);
        }
    }

    private bool ReadExact(byte[] buffer, int count)
    {
        var offset = 0;
        while (offset < count)
        {
            var read = _input.Read(buffer, offset, count - offset);
            if (read <= 0)
            {
                return false;
            }

            offset += read;
        }

        return true;
    }

    private static int GetInt(JsonObject message, string name) =>
        message[name]?.GetValue<int>() ?? 0;

    private static string GetString(JsonObject message, string name) =>
        message[name]?.GetValue<string>() ?? string.Empty;

    private sealed class DapException(string message) : Exception(message);
}

internal enum StepMode
{
    Continue,
    Over,
    Into,
    Out,
}

internal sealed class DebugSession
{
    private readonly DapServer _server;
    private readonly BasicProgram _program;
    private readonly string _path;
    private readonly Interpreter _interpreter;
    private readonly bool _stopOnEntry;
    private readonly HashSet<int> _breakpoints = [];
    private readonly Dictionary<int, BasicArray> _arrayHandles = [];
    private readonly Dictionary<int, int> _physicalToBasic = [];
    private readonly Dictionary<int, int> _basicToPhysical = [];
    private readonly object _lock = new();
    private readonly Thread _thread;
    private readonly ManualResetEventSlim _configurationDone = new(false);
    private bool _paused;
    private bool _disposed;
    private bool _pauseRequested;
    private bool _entryPending = true;
    private StepMode _stepMode = StepMode.Continue;
    private int _stepDepth;
    private int _nextHandle = 100;

    public DebugSession(
        DapServer server,
        BasicProgram program,
        string path,
        bool stopOnEntry,
        int maxSteps,
        IEnumerable<string> input)
    {
        _server = server;
        _program = program;
        _path = path;
        _stopOnEntry = stopOnEntry;
        for (var i = 0; i < program.Lines.Count; i++)
        {
            _physicalToBasic[i + 1] = program.Lines[i].Number;
            _basicToPhysical[program.Lines[i].Number] = i + 1;
        }

        var terminal = new EventTerminal(text => _server.SendOutput(text), input);
        _interpreter = new Interpreter(
            program,
            terminal,
            new InterpreterOptions { MaxSteps = maxSteps },
            new Hook(this));
        _thread = new Thread(Run) { IsBackground = true, Name = "BASICODE debugger" };
        _thread.Start();
    }

    public void Start() => _configurationDone.Set();

    public void SetBreakpoints(IEnumerable<int> physicalLines)
    {
        lock (_lock)
        {
            _breakpoints.Clear();
            foreach (var physical in physicalLines)
            {
                if (_physicalToBasic.TryGetValue(physical, out var basic))
                {
                    _breakpoints.Add(basic);
                }
            }
        }
    }

    public void Resume(StepMode mode)
    {
        lock (_lock)
        {
            if (!_paused || _disposed)
            {
                return;
            }

            _stepMode = mode;
            _stepDepth = _interpreter.CallDepth;
            _paused = false;
            Monitor.PulseAll(_lock);
        }
    }

    public void RequestPause()
    {
        lock (_lock)
        {
            if (!_paused && !_disposed)
            {
                _pauseRequested = true;
            }
        }
    }

    public void Stop()
    {
        lock (_lock)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _paused = false;
            _configurationDone.Set();
            Monitor.PulseAll(_lock);
        }

        _thread.Join(TimeSpan.FromSeconds(2));
    }

    public JsonObject Evaluate(string expression)
    {
        lock (_lock)
        {
            if (!_paused)
            {
                throw new InvalidOperationException("Evaluation is only available while execution is paused");
            }

            var value = _interpreter.EvaluateExpression(expression);
            return new JsonObject
            {
                ["result"] = value.ToString(),
                ["type"] = value.IsText ? "string" : "number",
                ["variablesReference"] = 0,
            };
        }
    }

    private JsonObject SourceDescription() => new()
    {
        ["name"] = Path.GetFileName(_path),
        ["path"] = _path,
    };

    public JsonObject GetStackTrace(int startFrame, int levels)
    {
        lock (_lock)
        {
            var frames = new JsonArray();
            if (!_paused || _disposed)
            {
                return new JsonObject { ["stackFrames"] = frames, ["totalFrames"] = 0 };
            }

            var line = PhysicalLine(_interpreter.CurrentLine);
            frames.Add(new JsonObject
            {
                ["id"] = 0,
                ["name"] = $"Line {_interpreter.CurrentLine}",
                ["line"] = line,
                ["column"] = 1,
                ["source"] = SourceDescription(),
            });

            var calls = _interpreter.GetCallStack();
            var id = 1;
            for (var i = calls.Count - 1; i >= 0; i--)
            {
                var call = calls[i];
                frames.Add(new JsonObject
                {
                    ["id"] = id++,
                    ["name"] = $"GOSUB {call.TargetLine}",
                    ["line"] = PhysicalLine(call.CallerLine),
                    ["column"] = 1,
                    ["source"] = SourceDescription(),
                });
            }

            var all = frames.ToList();
            var selected = all.Skip(Math.Max(0, startFrame));
            if (levels > 0)
            {
                selected = selected.Take(levels);
            }

            var result = new JsonArray(selected.Select(node => node?.DeepClone()).ToArray());
            return new JsonObject
            {
                ["stackFrames"] = result,
                ["totalFrames"] = all.Count,
            };
        }
    }

    public JsonArray GetVariables(int reference)
    {
        lock (_lock)
        {
            var variables = new JsonArray();
            if (!_paused || _disposed)
            {
                return variables;
            }

            if (reference == 1)
            {
                foreach (var pair in _interpreter.Variables.OrderBy(p => p.Key, StringComparer.Ordinal))
                {
                    variables.Add(Variable(pair.Key, pair.Value, 0));
                }

                return variables;
            }

            if (reference == 2)
            {
                foreach (var pair in _interpreter.Arrays.OrderBy(p => p.Key, StringComparer.Ordinal))
                {
                    var array = pair.Value;
                    var handle = _nextHandle++;
                    _arrayHandles[handle] = array;
                    variables.Add(new JsonObject
                    {
                        ["name"] = pair.Key,
                        ["value"] = $"{array.Rank}D array of {(array.IsString ? "strings" : "numbers")} ({array.TotalLength} elements)",
                        ["type"] = "array",
                        ["variablesReference"] = handle,
                    });
                }

                return variables;
            }

            if (_arrayHandles.TryGetValue(reference, out var target))
            {
                var name = _interpreter.Arrays.FirstOrDefault(p => ReferenceEquals(p.Value, target)).Key ?? "?";
                var count = Math.Min(target.TotalLength, 500);
                for (var i = 0; i < count; i++)
                {
                    var value = target.GetByOffset(i);
                    variables.Add(Variable($"{name}({target.GetIndexText(i)})", value, 0));
                }
            }

            return variables;
        }
    }

    private static JsonObject Variable(string name, Value value, int reference) => new()
    {
        ["name"] = name,
        ["value"] = value.IsText ? $"\"{value.Text}\"" : NumberText.Format(value.Number),
        ["type"] = value.IsText ? "string" : "number",
        ["variablesReference"] = reference,
    };

    private int PhysicalLine(int basicLine) => _basicToPhysical.TryGetValue(basicLine, out var line) ? line : 1;

    private void Run()
    {
        _configurationDone.Wait();
        lock (_lock)
        {
            if (_disposed)
            {
                return;
            }
        }

        _server.SendThread("started");
        var exitCode = 0;
        try
        {
            _interpreter.Run();
        }
        catch (DebugAbortException)
        {
            return;
        }
        catch (BasicRuntimeException exception)
        {
            _server.SendOutput(exception.Message + "\n", "stderr");
            exitCode = 1;
        }
        catch (Exception exception)
        {
            _server.SendOutput("Runtime error: " + exception.Message + "\n", "stderr");
            exitCode = 1;
        }

        _server.SendExited(exitCode);
        _server.SendTerminated();
    }

    private void BeforeStatement(Interpreter interpreter, int line, int statementIndex)
    {
        string? reason = null;
        lock (_lock)
        {
            if (_disposed)
            {
                throw new DebugAbortException();
            }

            if (_entryPending)
            {
                _entryPending = false;
                if (_stopOnEntry)
                {
                    reason = "entry";
                }
            }

            if (reason is null && _pauseRequested)
            {
                _pauseRequested = false;
                reason = "pause";
            }

            if (reason is null && _breakpoints.Contains(line))
            {
                reason = "breakpoint";
            }

            if (reason is null && ShouldStep(interpreter.CallDepth))
            {
                reason = "step";
            }

            if (reason is null)
            {
                return;
            }

            _paused = true;
            _arrayHandles.Clear();
            _nextHandle = 100;
            _server.SendStopped(reason);
            while (_paused && !_disposed)
            {
                Monitor.Wait(_lock);
            }

            if (_disposed)
            {
                throw new DebugAbortException();
            }
        }
    }

    private bool ShouldStep(int depth)
    {
        var stop = _stepMode switch
        {
            StepMode.Into => true,
            StepMode.Over => depth <= _stepDepth,
            StepMode.Out => depth < _stepDepth,
            _ => false,
        };

        if (stop)
        {
            _stepMode = StepMode.Continue;
        }

        return stop;
    }

    private sealed class Hook(DebugSession session) : IExecutionHook
    {
        public void BeforeStatement(Interpreter interpreter, int lineNumber, int statementIndex) =>
            session.BeforeStatement(interpreter, lineNumber, statementIndex);
    }

    private sealed class EventTerminal : ITerminal
    {
        private readonly Action<string> _output;
        private readonly Queue<string> _lines;
        private readonly Queue<string> _keys = new();
        private int _row;
        private int _column;

        public EventTerminal(Action<string> output, IEnumerable<string> lines)
        {
            _output = output;
            _lines = new Queue<string>(lines);
        }

        public void Write(string text)
        {
            _output(text);
            foreach (var character in text)
            {
                if (character == '\n')
                {
                    _row++;
                    _column = 0;
                }
                else if (character == '\r')
                {
                    _column = 0;
                }
                else
                {
                    _column++;
                }
            }
        }

        public string? ReadLine() => _lines.Count > 0 ? _lines.Dequeue() : null;

        public string ReadKey() => _keys.Count > 0 ? _keys.Dequeue() : string.Empty;

        public string ReadKeyBlocking() => ReadKey();

        public string ReadKeyTimeout(double seconds) => ReadKey();

        public void ClearScreen()
        {
            _row = 0;
            _column = 0;
        }

        public void SetCursor(int row, int column)
        {
            _row = row;
            _column = column;
        }

        public (int Row, int Column) GetCursor() => (_row, _column);

        public void Beep()
        {
        }

        public void Tone(int pitch, int durationTenths, int volume)
        {
        }

        public void WritePrinter(string text) => _output(text);
    }
}

using System.Collections.Concurrent;
using System.Text;
using System.Text.Json.Nodes;
using BasiCode4.Core.Debugging;

namespace BasiCode4.Tests;

public class DapTests
{
    private const string SimpleProgram =
        "1000 A=1000: GOTO 20: REM T\n" +
        "1010 A=1\n" +
        "1020 B=2\n" +
        "1030 PRINT A; B\n" +
        "1040 GOTO 950";

    private const string SubroutineProgram =
        "1000 A=1000: GOTO 20: REM T\n" +
        "1010 GOSUB 1040\n" +
        "1020 PRINT \"DONE\"\n" +
        "1030 GOTO 950\n" +
        "1040 A=1\n" +
        "1050 B=2\n" +
        "1060 RETURN";

    private const string ArrayProgram =
        "1000 A=1000: GOTO 20: REM T\n" +
        "1010 DIM A(2)\n" +
        "1020 A(0)=5\n" +
        "1030 A(1)=6\n" +
        "1040 PRINT \"X\"\n" +
        "1050 GOTO 950";

    [Fact]
    public void StopsOnEntryAndRunsToCompletion()
    {
        var path = TestSupport.TempFile(SimpleProgram);
        try
        {
            using var harness = new DapHarness();
            harness.Initialize(path);
            harness.ConfigurationDone();

            var stopped = harness.Event("stopped");
            Assert.Equal("entry", stopped["body"]!["reason"]!.GetValue<string>());

            var stack = harness.Command("stackTrace");
            var frames = stack["body"]!["stackFrames"]!.AsArray();
            Assert.Equal(1, frames[0]!["line"]!.GetValue<int>());

            var scopes = harness.Command("scopes");
            Assert.Equal(2, scopes["body"]!["scopes"]!.AsArray().Count);

            var evaluate = harness.Command("evaluate", new JsonObject { ["expression"] = "1 + 2" });
            Assert.Equal("3", evaluate["body"]!["result"]!.GetValue<string>());

            harness.Command("continue");
            var output = harness.Event("output");
            Assert.Equal("12\n", output["body"]!["output"]!.GetValue<string>());
            harness.Event("terminated");
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void StopsAtBreakpointsAndStepsOver()
    {
        var path = TestSupport.TempFile(SimpleProgram);
        try
        {
            using var harness = new DapHarness();
            harness.Initialize(path, stopOnEntry: false);
            harness.SetBreakpoints(4);
            harness.ConfigurationDone();

            var stopped = harness.Event("stopped");
            Assert.Equal("breakpoint", stopped["body"]!["reason"]!.GetValue<string>());

            var variables = harness.Command("variables", new JsonObject { ["variablesReference"] = 1 });
            var names = variables["body"]!["variables"]!.AsArray()
                .Select(v => v!["name"]!.GetValue<string>())
                .ToArray();
            Assert.Contains("A", names);
            Assert.Contains("B", names);

            var evaluate = harness.Command("evaluate", new JsonObject { ["expression"] = "A + B" });
            Assert.Equal("3", evaluate["body"]!["result"]!.GetValue<string>());

            harness.Command("next");
            var stepped = harness.Event("stopped");
            Assert.Equal("step", stepped["body"]!["reason"]!.GetValue<string>());

            harness.Command("continue");
            harness.Event("terminated");
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void SupportsTheSequenceTheRiderClientSends()
    {
        var path = TestSupport.TempFile(
            "1000 A=1000: GOTO 20: REM T\n" +
            "1010 PRINT \"HELLO, BASICODE!\"\n" +
            "1020 GOTO 950");
        try
        {
            // The Rider plugin sends: initialize, launch, then after the initialized event a
            // setBreakpoints with physical editor lines (2 = the line starting 1010), then
            // configurationDone, then a stackTrace/scopes/variables triple when it stops.
            using var harness = new DapHarness();
            harness.Initialize(path);
            harness.SetBreakpoints(2);
            harness.ConfigurationDone();

            Assert.Equal("entry", harness.Event("stopped")["body"]!["reason"]!.GetValue<string>());

            harness.Command("continue", new JsonObject { ["threadId"] = 1 });
            var stopped = harness.Event("stopped");
            Assert.Equal("breakpoint", stopped["body"]!["reason"]!.GetValue<string>());

            var stack = harness.Command("stackTrace", new JsonObject { ["threadId"] = 1 });
            var frame = stack["body"]!["stackFrames"]!.AsArray()[0]!;
            Assert.Equal("Line 1010", frame["name"]!.GetValue<string>());
            // The adapter reports the physical editor line so the IDE can highlight it.
            Assert.Equal(2, frame["line"]!.GetValue<int>());

            var scopes = harness.Command("scopes", new JsonObject { ["frameId"] = frame["id"]!.GetValue<int>() });
            var variablesScope = scopes["body"]!["scopes"]!.AsArray()[0]!;
            Assert.Equal("Variables", variablesScope["name"]!.GetValue<string>());

            var variables = harness.Command("variables", new JsonObject
            {
                ["variablesReference"] = variablesScope["variablesReference"]!.GetValue<int>(),
            });
            var names = variables["body"]!["variables"]!.AsArray()
                .Select(v => v!["name"]!.GetValue<string>())
                .ToArray();
            Assert.Contains("A", names);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void ProvidesArrayVariables()
    {
        var path = TestSupport.TempFile(ArrayProgram);
        try
        {
            using var harness = new DapHarness();
            harness.Initialize(path, stopOnEntry: false);
            harness.SetBreakpoints(5);
            harness.ConfigurationDone();
            harness.Event("stopped");

            var arrays = harness.Command("variables", new JsonObject { ["variablesReference"] = 2 });
            var array = arrays["body"]!["variables"]!.AsArray()[0]!;
            Assert.Equal("A", array["name"]!.GetValue<string>());
            var reference = array["variablesReference"]!.GetValue<int>();
            Assert.True(reference >= 100);

            var elements = harness.Command("variables", new JsonObject { ["variablesReference"] = reference });
            var values = elements["body"]!["variables"]!.AsArray()
                .Select(v => v!["value"]!.GetValue<string>())
                .ToArray();
            Assert.Equal(new[] { "5", "6", "0" }, values);

            harness.Command("terminate");
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void StepsInAndOutOfSubroutines()
    {
        var path = TestSupport.TempFile(SubroutineProgram);
        try
        {
            using var harness = new DapHarness();
            harness.Initialize(path, stopOnEntry: false);
            harness.SetBreakpoints(2);
            harness.ConfigurationDone();
            harness.Event("stopped");

            harness.Command("stepIn");
            var inside = harness.Event("stopped");
            Assert.Equal("step", inside["body"]!["reason"]!.GetValue<string>());

            var stack = harness.Command("stackTrace");
            var frames = stack["body"]!["stackFrames"]!.AsArray();
            Assert.Equal(2, frames.Count);
            Assert.Equal(5, frames[0]!["line"]!.GetValue<int>());
            Assert.Equal(2, frames[1]!["line"]!.GetValue<int>());

            harness.Command("stepOut");
            var outside = harness.Event("stopped");
            Assert.Equal("step", outside["body"]!["reason"]!.GetValue<string>());
            var outsideStack = harness.Command("stackTrace");
            Assert.Single(outsideStack["body"]!["stackFrames"]!.AsArray());

            harness.Command("continue");
            harness.Event("terminated");
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void PauseInterruptsARunningProgram()
    {
        var path = TestSupport.TempFile(
            "1000 A=1000: GOTO 20: REM T\n" +
            "1010 GOTO 1010");
        try
        {
            using var harness = new DapHarness();
            harness.Command("initialize");
            harness.Command("launch", new JsonObject
            {
                ["program"] = path,
                ["stopOnEntry"] = false,
                ["maxSteps"] = 1_000_000_000,
            });
            harness.Event("initialized");
            harness.ConfigurationDone();
            harness.Command("pause");

            var stopped = harness.Event("stopped");
            Assert.Equal("pause", stopped["body"]!["reason"]!.GetValue<string>());
            harness.Command("terminate");
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void UsesTheDefaultProgramAndTerminates()
    {
        var path = TestSupport.TempFile(SimpleProgram);
        try
        {
            using var harness = new DapHarness(path);
            var initialize = harness.Command("initialize");
            Assert.True(initialize["success"]!.GetValue<bool>());
            var launch = harness.Command("launch", new JsonObject());
            Assert.True(launch["success"]!.GetValue<bool>());
            harness.Event("initialized");
            harness.ConfigurationDone();
            harness.Event("stopped");
            var terminate = harness.Command("terminate");
            Assert.True(terminate["success"]!.GetValue<bool>());
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void RejectsInvalidProgramsAndUnknownRequests()
    {
        var path = TestSupport.TempFile(
            "1000 A=1000: GOTO 20: REM T\n" +
            "1010 GOTO 2000\n" +
            "1020 GOTO 950");
        try
        {
            using var harness = new DapHarness();
            harness.Command("initialize");
            var launch = harness.Command("launch", new JsonObject { ["program"] = path });
            Assert.False(launch["success"]!.GetValue<bool>());
            Assert.Contains("BC3020", launch["message"]!.GetValue<string>());

            var unknown = harness.Command("bogus");
            Assert.False(unknown["success"]!.GetValue<bool>());
            Assert.Contains("Unsupported", unknown["message"]!.GetValue<string>());

            var evaluate = harness.Command("evaluate", new JsonObject { ["expression"] = "1" });
            Assert.False(evaluate["success"]!.GetValue<bool>());
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void HandlesStandardRequestsAndNotPausedQueries()
    {
        var path = TestSupport.TempFile(SimpleProgram);
        try
        {
            using var harness = new DapHarness();
            harness.Command("initialize");
            harness.Command("setExceptionBreakpoints");
            harness.Command("setFunctionBreakpoints");
            var threads = harness.Command("threads");
            Assert.Single(threads["body"]!["threads"]!.AsArray());
            harness.Command("loadedSources");

            harness.Command("launch", new JsonObject { ["program"] = path });
            harness.Event("initialized");
            harness.SetBreakpoints(9999);

            var stack = harness.Command("stackTrace");
            Assert.Empty(stack["body"]!["stackFrames"]!.AsArray());
            var variables = harness.Command("variables", new JsonObject { ["variablesReference"] = 1 });
            Assert.Empty(variables["body"]!["variables"]!.AsArray());
            harness.Command("continue");

            var evaluate = harness.Command("evaluate", new JsonObject { ["expression"] = "1" });
            Assert.False(evaluate["success"]!.GetValue<bool>());
            Assert.Contains("paused", evaluate["message"]!.GetValue<string>());

            var internalError = harness.Command(
                "variables",
                new JsonObject { ["variablesReference"] = "not-a-number" },
                allowFailure: true);
            Assert.False(internalError["success"]!.GetValue<bool>());
            Assert.Contains("Internal debugger error", internalError["message"]!.GetValue<string>());

            harness.Command("terminate");
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void ReportsRuntimeErrorsDuringDebugging()
    {
        var path = TestSupport.TempFile(
            "1000 A=1000: GOTO 20: REM T\n" +
            "1010 PRINT 1 / 0\n" +
            "1020 GOTO 950");
        try
        {
            using var harness = new DapHarness();
            harness.Command("initialize");
            harness.Command("launch", new JsonObject { ["program"] = path, ["stopOnEntry"] = false });
            harness.Event("initialized");
            harness.ConfigurationDone();
            var output = harness.CollectOutputUntil("terminated");
            Assert.Contains("Division by zero", output);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void UsesInputScriptsAndTheDebugTerminal()
    {
        var path = TestSupport.TempFile(
            "1000 A=1000: GOTO 20: REM T\n" +
            "1010 GOSUB 100\n" +
            "1020 HO=1: VE=2: GOSUB 110\n" +
            "1030 GOSUB 120\n" +
            "1040 SR$=CHR$(13): GOSUB 650\n" +
            "1050 GOSUB 200\n" +
            "1060 GOSUB 210\n" +
            "1070 SD=1: GOSUB 450\n" +
            "1080 GOSUB 250\n" +
            "1090 SP=1: SD=2: SV=3: GOSUB 400\n" +
            "1100 SR$=\"P\": GOSUB 350: GOSUB 360\n" +
            "1110 SR$=\"X\": GOSUB 150\n" +
            "1120 GOSUB 620: GOSUB 630\n" +
            "1130 INPUT A$\n" +
            "1140 PRINT A$\n" +
            "1150 GOTO 950");
        try
        {
            using var harness = new DapHarness();
            harness.Command("initialize");
            harness.Command("launch", new JsonObject
            {
                ["program"] = path,
                ["stopOnEntry"] = false,
                ["input"] = new JsonArray("SCRIPT"),
            });
            harness.Event("initialized");
            harness.ConfigurationDone();
            var output = harness.CollectOutputUntil("terminated");
            Assert.Contains("SCRIPT", output);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void TerminateBeforeConfigurationDoesNotStartTheProgram()
    {
        var path = TestSupport.TempFile(SimpleProgram);
        try
        {
            using var harness = new DapHarness();
            harness.Command("initialize");
            harness.Command("launch", new JsonObject { ["program"] = path });
            harness.Event("initialized");
            var terminate = harness.Command("terminate");
            Assert.True(terminate["success"]!.GetValue<bool>());
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void StackTraceSupportsPagingAndLevels()
    {
        var path = TestSupport.TempFile(SubroutineProgram);
        try
        {
            using var harness = new DapHarness();
            harness.Initialize(path, stopOnEntry: false);
            harness.SetBreakpoints(2);
            harness.ConfigurationDone();
            harness.Event("stopped");
            harness.Command("stepIn");
            harness.Event("stopped");

            var stack = harness.Command("stackTrace", new JsonObject { ["startFrame"] = 1, ["levels"] = 1 });
            var frames = stack["body"]!["stackFrames"]!.AsArray();
            Assert.Single(frames);
            Assert.Equal(2, stack["body"]!["totalFrames"]!.GetValue<int>());
            harness.Command("terminate");
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void DisconnectInterruptsARunningProgram()
    {
        var path = TestSupport.TempFile(
            "1000 A=1000: GOTO 20: REM T\n" +
            "1010 GOTO 1010");
        try
        {
            using var harness = new DapHarness();
            harness.Command("initialize");
            harness.Command("launch", new JsonObject
            {
                ["program"] = path,
                ["stopOnEntry"] = false,
                ["maxSteps"] = 1_000_000_000,
            });
            harness.Event("initialized");
            harness.ConfigurationDone();
            var disconnect = harness.Command("disconnect");
            Assert.True(disconnect["success"]!.GetValue<bool>());
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void MalformedMessagesEndTheServer()
    {
        using (var harness = new DapHarness())
        {
            harness.SendRaw("Content-Length: 0\r\n\r\n");
            harness.CompleteInput();
        }

        using (var harness = new DapHarness())
        {
            harness.SendRaw("Content-Length: 10\r\n\r\nABC");
            harness.CompleteInput();
        }

        using (var harness = new DapHarness())
        {
            harness.SendRaw("Content-Le");
            harness.CompleteInput();
        }
    }

    [Fact]
    public void LaunchWithoutAProgramFails()
    {
        using var harness = new DapHarness();
        harness.Command("initialize");
        var launch = harness.Command("launch", new JsonObject());
        Assert.False(launch["success"]!.GetValue<bool>());
        Assert.Contains("No BASICODE program", launch["message"]!.GetValue<string>());
    }

    private sealed class DapHarness : IDisposable
    {
        private readonly QueueStream _input = new();
        private readonly QueueStream _output = new();
        private readonly Thread _thread;
        private readonly List<JsonObject> _pending = [];
        private int _sequence;

        public DapHarness(string? defaultProgram = null)
        {
            var server = new DapServer(_input, _output, TextWriter.Null, defaultProgram);
            _thread = new Thread(server.Run) { IsBackground = true };
            _thread.Start();
        }

        public void Initialize(string program, bool stopOnEntry = true)
        {
            Command("initialize");
            var launch = Command("launch", new JsonObject
            {
                ["program"] = program,
                ["stopOnEntry"] = stopOnEntry,
            });
            Assert.True(launch["success"]!.GetValue<bool>(), launch["message"]?.GetValue<string>());
            Event("initialized");
        }

        public void ConfigurationDone() => Command("configurationDone");

        public void SetBreakpoints(params int[] lines)
        {
            var array = new JsonArray(lines.Select(line => (JsonNode)new JsonObject { ["line"] = line }).ToArray());
            var response = Command("setBreakpoints", new JsonObject
            {
                ["source"] = new JsonObject { ["path"] = "test.bas" },
                ["breakpoints"] = array,
            });
            Assert.True(response["success"]!.GetValue<bool>());
        }

        public JsonObject Command(string command, JsonObject? arguments = null, bool allowFailure = false)
        {
            var seq = Send(command, arguments);
            var response = WaitFor(message =>
                message["type"]?.GetValue<string>() == "response" &&
                message["request_seq"]?.GetValue<int>() == seq);
            if (!allowFailure &&
                response["success"]?.GetValue<bool>() == false &&
                command is not ("launch" or "evaluate" or "bogus"))
            {
                Assert.Fail(response["message"]?.GetValue<string>() ?? "DAP command failed");
            }

            return response;
        }

        public string CollectOutputUntil(string eventName)
        {
            var output = new StringBuilder();
            while (true)
            {
                var message = WaitFor(_ => true);
                if (message["type"]?.GetValue<string>() == "event" &&
                    message["event"]?.GetValue<string>() == "output")
                {
                    output.Append(message["body"]!["output"]!.GetValue<string>());
                }

                if (message["type"]?.GetValue<string>() == "event" &&
                    message["event"]?.GetValue<string>() == eventName)
                {
                    return output.ToString();
                }
            }
        }

        public void SendRaw(string text)
        {
            var bytes = Encoding.ASCII.GetBytes(text);
            _input.Write(bytes, 0, bytes.Length);
        }

        public void CompleteInput() => _input.Complete();

        public JsonObject Event(string name) =>
            WaitFor(message => message["type"]?.GetValue<string>() == "event" &&
                               message["event"]?.GetValue<string>() == name);

        private int Send(string command, JsonObject? arguments)
        {
            var seq = ++_sequence;
            var message = new JsonObject
            {
                ["seq"] = seq,
                ["type"] = "request",
                ["command"] = command,
            };
            if (arguments is not null)
            {
                message["arguments"] = arguments;
            }

            var payload = Encoding.UTF8.GetBytes(message.ToJsonString());
            var header = Encoding.ASCII.GetBytes($"Content-Length: {payload.Length}\r\n\r\n");
            _input.Write(header, 0, header.Length);
            _input.Write(payload, 0, payload.Length);
            return seq;
        }

        private JsonObject WaitFor(Func<JsonObject, bool> predicate)
        {
            for (var i = 0; i < _pending.Count; i++)
            {
                if (predicate(_pending[i]))
                {
                    var match = _pending[i];
                    _pending.RemoveAt(i);
                    return match;
                }
            }

            while (true)
            {
                var message = ReadMessage();
                if (predicate(message))
                {
                    return message;
                }

                _pending.Add(message);
            }
        }

        private JsonObject ReadMessage()
        {
            var contentLength = 0;
            var line = new StringBuilder();
            while (true)
            {
                var value = _output.ReadByte();
                if (value < 0)
                {
                    throw new EndOfStreamException("The debug adapter closed its output.");
                }

                if (value == '\n')
                {
                    var text = line.ToString().TrimEnd('\r');
                    line.Clear();
                    if (text.Length == 0)
                    {
                        break;
                    }

                    if (text.StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase))
                    {
                        contentLength = int.Parse(text["Content-Length:".Length..].Trim());
                    }

                    continue;
                }

                line.Append((char)value);
            }

            var buffer = new byte[contentLength];
            var offset = 0;
            while (offset < buffer.Length)
            {
                var read = _output.Read(buffer, offset, buffer.Length - offset);
                if (read <= 0)
                {
                    throw new EndOfStreamException("The debug adapter closed its output.");
                }

                offset += read;
            }

            return JsonNode.Parse(Encoding.UTF8.GetString(buffer))!.AsObject();
        }

        public void Dispose()
        {
            _input.Complete();
            _thread.Join(TimeSpan.FromSeconds(5));
        }
    }

    private sealed class QueueStream : Stream
    {
        private readonly BlockingCollection<byte[]> _chunks = new();
        private byte[] _current = [];
        private int _offset;

        public override bool CanRead => true;

        public override bool CanSeek => false;

        public override bool CanWrite => true;

        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            if (_offset >= _current.Length)
            {
                if (!_chunks.TryTake(out var chunk, TimeSpan.FromSeconds(10)))
                {
                    return 0;
                }

                _current = chunk;
                _offset = 0;
            }

            var length = Math.Min(count, _current.Length - _offset);
            Array.Copy(_current, _offset, buffer, offset, length);
            _offset += length;
            return length;
        }

        public override void Write(byte[] buffer, int offset, int count)
        {
            var copy = new byte[count];
            Array.Copy(buffer, offset, copy, 0, count);
            _chunks.Add(copy);
        }

        public void Complete()
        {
            try
            {
                _chunks.CompleteAdding();
            }
            catch (ObjectDisposedException)
            {
            }
        }

        public override void Flush()
        {
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();
    }
}

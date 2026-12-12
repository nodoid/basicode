using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;

namespace BasiCode4.VisualStudio
{
    /// <summary>
    /// One BASICODE debug session backed by <c>basicode debug</c>. Output, stops and failures are
    /// raised on the reader thread; the package marshals them to the UI thread.
    /// </summary>
    internal sealed class BasicodeDebugSession : IDisposable
    {
        private readonly DapClient _client;
        private readonly string _path;
        private readonly Func<IReadOnlyList<int>> _breakpoints;
        private bool _paused;
        private bool _disposed;

        public BasicodeDebugSession(string cli, string path, Func<IReadOnlyList<int>> breakpoints)
        {
            _path = path;
            _breakpoints = breakpoints;

            var startInfo = new ProcessStartInfo(cli, "debug \"" + path + "\"")
            {
                UseShellExecute = false,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
                WorkingDirectory = Path.GetDirectoryName(path) ?? Environment.CurrentDirectory,
            };

            var process = new Process { StartInfo = startInfo, EnableRaisingEvents = true };
            process.Start();
            process.ErrorDataReceived += (_, args) =>
            {
                if (!string.IsNullOrEmpty(args.Data))
                {
                    Failure?.Invoke(args.Data);
                }
            };
            process.BeginErrorReadLine();

            _client = new DapClient(process);
            _client.EventReceived += OnProtocolEvent;
            _client.RequestFailed += message => Failure?.Invoke(message);
            _client.Closed += OnClosed;

            _client.SendRequest("initialize", new Dictionary<string, object>
            {
                ["clientID"] = "basicode4-visualstudio",
                ["clientName"] = "BasiCode4 for Visual Studio",
                ["adapterID"] = "basicode",
                ["linesStartAt1"] = true,
                ["columnsStartAt1"] = true,
                ["pathFormat"] = "path",
            });

            _client.SendRequest("launch", new Dictionary<string, object>
            {
                ["program"] = path,
                ["stopOnEntry"] = false,
                ["input"] = new object[0],
                ["maxSteps"] = 10000000,
            });
        }

        public event Action<string, string> Output;

        public event Action<int, string> Stopped;

        public event Action<IReadOnlyList<string>> VariablesReady;

        public event Action<int> Exited;

        public event Action<string> Failure;

        public event Action Closed;

        public bool Paused => _paused;

        public int CurrentLine { get; private set; }

        public string FilePath => _path;

        public void Continue()
        {
            if (!_paused || _disposed)
            {
                return;
            }

            _paused = false;
            SendBreakpoints();
            _client.SendRequest("continue", new Dictionary<string, object> { ["threadId"] = 1 });
        }

        public void StepOver() => Step("next");

        public void StepInto() => Step("stepIn");

        public void StepOut() => Step("stepOut");

        public void Stop()
        {
            if (_disposed)
            {
                return;
            }

            _client.SendRequest("disconnect", null);
            Dispose();
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _client.Dispose();
        }

        private void Step(string command)
        {
            if (!_paused || _disposed)
            {
                return;
            }

            _paused = false;
            SendBreakpoints();
            _client.SendRequest(command, new Dictionary<string, object> { ["threadId"] = 1 });
        }

        private void SendBreakpoints()
        {
            var lines = _breakpoints();
            var list = new List<object>();
            foreach (var line in lines)
            {
                list.Add(new Dictionary<string, object> { ["line"] = line });
            }

            _client.SendRequest("setBreakpoints", new Dictionary<string, object>
            {
                ["source"] = new Dictionary<string, object> { ["name"] = Path.GetFileName(_path), ["path"] = _path },
                ["breakpoints"] = list.ToArray(),
            });
        }

        private void OnProtocolEvent(string name, Dictionary<string, object> body)
        {
            switch (name)
            {
                case "initialized":
                    SendBreakpoints();
                    _client.SendRequest("configurationDone", null);
                    break;

                case "output":
                    Output?.Invoke(Strings.Get(body, "category"), Strings.Get(body, "output"));
                    break;

                case "stopped":
                    _paused = true;
                    RequestStop(Strings.Get(body, "reason"));
                    break;

                case "exited":
                    Exited?.Invoke(Strings.GetInt(body, "exitCode"));
                    break;
            }
        }

        private void RequestStop(string reason)
        {
            _client.SendRequest("stackTrace", new Dictionary<string, object>
            {
                ["threadId"] = 1,
                ["startFrame"] = 0,
                ["levels"] = 0,
            },
            response =>
            {
                var body = Strings.GetObject(response, "body");
                var frames = Strings.GetArray(body, "stackFrames");
                var line = 1;
                if (frames != null && frames.Length > 0)
                {
                    line = Strings.GetInt(frames[0] as Dictionary<string, object>, "line");
                }

                CurrentLine = line;
                Stopped?.Invoke(line, reason);
                RequestVariables();
            });
        }

        private void RequestVariables()
        {
            _client.SendRequest("scopes", new Dictionary<string, object> { ["frameId"] = 0 }, response =>
            {
                var reference = 1;
                var scopes = Strings.GetArray(Strings.GetObject(response, "body"), "scopes");
                if (scopes != null)
                {
                    foreach (var scope in scopes)
                    {
                        var descriptor = scope as Dictionary<string, object>;
                        if (descriptor != null && Strings.Get(descriptor, "name") == "Variables")
                        {
                            reference = Strings.GetInt(descriptor, "variablesReference");
                            break;
                        }
                    }
                }

                _client.SendRequest("variables", new Dictionary<string, object> { ["variablesReference"] = reference }, variables =>
                {
                    var names = new List<string>();
                    var items = Strings.GetArray(Strings.GetObject(variables, "body"), "variables");
                    if (items != null)
                    {
                        foreach (var item in items)
                        {
                            var descriptor = item as Dictionary<string, object>;
                            if (descriptor != null)
                            {
                                names.Add(Strings.Get(descriptor, "name") + " = " + Strings.Get(descriptor, "value"));
                            }
                        }
                    }

                    VariablesReady?.Invoke(names);
                });
            });
        }

        private void OnClosed()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            Closed?.Invoke();
        }
    }
}

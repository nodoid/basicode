using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace BasiCode4.VisualStudio
{
    /// <summary>
    /// Minimal Debug Adapter Protocol client: frames JSON messages over a child process's stdin and
    /// stdout, matches responses to their requests and raises protocol events.
    /// </summary>
    internal sealed class DapClient : IDisposable
    {
        private readonly JavaScriptSerializer _serializer = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
        private readonly System.Diagnostics.Process _process;
        private readonly Stream _input;
        private readonly Stream _output;
        private readonly object _sync = new object();
        private readonly Dictionary<int, Action<Dictionary<string, object>>> _callbacks =
            new Dictionary<int, Action<Dictionary<string, object>>>();
        private readonly Thread _reader;
        private int _sequence;
        private bool _disposed;

        public DapClient(System.Diagnostics.Process process)
        {
            _process = process;
            _input = process.StandardInput.BaseStream;
            _output = process.StandardOutput.BaseStream;
            _reader = new Thread(ReadLoop) { IsBackground = true, Name = "BasiCode4 DAP reader" };
            _reader.Start();
        }

        public event Action<string, Dictionary<string, object>> EventReceived;

        public event Action<string> RequestFailed;

        public event Action Closed;

        public void SendRequest(string command, Dictionary<string, object> arguments, Action<Dictionary<string, object>> onResponse = null)
        {
            int sequence;
            lock (_sync)
            {
                sequence = ++_sequence;
                if (onResponse != null)
                {
                    _callbacks[sequence] = onResponse;
                }
            }

            var message = new Dictionary<string, object>
            {
                ["seq"] = sequence,
                ["type"] = "request",
                ["command"] = command,
            };
            if (arguments != null)
            {
                message["arguments"] = arguments;
            }

            Write(message);
        }

        public void Dispose()
        {
            lock (_sync)
            {
                if (_disposed)
                {
                    return;
                }

                _disposed = true;
            }

            try
            {
                _input.Dispose();
            }
            catch (Exception)
            {
                // The adapter may already have closed stdin.
            }

            try
            {
                if (!_process.HasExited)
                {
                    _process.WaitForExit(1000);
                }

                if (!_process.HasExited)
                {
                    _process.Kill();
                }
            }
            catch (Exception)
            {
                // The process is already gone.
            }

            _reader.Join(TimeSpan.FromSeconds(2));
        }

        private void Write(Dictionary<string, object> message)
        {
            string json;
            lock (_sync)
            {
                json = _serializer.Serialize(message);
            }

            var payload = Encoding.UTF8.GetBytes(json);
            var header = Encoding.ASCII.GetBytes("Content-Length: " + payload.Length + "\r\n\r\n");
            lock (_sync)
            {
                if (_disposed)
                {
                    return;
                }

                try
                {
                    _input.Write(header, 0, header.Length);
                    _input.Write(payload, 0, payload.Length);
                    _input.Flush();
                }
                catch (IOException)
                {
                    // The adapter exited; the reader thread reports closure.
                }
            }
        }

        private void ReadLoop()
        {
            try
            {
                while (true)
                {
                    var message = ReadMessage();
                    if (message == null)
                    {
                        break;
                    }

                    Dispatch(message);
                }
            }
            catch (Exception)
            {
                // A broken pipe means the adapter is gone; treat it as a normal end of session.
            }

            Closed?.Invoke();
        }

        private void Dispatch(Dictionary<string, object> message)
        {
            var type = Strings.Get(message, "type");
            if (type == "response")
            {
                var requestSequence = Strings.GetInt(message, "request_seq");
                Action<Dictionary<string, object>> callback;
                lock (_sync)
                {
                    _callbacks.TryGetValue(requestSequence, out callback);
                    _callbacks.Remove(requestSequence);
                }

                if (!Strings.GetBool(message, "success"))
                {
                    RequestFailed?.Invoke(Strings.Get(message, "command") + " failed: " + Strings.Get(message, "message"));
                    return;
                }

                callback?.Invoke(message);
                return;
            }

            if (type == "event")
            {
                EventReceived?.Invoke(Strings.Get(message, "event"), Strings.GetObject(message, "body"));
            }
        }

        private Dictionary<string, object> ReadMessage()
        {
            int? contentLength = null;
            while (true)
            {
                var line = ReadHeaderLine();
                if (line == null)
                {
                    return null;
                }

                if (line.Length == 0)
                {
                    break;
                }

                if (line.StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase))
                {
                    int length;
                    if (int.TryParse(line.Substring("Content-Length:".Length).Trim(), out length))
                    {
                        contentLength = length;
                    }
                }
            }

            if (contentLength == null || contentLength <= 0)
            {
                return null;
            }

            var buffer = new byte[contentLength.Value];
            var offset = 0;
            while (offset < buffer.Length)
            {
                var read = _output.Read(buffer, offset, buffer.Length - offset);
                if (read <= 0)
                {
                    return null;
                }

                offset += read;
            }

            var text = Encoding.UTF8.GetString(buffer);
            lock (_sync)
            {
                return _serializer.Deserialize<Dictionary<string, object>>(text);
            }
        }

        private string ReadHeaderLine()
        {
            var builder = new StringBuilder();
            while (true)
            {
                var value = _output.ReadByte();
                if (value < 0)
                {
                    return builder.Length == 0 ? null : builder.ToString();
                }

                if (value == '\n')
                {
                    if (builder.Length > 0 && builder[builder.Length - 1] == '\r')
                    {
                        builder.Length--;
                    }

                    return builder.ToString();
                }

                builder.Append((char)value);
            }
        }
    }

    /// <summary>Typed accessors for the loosely typed JSON dictionaries returned by the serializer.</summary>
    internal static class Strings
    {
        public static string Get(Dictionary<string, object> source, string name)
        {
            if (source == null)
            {
                return string.Empty;
            }

            object value;
            return source.TryGetValue(name, out value) && value != null ? Convert.ToString(value) : string.Empty;
        }

        public static int GetInt(Dictionary<string, object> source, string name)
        {
            if (source == null)
            {
                return 0;
            }

            object value;
            return source.TryGetValue(name, out value) && value != null ? Convert.ToInt32(value) : 0;
        }

        public static bool GetBool(Dictionary<string, object> source, string name)
        {
            if (source == null)
            {
                return false;
            }

            object value;
            return source.TryGetValue(name, out value) && value != null && Convert.ToBoolean(value);
        }

        public static Dictionary<string, object> GetObject(Dictionary<string, object> source, string name)
        {
            if (source == null || !source.TryGetValue(name, out var value) || value == null)
            {
                return null;
            }

            if (value is Dictionary<string, object> dictionary)
            {
                return dictionary;
            }

            var converted = new Dictionary<string, object>();
            if (value is System.Collections.IDictionary map)
            {
                foreach (System.Collections.DictionaryEntry entry in map)
                {
                    if (entry.Key is string key)
                    {
                        converted[key] = entry.Value;
                    }
                }

                return converted;
            }

            return null;
        }

        /// <summary>
        /// Reads a JSON array. JavaScriptSerializer materialises nested arrays as ArrayList rather
        /// than object[], so both shapes (and any other list) must be accepted.
        /// </summary>
        public static object[] GetArray(Dictionary<string, object> source, string name)
        {
            if (source == null || !source.TryGetValue(name, out var value) || value == null)
            {
                return null;
            }

            if (value is object[] array)
            {
                return array;
            }

            if (value is System.Collections.IEnumerable sequence && !(value is string))
            {
                var items = new List<object>();
                foreach (var item in sequence)
                {
                    items.Add(item);
                }

                return items.ToArray();
            }

            return null;
        }
    }
}

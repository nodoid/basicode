using System;
using System.Collections.Generic;
using System.ComponentModel.Design;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using EnvDTE;
using Microsoft.VisualStudio.Shell;
using Microsoft.VisualStudio.Shell.Interop;

namespace BasiCode4.VisualStudio
{
    /// <summary>
    /// BASICODE-3 language support: F5 debugging through the BasiCode4 DAP server, F9 breakpoints
    /// with a gutter glyph, stepping and an output pane.
    /// </summary>
    [PackageRegistration(UseManagedResourcesOnly = true, AllowsBackgroundLoading = true)]
    [InstalledProductRegistration("BasiCode4", "Debugs BASICODE programs with the BasiCode4 CLI.", "1.0")]
    [ProvideMenuResource("BasiCode4.ctmenu", 1)]
    [Guid(PackageGuidString)]
    public sealed class BasiCode4Package : AsyncPackage
    {
        public const string PackageGuidString = "b1e3c5d7-2a4f-4c6b-9d8e-1f2a3b4c5d6e";
        internal const string CommandSetGuidString = "c2f4d6e8-3b5a-4d7c-8e9f-2a3b4c5d6e7f";

        internal const int RunFileCommandId = 0x0100;
        internal const int ToggleBreakpointCommandId = 0x0101;
        internal const int StepOverCommandId = 0x0102;
        internal const int StepIntoCommandId = 0x0103;
        internal const int StepOutCommandId = 0x0104;
        internal const int StopCommandId = 0x0105;
        internal const int CreateRunnableFileCommandId = 0x0106;

        private static readonly Guid OutputPaneGuid = new Guid("d3a5e7f9-4c6b-4e8d-9f0a-3b4c5d6e7f80");

        private IVsOutputWindowPane _pane;
        private BasicodeDebugSession _session;

        protected override async Task InitializeAsync(CancellationToken cancellationToken, IProgress<ServiceProgressData> progress)
        {
            await base.InitializeAsync(cancellationToken, progress);
            await JoinableTaskFactory.SwitchToMainThreadAsync(cancellationToken);

            if (await GetServiceAsync(typeof(IMenuCommandService)) is OleMenuCommandService commandService)
            {
                AddCommand(commandService, RunFileCommandId, ExecuteRun);
                AddCommand(commandService, ToggleBreakpointCommandId, ExecuteToggleBreakpoint);
                AddCommand(commandService, StepOverCommandId, ExecuteStep);
                AddCommand(commandService, StepIntoCommandId, ExecuteStep);
                AddCommand(commandService, StepOutCommandId, ExecuteStep);
                AddCommand(commandService, StopCommandId, ExecuteStop);
                AddCommand(commandService, CreateRunnableFileCommandId, ExecuteCreateRunnableFile);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _session?.Dispose();
            }

            base.Dispose(disposing);
        }

        private void AddCommand(OleMenuCommandService commandService, int commandId, EventHandler handler)
        {
            var command = new OleMenuCommand(handler, new CommandID(new Guid(CommandSetGuidString), commandId));
            command.BeforeQueryStatus += OnBeforeQueryStatus;
            commandService.AddCommand(command);
        }

        private void OnBeforeQueryStatus(object sender, EventArgs e)
        {
            ThreadHelper.ThrowIfNotOnUIThread();

            var command = (OleMenuCommand)sender;
            var session = _session;
            var activeDocument = GetActiveBasicodeDocument();
            bool visible;

            switch (command.CommandID.ID)
            {
                case ToggleBreakpointCommandId:
                    visible = activeDocument != null;
                    break;
                case RunFileCommandId:
                    visible = activeDocument != null || session != null;
                    break;
                case CreateRunnableFileCommandId:
                    visible = activeDocument != null;
                    break;
                case StopCommandId:
                    visible = session != null;
                    break;
                default:
                    visible = session != null && session.Paused;
                    break;
            }

            command.Visible = visible;
            command.Enabled = visible;
        }

        private void ExecuteRun(object sender, EventArgs e)
        {
            ThreadHelper.ThrowIfNotOnUIThread();

            var session = _session;
            if (session != null)
            {
                if (session.Paused)
                {
                    session.Continue();
                    SetStatus("BASICODE: running");
                }

                return;
            }

            var document = GetActiveBasicodeDocument();
            if (document == null)
            {
                return;
            }

            string path;
            try
            {
                if (!document.Saved)
                {
                    document.Save();
                }

                path = document.FullName;
            }
            catch (Exception exception)
            {
                ShowError("Could not save the active document: " + exception.Message);
                return;
            }

            StartSession(path);
        }

        private void ExecuteCreateRunnableFile(object sender, EventArgs e)
        {
            ThreadHelper.ThrowIfNotOnUIThread();

            var document = GetActiveBasicodeDocument();
            if (document == null)
            {
                return;
            }

            string path;
            try
            {
                if (!document.Saved)
                {
                    document.Save();
                }

                path = document.FullName;
            }
            catch (Exception exception)
            {
                ShowError("Could not save the active document: " + exception.Message);
                return;
            }

            var cli = ResolveCli();
            try
            {
                var startInfo = new ProcessStartInfo(cli, "bundle \"" + path + "\"")
                {
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                };

                using var process = System.Diagnostics.Process.Start(startInfo);
                if (process == null)
                {
                    ShowError("Could not start " + cli + ".");
                    return;
                }

                var output = process.StandardOutput.ReadToEnd() + process.StandardError.ReadToEnd();
                process.WaitForExit();

                var pane = EnsurePane("BASICODE: runnable file");
                pane?.OutputString(output.Length > 0 ? output : "(no output)" + Environment.NewLine);
                SetStatus(process.ExitCode == 0
                    ? "BASICODE: runnable file created"
                    : "BASICODE: creating the runnable file failed (exit " + process.ExitCode + ")");
            }
            catch (Exception exception)
            {
                ShowError(
                    "Could not run " + cli + ": " + exception.Message + Environment.NewLine +
                    "Install the CLI, add it to PATH, or set the BASICODE_CLI environment variable.");
            }
        }

        private void ExecuteToggleBreakpoint(object sender, EventArgs e)
        {
            ThreadHelper.ThrowIfNotOnUIThread();

            var document = GetActiveBasicodeDocument();
            if (document == null)
            {
                return;
            }

            var dte = Package.GetGlobalService(typeof(DTE)) as DTE;
            var selection = dte != null && dte.ActiveDocument != null ? dte.ActiveDocument.Selection as TextSelection : null;
            var line = selection != null ? selection.ActivePoint.Line : 0;
            if (line < 1)
            {
                return;
            }

            var enabled = BreakpointStore.Toggle(document.FullName, line);
            SetStatus("BASICODE breakpoint " + (enabled ? "set" : "cleared") + " at line " + line);
        }

        private void ExecuteStep(object sender, EventArgs e)
        {
            ThreadHelper.ThrowIfNotOnUIThread();

            var session = _session;
            if (session == null || !session.Paused)
            {
                return;
            }

            switch (((OleMenuCommand)sender).CommandID.ID)
            {
                case StepOverCommandId:
                    session.StepOver();
                    break;
                case StepIntoCommandId:
                    session.StepInto();
                    break;
                case StepOutCommandId:
                    session.StepOut();
                    break;
            }
        }

        private void ExecuteStop(object sender, EventArgs e)
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            _session?.Stop();
        }

        private void StartSession(string path)
        {
            ThreadHelper.ThrowIfNotOnUIThread();

            try
            {
                var session = new BasicodeDebugSession(ResolveCli(), path, () => BreakpointStore.GetLines(path));
                session.Output += OnOutput;
                session.Stopped += OnStopped;
                session.VariablesReady += OnVariables;
                session.Exited += code => OnExited(session, code);
                session.Failure += OnFailure;
                session.Closed += () => OnSessionClosed(session);
                _session = session;

                var pane = EnsurePane("BASICODE: debugging " + path);
                pane?.OutputString("BASICODE: breakpoints at " + DescribeBreakpoints(path) + Environment.NewLine);
                SetStatus("BASICODE: debugging " + Path.GetFileName(path));
            }
            catch (Exception exception)
            {
                ShowError(
                    "Could not start the BASICODE debugger (" + ResolveCli() + "): " + exception.Message + Environment.NewLine +
                    "Install the CLI, add it to PATH, or set the BASICODE_CLI environment variable.");
            }
        }

        private static string DescribeBreakpoints(string path)
        {
            var lines = BreakpointStore.GetLines(path);
            return lines.Count == 0 ? "none" : string.Join(", ", lines);
        }

        private void OnOutput(string category, string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return;
            }

            var suffix = text.EndsWith("\n", StringComparison.Ordinal) ? string.Empty : Environment.NewLine;
            WriteToPane(text + suffix);
        }

        private void WriteToPane(string text)
        {
            var pane = _pane;
            if (pane == null)
            {
                return;
            }

            // OutputStringThreadSafe is the documented cross-thread API; the analyzer cannot see that.
#pragma warning disable VSTHRD010
            pane.OutputStringThreadSafe(text);
#pragma warning restore VSTHRD010
        }

        private void OnStopped(int line, string reason)
        {
            _ = JoinableTaskFactory.RunAsync(async () =>
            {
                await JoinableTaskFactory.SwitchToMainThreadAsync();
                ShowStop(line, reason);
            });
        }

        private void ShowStop(int line, string reason)
        {
            ThreadHelper.ThrowIfNotOnUIThread();

            var message = "BASICODE: paused at line " + line + " (" + reason + ")";
            SetStatus(message);
            WriteToPane(message + Environment.NewLine);
            GoToLine(line);
        }

        private void OnVariables(IReadOnlyList<string> variables)
        {
            foreach (var variable in variables)
            {
                WriteToPane("    " + variable + Environment.NewLine);
            }
        }

        private void OnExited(BasicodeDebugSession session, int exitCode)
        {
            _ = JoinableTaskFactory.RunAsync(async () =>
            {
                await JoinableTaskFactory.SwitchToMainThreadAsync();
                if (!ReferenceEquals(_session, session))
                {
                    return;
                }

                SetStatus("BASICODE finished (exit " + exitCode + ")");
                WriteToPane("BASICODE: exit code " + exitCode + Environment.NewLine);
            });
        }

        private void OnFailure(string message)
        {
            WriteToPane("BASICODE: " + message + Environment.NewLine);
        }

        private void OnSessionClosed(BasicodeDebugSession session)
        {
            _ = JoinableTaskFactory.RunAsync(async () =>
            {
                await JoinableTaskFactory.SwitchToMainThreadAsync();
                if (!ReferenceEquals(_session, session))
                {
                    return;
                }

                _session = null;
                SetStatus("BASICODE: session ended");
            });
        }

        private void GoToLine(int line)
        {
            ThreadHelper.ThrowIfNotOnUIThread();

            try
            {
                var dte = Package.GetGlobalService(typeof(DTE)) as DTE;
                var document = dte?.ActiveDocument;
                var sessionPath = _session != null ? _session.FilePath : null;
                if (document == null || sessionPath == null)
                {
                    return;
                }

                if (!string.Equals(document.FullName, sessionPath, StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }

                var selection = document.Selection as TextSelection;
                selection?.GotoLine(line, true);
            }
            catch (Exception)
            {
                // Moving the caret is a convenience; never fail the session over it.
            }
        }

        private void SetStatus(string text)
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            (GetService(typeof(SVsStatusbar)) as IVsStatusbar)?.SetText(text);
        }

        private IVsOutputWindowPane EnsurePane(string header)
        {
            ThreadHelper.ThrowIfNotOnUIThread();

            var pane = GetOutputPane();
            pane?.Clear();
            pane?.OutputString(header + Environment.NewLine);
            pane?.Activate();
            return pane;
        }

        private IVsOutputWindowPane GetOutputPane()
        {
            ThreadHelper.ThrowIfNotOnUIThread();

            if (_pane != null)
            {
                return _pane;
            }

            var outputWindow = GetService(typeof(SVsOutputWindow)) as IVsOutputWindow;
            if (outputWindow == null)
            {
                return null;
            }

            var paneGuid = OutputPaneGuid;
            outputWindow.CreatePane(ref paneGuid, "BasiCode4", 1, 1);
            outputWindow.GetPane(ref paneGuid, out _pane);
            return _pane;
        }

        private static Document GetActiveBasicodeDocument()
        {
            ThreadHelper.ThrowIfNotOnUIThread();

            var dte = Package.GetGlobalService(typeof(DTE)) as DTE;
            var document = dte?.ActiveDocument;
            if (document == null || string.IsNullOrEmpty(document.FullName))
            {
                return null;
            }

            var extension = Path.GetExtension(document.FullName);
            return BasicodeExtensions.Contains(extension) ? document : null;
        }

        /// <summary>.bc1/.bc2/.bc3 are the extensions of the broadcast archive.</summary>
        private static readonly HashSet<string> BasicodeExtensions = new(StringComparer.OrdinalIgnoreCase)
        {
            ".bas",
            ".bascode",
            ".bc1",
            ".bc2",
            ".bc3",
        };

        private static string ResolveCli()
        {
            var configured = Environment.GetEnvironmentVariable("BASICODE_CLI");
            if (!string.IsNullOrWhiteSpace(configured))
            {
                return configured;
            }

            var local = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "BasiCode4",
                "basicode.exe");
            return File.Exists(local) ? local : "basicode";
        }

        private void ShowError(string message)
        {
            ThreadHelper.ThrowIfNotOnUIThread();

            VsShellUtilities.ShowMessageBox(
                this,
                message,
                "BasiCode4",
                OLEMSGICON.OLEMSGICON_WARNING,
                OLEMSGBUTTON.OLEMSGBUTTON_OK,
                OLEMSGDEFBUTTON.OLEMSGDEFBUTTON_FIRST);
        }
    }
}

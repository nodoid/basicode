using System.Reflection;
using System.Text;
using System.Text.Json;
using BasiCode4.Core;
using BasiCode4.Core.Debugging;

namespace BasiCode4.Cli;

public static class CliApp
{
    public const string Version = "1.0.0";

    public static int Run(
        string[] args,
        TextReader input,
        TextWriter output,
        TextWriter error,
        Stream? dapInput = null,
        Stream? dapOutput = null)
    {
        if (args.Length == 0)
        {
            PrintUsage(output);
            return 0;
        }

        var command = args[0].ToLowerInvariant();
        var rest = args[1..];

        try
        {
            return command switch
            {
                "run" => RunProgram(rest, input, output, error),
                "check" => CheckProgram(rest, output, error),
                "format" => FormatProgram(rest, output, error),
                "bundle" => BundleProgram(rest, output, error),
                "debug" => DebugProgram(rest, error, dapInput, dapOutput),
                "help" or "--help" or "-h" => PrintUsageAndSucceed(output),
                "version" or "--version" => PrintVersion(output),
                _ => UnknownCommand(command, error),
            };
        }
        catch (IOException exception)
        {
            error.WriteLine($"I/O error: {exception.Message}");
            return 4;
        }
        catch (UnauthorizedAccessException exception)
        {
            error.WriteLine($"Access denied: {exception.Message}");
            return 4;
        }
    }

    private static int RunProgram(string[] args, TextReader input, TextWriter output, TextWriter error)
    {
        var file = FirstArgument(args);
        if (file is null)
        {
            error.WriteLine("Usage: basicode run <file> [--max-steps N]");
            return 2;
        }

        var maxSteps = GetOptionValue(args, "--max-steps");
        var limit = 10_000_000;
        if (maxSteps is not null && (!int.TryParse(maxSteps, out limit) || limit <= 0))
        {
            error.WriteLine("--max-steps must be a positive whole number");
            return 2;
        }

        var loaded = BasicSource.LoadFile(file);
        ReportDiagnostics(loaded.Diagnostics, error);
        if (!loaded.Success)
        {
            return 1;
        }

        var terminal = new ConsoleTerminal(output, input);
        var interpreter = new Interpreter(
            loaded.Program!,
            terminal,
            new InterpreterOptions { MaxSteps = limit });

        try
        {
            interpreter.Run();
            return 0;
        }
        catch (BasicRuntimeException exception)
        {
            error.WriteLine(exception.Message);
            return 3;
        }
    }

    private static int CheckProgram(string[] args, TextWriter output, TextWriter error)
    {
        var file = FirstArgument(args);
        if (file is null)
        {
            error.WriteLine("Usage: basicode check <file> [--json]");
            return 2;
        }

        var loaded = BasicSource.LoadFile(file);
        if (args.Contains("--json", StringComparer.Ordinal))
        {
            var payload = loaded.Diagnostics.Select(d => new
            {
                line = d.LineNumber,
                column = d.Column,
                severity = d.Severity == DiagnosticSeverity.Error ? "error" : "warning",
                code = d.Code,
                message = d.Message,
            });
            output.WriteLine(JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = true }));
        }
        else if (loaded.Diagnostics.Count == 0)
        {
            output.WriteLine("OK: program is valid BASICODE-3");
        }
        else
        {
            ReportDiagnostics(loaded.Diagnostics, output);
        }

        return loaded.Success ? 0 : 1;
    }

    private static int FormatProgram(string[] args, TextWriter output, TextWriter error)
    {
        var file = FirstArgument(args);
        if (file is null)
        {
            error.WriteLine("Usage: basicode format <file> [--write] [--eol crlf|cr|lf]");
            return 2;
        }

        var newline = GetOptionValue(args, "--eol") switch
        {
            null or "crlf" => Formatter.CrLf,
            "cr" => Formatter.Cr,
            "lf" => Formatter.Lf,
            var value => InvalidEol(value, error),
        };
        if (newline is null)
        {
            return 2;
        }

        var loaded = BasicSource.LoadFile(file);
        if (!loaded.Success)
        {
            ReportDiagnostics(loaded.Diagnostics, error);
            return 1;
        }

        var formatted = Formatter.Format(loaded.Program!, newline);
        if (!formatted.Success)
        {
            ReportDiagnostics(formatted.Diagnostics, error);
            return 1;
        }

        if (args.Contains("--write", StringComparer.Ordinal))
        {
            File.WriteAllBytes(file, Encoding.ASCII.GetBytes(formatted.Text));
            output.WriteLine($"Formatted {file} ({formatted.Text.Length} bytes)");
        }
        else
        {
            output.Write(formatted.Text);
        }

        return 0;
    }

    /// <summary>Runs a program that was embedded in a runtime executable.</summary>
    public static int RunBundled(string source, TextReader input, TextWriter output, TextWriter error)
    {
        // The payload was validated when it was bundled and the interchange rules no longer apply,
        // so those diagnostics would only repeat on every run.
        var loaded = BasicSource.Parse(source, allowLongLines: true);
        var diagnostics = loaded.Diagnostics.Where(diagnostic => !IsRuntimeTolerated(diagnostic)).ToList();
        ReportDiagnostics(diagnostics, error);
        if (loaded.Program is null || diagnostics.Any(d => d.Severity == DiagnosticSeverity.Error))
        {
            return 1;
        }

        var terminal = new ConsoleTerminal(output, input);
        var interpreter = new Interpreter(
            loaded.Program!,
            terminal,
            new InterpreterOptions { MaxSteps = 10_000_000 });

        try
        {
            interpreter.Run();
            return 0;
        }
        catch (BasicRuntimeException exception)
        {
            error.WriteLine(exception.Message);
            return 3;
        }
    }

    private static int BundleProgram(string[] args, TextWriter output, TextWriter error)
    {
        var file = FirstPositional(args);
        if (file is null)
        {
            error.WriteLine("Usage: basicode bundle <file> [-o <output>] [--runtime <path>]");
            return 2;
        }

        var runtimeIdentifier = RuntimeLocator.CurrentRuntimeIdentifier();
        var baseDirectory = AppContext.BaseDirectory;
        var processPath = Environment.ProcessPath;
        var entryAssembly = RuntimeLocator.EntryAssemblyPath();
        var runtime = RuntimeLocator.Find(
            GetOptionValue(args, "--runtime"),
            Environment.GetEnvironmentVariable("BASICODE_RUNTIME"),
            baseDirectory,
            processPath,
            entryAssembly,
            runtimeIdentifier);

        if (runtime is null || !File.Exists(runtime))
        {
            error.WriteLine($"Runtime not found: {runtime ?? RuntimeLocator.ExecutableName}");
            error.WriteLine("Searched:");
            foreach (var candidate in RuntimeLocator.ImplicitCandidates(baseDirectory, processPath, entryAssembly, runtimeIdentifier))
            {
                error.WriteLine("  " + candidate);
            }

            error.WriteLine("Publish a self-contained CLI for this platform (it is its own runtime):");
            error.WriteLine(
                $"  dotnet publish src/BasiCode4.Cli -r {runtimeIdentifier} --self-contained -p:PublishSingleFile=true -o <dir>");
            return 2;
        }

        output.WriteLine($"Runtime: {runtime}");

        // A bundled executable runs on this machine instead of travelling as a tape file, so the
        // interchange-only rules are reported but do not stop it: long archive lines, variable names
        // the runtime reserves, and GOTO targets outside the portable 20/950 pair.
        var loaded = BasicSource.LoadFile(file, allowLongLines: true);
        var diagnostics = loaded.Diagnostics
            .Select(diagnostic => IsRuntimeTolerated(diagnostic)
                ? diagnostic with { Severity = DiagnosticSeverity.Warning }
                : diagnostic)
            .ToList();
        ReportDiagnostics(diagnostics, error);
        if (loaded.Program is null || diagnostics.Any(d => d.Severity == DiagnosticSeverity.Error))
        {
            return 1;
        }

        var formatted = Formatter.Format(loaded.Program, allowLongLines: true);
        if (!formatted.Success)
        {
            ReportDiagnostics(formatted.Diagnostics, error);
            return 1;
        }

        var target = GetOptionValue(args, "-o")
                     ?? GetOptionValue(args, "--output")
                     ?? DefaultBundlePath(file, runtime);

        if (string.Equals(Path.GetExtension(runtime), ".dll", StringComparison.OrdinalIgnoreCase))
        {
            return BundleFrameworkDependent(runtime, formatted.Text, target, output, error);
        }

        var bytes = ProgramBundle.Embed(File.ReadAllBytes(runtime), formatted.Text);
        File.WriteAllBytes(target, bytes);
        MakeExecutable(target);

        output.WriteLine($"Bundled {file} into {target} ({bytes.Length} bytes)");
        return 0;
    }

    /// <summary>
    /// Bundles against a framework-dependent runtime (the FreeBSD build, where no native host
    /// exists). The program is appended to a copy of <c>basicode.dll</c>, the runtime's other files
    /// are copied beside it, and a launcher script runs the copy with <c>dotnet</c>.
    /// </summary>
    private static int BundleFrameworkDependent(
        string runtime,
        string program,
        string target,
        TextWriter output,
        TextWriter error)
    {
        var directory = Path.TrimEndingDirectorySeparator(Path.GetFullPath(target));
        if (File.Exists(directory))
        {
            error.WriteLine($"Output is not a directory: {directory}");
            return 2;
        }

        if (Directory.Exists(directory) && Directory.EnumerateFileSystemEntries(directory).Any())
        {
            error.WriteLine($"Output directory is not empty: {directory}");
            return 2;
        }

        var runtimeDirectory = Path.GetDirectoryName(Path.GetFullPath(runtime))!;
        var runtimeName = Path.GetFileName(runtime);
        Directory.CreateDirectory(directory);

        foreach (var source in Directory.GetFiles(runtimeDirectory))
        {
            if (string.Equals(Path.GetFileName(source), runtimeName, StringComparison.Ordinal))
            {
                continue;
            }

            File.Copy(source, Path.Combine(directory, Path.GetFileName(source)), overwrite: true);
        }

        var bytes = ProgramBundle.Embed(File.ReadAllBytes(runtime), program);
        File.WriteAllBytes(Path.Combine(directory, runtimeName), bytes);

        var launcher = Path.Combine(directory, Path.GetFileName(directory));
        File.WriteAllText(launcher, $"#!/bin/sh\nexec dotnet \"$(dirname \"$0\")/{runtimeName}\" \"$@\"\n");
        MakeExecutable(launcher);

        output.WriteLine($"Bundled into {launcher} ({bytes.Length} bytes)");
        output.WriteLine($"Run it with: {launcher}");
        return 0;
    }

    /// <summary>
    /// Diagnostics that prevent a file from being loaded by a 1980s translator but not from running
    /// here: reserved runtime variable names, lowercase source, empty numbered lines, and jumps or
    /// runtime calls whose target is missing. A missing target only fails if that path is executed.
    /// </summary>
    private static readonly HashSet<string> RuntimeTolerantCodes = new(StringComparer.Ordinal)
    {
        "BC2008",
        "BC3000",
        "BC3010",
        "BC3019",
        "BC3020",
        "BC3021",
        "BC3022",
    };

    private static bool IsRuntimeTolerated(Diagnostic diagnostic) =>
        diagnostic.Severity == DiagnosticSeverity.Error && RuntimeTolerantCodes.Contains(diagnostic.Code);

    private static void MakeExecutable(string path)
    {
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(
                path,
                UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute |
                UnixFileMode.GroupRead | UnixFileMode.GroupExecute |
                UnixFileMode.OtherRead | UnixFileMode.OtherExecute);
        }
    }

    private static string DefaultBundlePath(string file, string runtime)
    {
        var directory = Path.GetDirectoryName(Path.GetFullPath(file)) ?? Environment.CurrentDirectory;
        var name = Path.GetFileNameWithoutExtension(file);
        var extension = string.Equals(Path.GetExtension(runtime), ".exe", StringComparison.OrdinalIgnoreCase)
            ? ".exe"
            : string.Empty;
        return Path.Combine(directory, name + extension);
    }

    private static string? FirstPositional(string[] args)
    {
        for (var i = 0; i < args.Length; i++)
        {
            var argument = args[i];
            if (argument is "-o" or "--output" or "--runtime")
            {
                i++;
                continue;
            }

            if (argument.StartsWith('-'))
            {
                continue;
            }

            return argument;
        }

        return null;
    }

    private static int DebugProgram(string[] args, TextWriter error, Stream? dapInput, Stream? dapOutput)
    {
        var file = FirstArgument(args);
        if (dapInput is null || dapOutput is null)
        {
            error.WriteLine("debug requires an editor that speaks the Debug Adapter Protocol");
            return 2;
        }

        var server = new DapServer(dapInput, dapOutput, error, file);
        server.Run();
        return 0;
    }

    private static string? InvalidEol(string value, TextWriter error)
    {
        error.WriteLine($"Unknown --eol value '{value}'; use crlf, cr or lf");
        return null;
    }

    private static string? FirstArgument(string[] args)
    {
        foreach (var argument in args)
        {
            if (!argument.StartsWith("--", StringComparison.Ordinal))
            {
                return argument;
            }
        }

        return null;
    }

    private static string? GetOptionValue(string[] args, string option)
    {
        for (var i = 0; i < args.Length - 1; i++)
        {
            if (string.Equals(args[i], option, StringComparison.Ordinal))
            {
                return args[i + 1];
            }
        }

        return null;
    }

    private static void ReportDiagnostics(IReadOnlyList<Diagnostic> diagnostics, TextWriter writer)
    {
        foreach (var diagnostic in diagnostics)
        {
            writer.WriteLine(diagnostic.ToString());
        }
    }

    private static int PrintVersion(TextWriter output)
    {
        output.WriteLine($"BasiCode4 {Version} (BASICODE-3)");
        return 0;
    }

    private static int PrintUsageAndSucceed(TextWriter output)
    {
        PrintUsage(output);
        return 0;
    }

    private static int UnknownCommand(string command, TextWriter error)
    {
        error.WriteLine($"Unknown command '{command}'");
        error.WriteLine("Run 'basicode help' for usage.");
        return 2;
    }

    private static void PrintUsage(TextWriter output)
    {
        output.WriteLine("BasiCode4 - a modern BASICODE-3 implementation");
        output.WriteLine();
        output.WriteLine("Usage:");
        output.WriteLine("  basicode run <file> [--max-steps N]");
        output.WriteLine("  basicode check <file> [--json]");
        output.WriteLine("  basicode format <file> [--write] [--eol crlf|cr|lf]");
        output.WriteLine("  basicode bundle <file> [-o <output>] [--runtime <path>]");
        output.WriteLine("  basicode debug [file]");
        output.WriteLine("  basicode version");
        output.WriteLine();
        output.WriteLine("Saved programs are restricted to the BASICODE-3 subset so they stay loadable");
        output.WriteLine("by the original 1980s translators.");
        output.WriteLine();
        output.WriteLine("The bundle command copies a platform runtime and appends the program, producing a");
        output.WriteLine("self-contained executable that needs no installed BASICODE interpreter.");
    }
}

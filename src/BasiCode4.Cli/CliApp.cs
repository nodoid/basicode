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
        output.WriteLine("  basicode debug [file]");
        output.WriteLine("  basicode version");
        output.WriteLine();
        output.WriteLine("Saved programs are restricted to the BASICODE-3 subset so they stay loadable");
        output.WriteLine("by the original 1980s translators.");
    }
}

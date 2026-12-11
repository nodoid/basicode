using BasiCode4.Core;

namespace BasiCode4.Tests;

internal static class TestSupport
{
    public const string Header = "1000 A=1000: GOTO 20: REM TEST";

    public static LoadResult Load(string source) => BasicSource.Parse(source);

    public static BasicProgram Program(string source)
    {
        var result = Load(source);
        Assert.NotNull(result.Program);
        Assert.False(
            result.Diagnostics.Any(d => d.Severity == DiagnosticSeverity.Error),
            string.Join(Environment.NewLine, result.Diagnostics));
        return result.Program!;
    }

    public static BasicProgram Program(params string[] lines) => Program(string.Join("\n", lines));

    public static BasicProgram ProgramRaw(string source)
    {
        var result = Load(source);
        Assert.NotNull(result.Program);
        return result.Program!;
    }

    public static string Run(
        string source,
        StringTerminal terminal,
        out Interpreter interpreter,
        InterpreterOptions? options = null,
        IExecutionHook? hook = null)
    {
        interpreter = new Interpreter(Program(source), terminal, options, hook);
        interpreter.Run();
        return terminal.Output;
    }

    public static string RunRaw(
        string source,
        StringTerminal terminal,
        out Interpreter interpreter,
        InterpreterOptions? options = null,
        IExecutionHook? hook = null)
    {
        interpreter = new Interpreter(ProgramRaw(source), terminal, options, hook);
        interpreter.Run();
        return terminal.Output;
    }

    public static string Run(string source, out Interpreter interpreter, InterpreterOptions? options = null)
    {
        var terminal = new StringTerminal();
        return Run(source, terminal, out interpreter, options);
    }

    public static string RunRaw(string source, out Interpreter interpreter, InterpreterOptions? options = null)
    {
        var terminal = new StringTerminal();
        return RunRaw(source, terminal, out interpreter, options);
    }

    public static BasicRuntimeException RunFails(
        string source,
        StringTerminal? terminal = null,
        InterpreterOptions? options = null)
    {
        var interpreter = new Interpreter(ProgramRaw(source), terminal ?? new StringTerminal(), options);
        return Assert.Throws<BasicRuntimeException>(() => interpreter.Run());
    }

    public static string[] Codes(LoadResult result) => result.Diagnostics.Select(d => d.Code).ToArray();

    public static string[] Errors(LoadResult result) => result.Diagnostics
        .Where(d => d.Severity == DiagnosticSeverity.Error)
        .Select(d => d.Code)
        .ToArray();

    public static string[] Warnings(LoadResult result) => result.Diagnostics
        .Where(d => d.Severity == DiagnosticSeverity.Warning)
        .Select(d => d.Code)
        .ToArray();

    public static string TempFile(string content, string extension = ".bas")
    {
        var path = Path.Combine(Path.GetTempPath(), "basicode-tests-" + Guid.NewGuid().ToString("N") + extension);
        File.WriteAllText(path, content);
        return path;
    }
}

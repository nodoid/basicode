using BasiCode4.Core;

namespace BasiCode4.Cli;

public static class Program
{
    public static int Main(string[] args)
    {
        // A bundled executable is a copy of this runtime with a program appended to it.
        var executable = Environment.ProcessPath;
        if (executable is not null && ProgramBundle.TryReadFile(executable, out var bundled))
        {
            return CliApp.RunBundled(bundled, Console.In, Console.Out, Console.Error);
        }

        return CliApp.Run(
            args,
            Console.In,
            Console.Out,
            Console.Error,
            Console.OpenStandardInput(),
            Console.OpenStandardOutput());
    }
}

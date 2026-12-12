using System.Reflection;
using BasiCode4.Core;

namespace BasiCode4.Cli;

public static class Program
{
    public static int Main(string[] args)
    {
        // A bundled program is appended to the runtime. A self-contained runtime is the native
        // host itself; a framework-dependent one (FreeBSD) is basicode.dll started through `dotnet`,
        // so the entry assembly is checked too.
        foreach (var candidate in EmbeddedProgramCandidates())
        {
            if (ProgramBundle.TryReadFile(candidate, out var bundled))
            {
                return CliApp.RunBundled(bundled, Console.In, Console.Out, Console.Error);
            }
        }

        return CliApp.Run(
            args,
            Console.In,
            Console.Out,
            Console.Error,
            Console.OpenStandardInput(),
            Console.OpenStandardOutput());
    }

    /// <summary>Files that may carry an appended program, most likely first.</summary>
    internal static IEnumerable<string> EmbeddedProgramCandidates()
    {
        var process = Environment.ProcessPath;
        if (!string.IsNullOrEmpty(process))
        {
            yield return process;
        }

#pragma warning disable IL3000 // Empty in a single-file app; that case is handled by ProcessPath above.
        var assembly = Assembly.GetEntryAssembly()?.Location;
#pragma warning restore IL3000
        if (!string.IsNullOrEmpty(assembly) && !string.Equals(assembly, process, StringComparison.Ordinal))
        {
            yield return assembly;
        }
    }
}

using System.Reflection;
using System.Runtime.InteropServices;

namespace BasiCode4.Core;

/// <summary>
/// Finds the executable that <c>basicode bundle</c> appends a program to.
///
/// <para>
/// A runtime for the current platform is looked for next to the CLI and in a
/// <c>runtimes/&lt;rid&gt;</c> folder beside it. When neither exists, the CLI is used as its own
/// runtime: a self-contained, single-file build already contains the interpreter, so bundling
/// needs nothing but the CLI that the editors already start. A framework-dependent build (a plain
/// <c>dotnet publish</c>) is bundled as a launcher directory instead, which only needs
/// <c>dotnet</c> on the machine that runs it.
/// </para>
/// </summary>
public static class RuntimeLocator
{
    /// <summary>Name of a runtime published beside the CLI.</summary>
    public const string RuntimeName = "basicode-runtime";

    /// <summary>Name of the CLI executable, which is also a runtime when published as one file.</summary>
    public const string CliName = "basicode";

    /// <summary>The runtime file name for this platform.</summary>
    public static string ExecutableName =>
        OperatingSystem.IsWindows() ? RuntimeName + ".exe" : RuntimeName;

    /// <summary>The CLI file name for this platform.</summary>
    public static string CliFileName =>
        OperatingSystem.IsWindows() ? CliName + ".exe" : CliName;

    /// <summary>The .NET runtime identifier of the machine running this process.</summary>
    public static string CurrentRuntimeIdentifier()
    {
        var architecture = RuntimeInformation.ProcessArchitecture switch
        {
            Architecture.Arm64 => "arm64",
            Architecture.Arm => "arm",
            Architecture.X86 => "x86",
            Architecture.S390x => "s390x",
            Architecture.LoongArch64 => "loongarch64",
            Architecture.RiscV64 => "riscv64",
            _ => "x64",
        };

        if (OperatingSystem.IsWindows())
        {
            return "win-" + architecture;
        }

        if (OperatingSystem.IsMacOS())
        {
            return "osx-" + (architecture == "arm64" ? "arm64" : "x64");
        }

        if (OperatingSystem.IsFreeBSD())
        {
            return "freebsd-x64";
        }

        return (IsMusl() ? "linux-musl-" : "linux-") + architecture;
    }

    /// <summary>
    /// The runtime to bundle against. An explicit <paramref name="requested"/> path or
    /// <paramref name="environment"/> value is returned as it was given, so a typo is reported
    /// against the path the user named; otherwise the first implicit candidate that exists wins.
    /// </summary>
    public static string? Find(
        string? requested,
        string? environment,
        string? baseDirectory,
        string? processPath,
        string? entryAssembly,
        string runtimeIdentifier)
    {
        foreach (var explicitPath in new[] { requested, environment })
        {
            if (!string.IsNullOrWhiteSpace(explicitPath))
            {
                return explicitPath;
            }
        }

        foreach (var candidate in ImplicitCandidates(baseDirectory, processPath, entryAssembly, runtimeIdentifier))
        {
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        return null;
    }

    /// <summary>The implicit runtime paths, in the order they are tried.</summary>
    public static IReadOnlyList<string> ImplicitCandidates(
        string? baseDirectory,
        string? processPath,
        string? entryAssembly,
        string runtimeIdentifier)
    {
        var candidates = new List<string>();

        if (!string.IsNullOrWhiteSpace(baseDirectory))
        {
            candidates.Add(Path.Combine(baseDirectory, ExecutableName));
            candidates.Add(Path.Combine(baseDirectory, "runtimes", runtimeIdentifier, ExecutableName));
            candidates.Add(Path.Combine(baseDirectory, "runtimes", runtimeIdentifier, CliFileName));
        }

        // A single-file, self-contained build has no assembly on disk, so its own executable is the
        // runtime. A framework-dependent build names the CLI assembly instead, which bundle turns
        // into a launcher directory.
        if (string.IsNullOrEmpty(entryAssembly))
        {
            if (!string.IsNullOrWhiteSpace(processPath))
            {
                candidates.Add(processPath);
            }
        }
        else if (IsCliAssembly(entryAssembly))
        {
            candidates.Add(entryAssembly);
        }

        return candidates;
    }

    /// <summary>True when <paramref name="assemblyPath"/> is the CLI's own assembly.</summary>
    public static bool IsCliAssembly(string assemblyPath) =>
        string.Equals(
            Path.GetFileNameWithoutExtension(assemblyPath),
            CliName,
            StringComparison.OrdinalIgnoreCase) &&
        string.Equals(Path.GetExtension(assemblyPath), ".dll", StringComparison.OrdinalIgnoreCase);

    /// <summary>The entry assembly's file, or null for a single-file build, which has none.</summary>
    public static string? EntryAssemblyPath()
    {
#pragma warning disable IL3000 // Empty in a single-file app; the caller then uses its own executable.
        var location = Assembly.GetEntryAssembly()?.Location;
#pragma warning restore IL3000
        return string.IsNullOrEmpty(location) ? null : location;
    }

    private static bool IsMusl()
    {
        foreach (var directory in new[] { "/lib", "/usr/lib" })
        {
            try
            {
                if (Directory.Exists(directory) && Directory.GetFiles(directory, "ld-musl-*.so.1").Length > 0)
                {
                    return true;
                }
            }
            catch (IOException)
            {
                // Unreadable system directory: assume glibc.
            }
            catch (UnauthorizedAccessException)
            {
                // Unreadable system directory: assume glibc.
            }
        }

        return false;
    }
}

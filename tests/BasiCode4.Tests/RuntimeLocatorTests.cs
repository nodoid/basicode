using BasiCode4.Core;

namespace BasiCode4.Tests;

public class RuntimeLocatorTests
{
    private static string TempDirectory()
    {
        var directory = Path.Combine(Path.GetTempPath(), "basicode-locator-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        return directory;
    }

    [Fact]
    public void RuntimeIdentifierMatchesThePlatform()
    {
        var identifier = RuntimeLocator.CurrentRuntimeIdentifier();

        if (OperatingSystem.IsWindows())
        {
            Assert.StartsWith("win-", identifier);
        }
        else if (OperatingSystem.IsMacOS())
        {
            Assert.StartsWith("osx-", identifier);
        }
        else
        {
            Assert.StartsWith("linux-", identifier);
        }

        Assert.Equal(OperatingSystem.IsWindows(), RuntimeLocator.ExecutableName.EndsWith(".exe", StringComparison.Ordinal));
    }

    [Fact]
    public void ExplicitArgumentAndEnvironmentAreReturnedUnchanged()
    {
        var directory = TempDirectory();
        try
        {
            Assert.Equal("/nowhere/one", RuntimeLocator.Find("/nowhere/one", "/nowhere/two", directory, null, null, "osx-arm64"));
            Assert.Equal("/nowhere/two", RuntimeLocator.Find(null, "/nowhere/two", directory, null, null, "osx-arm64"));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void FindsRuntimeBesideTheCli()
    {
        var directory = TempDirectory();
        var runtime = Path.Combine(directory, RuntimeLocator.ExecutableName);
        File.WriteAllText(runtime, "runtime");
        try
        {
            Assert.Equal(runtime, RuntimeLocator.Find(null, null, directory, null, null, "osx-arm64"));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void FindsRuntimeInTheRuntimeIdentifierFolder()
    {
        var directory = TempDirectory();
        var runtimeDirectory = Path.Combine(directory, "runtimes", "osx-arm64");
        Directory.CreateDirectory(runtimeDirectory);
        var runtime = Path.Combine(runtimeDirectory, RuntimeLocator.ExecutableName);
        File.WriteAllText(runtime, "runtime");
        try
        {
            Assert.Equal(runtime, RuntimeLocator.Find(null, null, directory, null, null, "osx-arm64"));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void FindsThePublishedCliNameInTheRuntimeIdentifierFolder()
    {
        var directory = TempDirectory();
        var runtimeDirectory = Path.Combine(directory, "runtimes", "linux-x64");
        Directory.CreateDirectory(runtimeDirectory);
        var runtime = Path.Combine(runtimeDirectory, "basicode");
        File.WriteAllText(runtime, "runtime");
        try
        {
            Assert.Equal(runtime, RuntimeLocator.Find(null, null, directory, null, null, "linux-x64"));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void SingleFileCliIsItsOwnRuntime()
    {
        var directory = TempDirectory();
        var executable = Path.Combine(directory, RuntimeLocator.CliFileName);
        File.WriteAllText(executable, "runtime");
        try
        {
            Assert.Equal(
                executable,
                RuntimeLocator.Find(null, null, directory, executable, entryAssembly: null, "osx-arm64"));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void FrameworkDependentCliIsUsedAsItsOwnRuntime()
    {
        var directory = TempDirectory();
        var assembly = Path.Combine(directory, "basicode.dll");
        File.WriteAllText(assembly, "runtime");
        try
        {
            Assert.Equal(
                assembly,
                RuntimeLocator.Find(null, null, directory, "/usr/bin/dotnet", assembly, "osx-arm64"));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void ForeignHostsAreNeverBundled()
    {
        var directory = TempDirectory();
        var testHost = Path.Combine(directory, "testhost.dll");
        File.WriteAllText(testHost, "host");
        try
        {
            Assert.Null(RuntimeLocator.Find(null, null, directory, "/usr/bin/dotnet", testHost, "osx-arm64"));
            Assert.DoesNotContain(
                testHost,
                RuntimeLocator.ImplicitCandidates(directory, "/usr/bin/dotnet", testHost, "osx-arm64"));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void MissingRuntimeReturnsNullAndListsTheCandidates()
    {
        var directory = TempDirectory();
        try
        {
            Assert.Null(RuntimeLocator.Find(null, null, directory, null, null, "osx-arm64"));
            Assert.Contains(directory, RuntimeLocator.ImplicitCandidates(directory, null, null, "osx-arm64")[0]);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void RecognisesTheCliAssembly()
    {
        Assert.True(RuntimeLocator.IsCliAssembly("/opt/basicode.dll".Replace('/', Path.DirectorySeparatorChar)));
        Assert.False(RuntimeLocator.IsCliAssembly("/opt/testhost.dll".Replace('/', Path.DirectorySeparatorChar)));
        Assert.False(RuntimeLocator.IsCliAssembly("/opt/BasiCode4.Cli.dll".Replace('/', Path.DirectorySeparatorChar)));
    }
}

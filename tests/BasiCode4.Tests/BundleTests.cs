using BasiCode4.Cli;
using BasiCode4.Core;

namespace BasiCode4.Tests;

public class BundleTests
{
    private static readonly byte[] Runtime = "RUNTIME-BYTES"u8.ToArray();

    private static (int Code, string Out, string Err) Invoke(params string[] args)
    {
        var output = new StringWriter();
        var error = new StringWriter();
        var code = CliApp.Run(args, new StringReader(string.Empty), output, error);
        return (code, output.ToString(), error.ToString());
    }

    private static string TempPath(string extension = ".bas") =>
        Path.Combine(Path.GetTempPath(), "basicode-bundle-" + Guid.NewGuid().ToString("N") + extension);

    [Fact]
    public void EmbedKeepsRuntimePrefixAndProgram()
    {
        var bytes = ProgramBundle.Embed(Runtime, "1000 PRINT \"HI\"");

        Assert.True(bytes.AsSpan(0, Runtime.Length).SequenceEqual(Runtime));
        Assert.True(ProgramBundle.TryRead(bytes, out var program));
        Assert.Equal("1000 PRINT \"HI\"", program);
    }

    [Fact]
    public void TryReadRejectsPlainRuntime()
    {
        Assert.False(ProgramBundle.TryRead(Runtime, out var program));
        Assert.Equal(string.Empty, program);
    }

    [Fact]
    public void TryReadRejectsTruncatedTrailer()
    {
        var bytes = ProgramBundle.Embed(Runtime, "1000 END");
        Assert.False(ProgramBundle.TryRead(bytes.AsSpan(0, bytes.Length - 4), out _));
    }

    [Fact]
    public void TryReadRejectsWrongMarker()
    {
        var bytes = ProgramBundle.Embed(Runtime, "1000 END");
        bytes[bytes.Length - 8 - ProgramBundle.Marker.Length] ^= 0xFF;
        Assert.False(ProgramBundle.TryRead(bytes, out _));
    }

    [Fact]
    public void TryReadRejectsZeroLength()
    {
        var bytes = ProgramBundle.Embed(Runtime, "1000 END");
        Array.Clear(bytes, bytes.Length - sizeof(long), sizeof(long));
        Assert.False(ProgramBundle.TryRead(bytes, out _));
    }

    [Fact]
    public void TryReadFileHandlesMissingFile()
    {
        Assert.False(ProgramBundle.TryReadFile(TempPath(), out _));
        Assert.False(ProgramBundle.TryReadFile(string.Empty, out _));
    }

    [Fact]
    public void TryReadFileReadsEmbeddedProgram()
    {
        var path = TempPath();
        File.WriteAllBytes(path, ProgramBundle.Embed(Runtime, "1000 END"));
        try
        {
            Assert.True(ProgramBundle.TryReadFile(path, out var program));
            Assert.Equal("1000 END", program);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void BundleWritesRunnableFile()
    {
        var source = TempPath();
        var runtime = TempPath(".bin");
        var target = TempPath(string.Empty);
        File.WriteAllText(source, "1000 A=1000: GOTO 20: REM T\n1010 PRINT \"HI\"\n1020 GOTO 950");
        File.WriteAllBytes(runtime, Runtime);

        try
        {
            var result = Invoke("bundle", source, "-o", target, "--runtime", runtime);

            Assert.Equal(0, result.Code);
            Assert.Contains("Bundled", result.Out);
            Assert.True(ProgramBundle.TryReadFile(target, out var embedded));
            Assert.Contains("PRINT \"HI\"", embedded);
            Assert.True(File.ReadAllBytes(target).AsSpan(0, Runtime.Length).SequenceEqual(Runtime));
        }
        finally
        {
            File.Delete(source);
            File.Delete(runtime);
            if (File.Exists(target))
            {
                File.Delete(target);
            }
        }
    }

    [Fact]
    public void BundleKeepsArchiveLinesLongerThanSixtyCharacters()
    {
        var source = TempPath();
        var runtime = TempPath(".bin");
        var target = TempPath(string.Empty);
        // Compact archive style: 40 characters on disk, over 60 once canonical spacing is added.
        File.WriteAllText(
            source,
            "1000 A=1000: GOTO 20: REM T\n1010 A=1:B=2:C=3:D=4:E=5:F=6:G=7:H=8\n1020 GOTO 950");
        File.WriteAllBytes(runtime, Runtime);

        try
        {
            var result = Invoke("bundle", source, "-o", target, "--runtime", runtime);

            Assert.Equal(0, result.Code);
            Assert.DoesNotContain("BC4001", result.Err);
            Assert.True(ProgramBundle.TryReadFile(target, out var embedded));
            Assert.Contains("1010 A = 1: B = 2", embedded);
        }
        finally
        {
            File.Delete(source);
            File.Delete(runtime);
            if (File.Exists(target))
            {
                File.Delete(target);
            }
        }
    }

    [Fact]
    public void BundleToleratesInterchangeOnlyErrors()
    {
        var source = TempPath();
        var runtime = TempPath(".bin");
        var target = TempPath(string.Empty);
        File.WriteAllText(
            source,
            "1000 A=1000: GOTO 20: REM T\n1010 ST=1: GOTO 100\n1020 END\n1030 GOTO 950");
        File.WriteAllBytes(runtime, Runtime);

        try
        {
            var result = Invoke("bundle", source, "-o", target, "--runtime", runtime);

            Assert.Equal(0, result.Code);
            Assert.Contains("warning BC3019", result.Err);
            Assert.Contains("warning BC3022", result.Err);
            Assert.True(ProgramBundle.TryReadFile(target, out _));
        }
        finally
        {
            File.Delete(source);
            File.Delete(runtime);
            if (File.Exists(target))
            {
                File.Delete(target);
            }
        }
    }

    [Fact]
    public void BundleStillRejectsSyntaxErrors()
    {
        var source = TempPath();
        var runtime = TempPath(".bin");
        File.WriteAllText(source, "1000 A=1000: GOTO 20: REM T\n1010 PRINT (\n1020 GOTO 950");
        File.WriteAllBytes(runtime, Runtime);

        try
        {
            var result = Invoke("bundle", source, "--runtime", runtime);

            Assert.Equal(1, result.Code);
            Assert.Contains("error BC1", result.Err);
        }
        finally
        {
            File.Delete(source);
            File.Delete(runtime);
        }
    }

    [Fact]
    public void BundleRequiresRuntime()
    {
        var source = TempPath();
        File.WriteAllText(source, "1000 END");

        try
        {
            var result = Invoke("bundle", source, "--runtime", TempPath(".missing"));

            Assert.Equal(2, result.Code);
            Assert.Contains("Runtime not found", result.Err);
        }
        finally
        {
            File.Delete(source);
        }
    }

    [Fact]
    public void BundleRejectsInvalidProgram()
    {
        var source = TempPath();
        var runtime = TempPath(".bin");
        File.WriteAllText(source, "10 PRINT \"BELOW\"");
        File.WriteAllBytes(runtime, Runtime);

        try
        {
            var result = Invoke("bundle", source, "--runtime", runtime);

            Assert.Equal(1, result.Code);
            Assert.Contains("BC", result.Err);
        }
        finally
        {
            File.Delete(source);
            File.Delete(runtime);
        }
    }

    [Fact]
    public void BundleFallsBackToRuntimeBesideTheCli()
    {
        var source = TempPath();
        File.WriteAllText(source, "1000 END");
        var previous = Environment.GetEnvironmentVariable("BASICODE_RUNTIME");

        try
        {
            Environment.SetEnvironmentVariable("BASICODE_RUNTIME", null);
            var result = Invoke("bundle", source);

            Assert.Equal(2, result.Code);
            Assert.Contains("Runtime not found", result.Err);
            Assert.Contains("basicode-runtime", result.Err);
        }
        finally
        {
            Environment.SetEnvironmentVariable("BASICODE_RUNTIME", previous);
            File.Delete(source);
        }
    }

    [Fact]
    public void BundleUsesEnvironmentRuntimeAndDefaultOutput()
    {
        var source = TempPath();
        var runtime = TempPath(".bin");
        var target = Path.Combine(Path.GetDirectoryName(source)!, Path.GetFileNameWithoutExtension(source));
        File.WriteAllText(source, "1000 END");
        File.WriteAllBytes(runtime, Runtime);
        var previous = Environment.GetEnvironmentVariable("BASICODE_RUNTIME");

        try
        {
            Environment.SetEnvironmentVariable("BASICODE_RUNTIME", runtime);
            var result = Invoke("bundle", source);

            Assert.Equal(0, result.Code);
            Assert.True(File.Exists(target));
            Assert.True(ProgramBundle.TryReadFile(target, out _));
        }
        finally
        {
            Environment.SetEnvironmentVariable("BASICODE_RUNTIME", previous);
            File.Delete(source);
            File.Delete(runtime);
            if (File.Exists(target))
            {
                File.Delete(target);
            }
        }
    }

    [Fact]
    public void BundleKeepsExeSuffixForWindowsRuntimes()
    {
        var source = TempPath();
        var runtime = TempPath(".exe");
        var target = Path.Combine(Path.GetDirectoryName(source)!, Path.GetFileNameWithoutExtension(source) + ".exe");
        File.WriteAllText(source, "1000 END");
        File.WriteAllBytes(runtime, Runtime);

        try
        {
            var result = Invoke("bundle", source, "--runtime", runtime);

            Assert.Equal(0, result.Code);
            Assert.True(File.Exists(target));
        }
        finally
        {
            File.Delete(source);
            File.Delete(runtime);
            if (File.Exists(target))
            {
                File.Delete(target);
            }
        }
    }

    [Fact]
    public void BundleAcceptsOptionsBeforeTheFile()
    {
        var source = TempPath();
        var runtime = TempPath(".bin");
        var target = TempPath(string.Empty);
        File.WriteAllText(source, "1000 END");
        File.WriteAllBytes(runtime, Runtime);

        try
        {
            var result = Invoke("bundle", "--verbose", "-o", target, "--runtime", runtime, source);

            Assert.Equal(0, result.Code);
            Assert.True(ProgramBundle.TryReadFile(target, out _));
        }
        finally
        {
            File.Delete(source);
            File.Delete(runtime);
            if (File.Exists(target))
            {
                File.Delete(target);
            }
        }
    }

    [Fact]
    public void BundleRequiresFileArgument()
    {
        var result = Invoke("bundle");

        Assert.Equal(2, result.Code);
        Assert.Contains("Usage", result.Err);
    }

    [Fact]
    public void RunBundledExecutesProgram()
    {
        var output = new StringWriter();
        var error = new StringWriter();

        var code = CliApp.RunBundled(
            "1000 A=1000: GOTO 20: REM T\n1010 PRINT \"HI\"\n1020 GOTO 950",
            new StringReader(string.Empty),
            output,
            error);

        Assert.Equal(0, code);
        Assert.Contains("HI", output.ToString());
        Assert.Equal(string.Empty, error.ToString());
    }

    [Fact]
    public void RunBundledReportsErrors()
    {
        var output = new StringWriter();
        var error = new StringWriter();

        var code = CliApp.RunBundled("10 PRINT \"BELOW\"", new StringReader(string.Empty), output, error);

        Assert.Equal(1, code);
        Assert.Contains("BC", error.ToString());
    }

    [Fact]
    public void RunBundledDoesNotApplyTheSixtyColumnRule()
    {
        var output = new StringWriter();
        var error = new StringWriter();
        var longLine = "1010 PRINT \"" + new string('X', 60) + "\"";

        var code = CliApp.RunBundled(
            "1000 A=1000: GOTO 20: REM T\n" + longLine + "\n1020 GOTO 950",
            new StringReader(string.Empty),
            output,
            error);

        Assert.Equal(0, code);
        Assert.DoesNotContain("BC2003", error.ToString());
        Assert.Contains(new string('X', 60), output.ToString());
    }

    [Fact]
    public void RunBundledIgnoresInterchangeDiagnostics()
    {
        var output = new StringWriter();
        var error = new StringWriter();

        var code = CliApp.RunBundled(
            "1000 A=1000: GOTO 20: REM T\n1010 ST=7: PRINT ST\n1020 GOTO 950",
            new StringReader(string.Empty),
            output,
            error);

        Assert.Equal(0, code);
        Assert.Equal("7\n", output.ToString());
        Assert.Equal(string.Empty, error.ToString());
    }

    [Fact]
    public void RunBundledReportsRuntimeErrors()
    {
        var output = new StringWriter();
        var error = new StringWriter();

        var code = CliApp.RunBundled(
            "1000 A=1000: GOTO 20: REM T\n1010 PRINT 1/0\n1020 GOTO 950",
            new StringReader(string.Empty),
            output,
            error);

        Assert.Equal(3, code);
        Assert.NotEqual(string.Empty, error.ToString());
    }

    [Fact]
    public void BundleWritesLauncherDirectoryForFrameworkDependentRuntime()
    {
        var source = TempPath();
        var runtimeDirectory = Path.Combine(Path.GetTempPath(), "basicode-runtime-" + Guid.NewGuid().ToString("N"));
        var runtime = Path.Combine(runtimeDirectory, "basicode.dll");
        var target = TempPath(string.Empty) + "-app";
        Directory.CreateDirectory(runtimeDirectory);
        File.WriteAllText(source, "1000 END");
        File.WriteAllBytes(runtime, Runtime);
        File.WriteAllText(Path.Combine(runtimeDirectory, "basicode.deps.json"), "{}");

        try
        {
            var result = Invoke("bundle", source, "--runtime", runtime, "-o", target);

            Assert.Equal(0, result.Code);
            Assert.True(ProgramBundle.TryReadFile(Path.Combine(target, "basicode.dll"), out var program));
            Assert.Contains("1000 END", program);
            Assert.True(File.Exists(Path.Combine(target, "basicode.deps.json")));

            var launcher = Path.Combine(target, Path.GetFileName(target));
            Assert.True(File.Exists(launcher));
            Assert.Contains("dotnet", File.ReadAllText(launcher));
            Assert.Contains("Run it with", result.Out);
        }
        finally
        {
            File.Delete(source);
            Directory.Delete(runtimeDirectory, recursive: true);
            if (Directory.Exists(target))
            {
                Directory.Delete(target, recursive: true);
            }
        }
    }

    [Fact]
    public void BundleRefusesNonEmptyDirectoryForFrameworkDependentRuntime()
    {
        var source = TempPath();
        var runtimeDirectory = Path.Combine(Path.GetTempPath(), "basicode-runtime-" + Guid.NewGuid().ToString("N"));
        var runtime = Path.Combine(runtimeDirectory, "basicode.dll");
        var target = TempPath(string.Empty) + "-app";
        Directory.CreateDirectory(runtimeDirectory);
        Directory.CreateDirectory(target);
        File.WriteAllText(Path.Combine(target, "existing.txt"), "keep");
        File.WriteAllText(source, "1000 END");
        File.WriteAllBytes(runtime, Runtime);

        try
        {
            var result = Invoke("bundle", source, "--runtime", runtime, "-o", target);

            Assert.Equal(2, result.Code);
            Assert.Contains("not empty", result.Err);
            Assert.Equal("keep", File.ReadAllText(Path.Combine(target, "existing.txt")));
        }
        finally
        {
            File.Delete(source);
            Directory.Delete(runtimeDirectory, recursive: true);
            Directory.Delete(target, recursive: true);
        }
    }
}

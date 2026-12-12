using System.Buffers.Binary;
using System.Text;

namespace BasiCode4.Core;

/// <summary>
/// Embeds a BASICODE program at the end of a BasiCode4 runtime executable.
///
/// <para>
/// Layout: <c>[runtime bytes][program UTF-8 bytes][marker][program length, Int64 little endian]</c>.
/// The marker and length are read from the end of the file, so an executable that carries a program
/// starts it instead of parsing command-line arguments. Appending to a self-contained .NET
/// executable is safe because the host reads its bundle from the recorded offsets.
/// </para>
/// </summary>
public static class ProgramBundle
{
    /// <summary>Marker that precedes the trailing program length.</summary>
    public const string Marker = "BASICODE4-PROGRAM-V1";

    private static readonly byte[] MarkerBytes = Encoding.ASCII.GetBytes(Marker);
    private const int LengthSize = sizeof(long);

    /// <summary>Returns the runtime bytes followed by the embedded program and its trailer.</summary>
    public static byte[] Embed(ReadOnlySpan<byte> runtime, string program)
    {
        ArgumentNullException.ThrowIfNull(program);

        var programBytes = Encoding.UTF8.GetBytes(program);
        var result = new byte[runtime.Length + programBytes.Length + MarkerBytes.Length + LengthSize];
        runtime.CopyTo(result);
        programBytes.CopyTo(result.AsSpan(runtime.Length));
        MarkerBytes.CopyTo(result.AsSpan(runtime.Length + programBytes.Length));
        BinaryPrimitives.WriteInt64LittleEndian(
            result.AsSpan(result.Length - LengthSize),
            programBytes.Length);
        return result;
    }

    /// <summary>Reads a program embedded by <see cref="Embed"/>; false when the file has none.</summary>
    public static bool TryRead(ReadOnlySpan<byte> executable, out string program)
    {
        program = string.Empty;

        var trailer = MarkerBytes.Length + LengthSize;
        if (executable.Length < trailer)
        {
            return false;
        }

        var markerStart = executable.Length - trailer;
        if (!executable.Slice(markerStart, MarkerBytes.Length).SequenceEqual(MarkerBytes))
        {
            return false;
        }

        var length = BinaryPrimitives.ReadInt64LittleEndian(executable[^LengthSize..]);
        if (length <= 0 || length > markerStart)
        {
            return false;
        }

        var programStart = markerStart - (int)length;
        program = Encoding.UTF8.GetString(executable.Slice(programStart, (int)length));
        return true;
    }

    /// <summary>Reads an embedded program from a file; false when the file is missing or unreadable.</summary>
    public static bool TryReadFile(string path, out string program)
    {
        program = string.Empty;

        if (string.IsNullOrWhiteSpace(path))
        {
            return false;
        }

        try
        {
            return File.Exists(path) && TryRead(File.ReadAllBytes(path), out program);
        }
        catch (IOException)
        {
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
    }
}

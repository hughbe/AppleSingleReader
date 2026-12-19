using System.Buffers.Binary;
using AppleSingleReader.Utilities;
using MacOSRoman;

namespace AppleSingleReader;

/// <summary>
/// The 26-byte header at the start of an AppleSingle or AppleDouble file. The entry descriptors follow it.
/// </summary>
public readonly struct AppleSingleHeader
{
    /// <summary>
    /// The size of the header in bytes.
    /// </summary>
    public const int Size = 26;

    /// <summary>
    /// The version of the format Apple published in 1990.
    /// </summary>
    public const uint Version1 = 0x00010000;

    /// <summary>
    /// The version of the format Apple published in 1994, which most files use.
    /// </summary>
    public const uint Version2 = 0x00020000;

    // The size of the field after the version: the home file system in version 1, filler in version 2.
    private const int FillerSize = 16;

    /// <summary>
    /// Gets whether the file is AppleSingle or AppleDouble.
    /// </summary>
    public AppleSingleKind Kind { get; }

    /// <summary>
    /// Gets the version: <see cref="Version1"/> or <see cref="Version2"/>.
    /// </summary>
    public uint Version { get; }

    /// <summary>
    /// Gets the 16 bytes after the version, with trailing spaces and NULs removed. In version 1 they name the home file
    /// system (<c>Macintosh</c>, <c>ProDOS</c>, <c>MS-DOS</c>, <c>Unix</c> or <c>VAX VMS</c>); version 2 leaves them 0, but
    /// macOS writes <c>Mac OS X</c>.
    /// </summary>
    public string HomeFileSystem { get; }

    /// <summary>
    /// Gets the number of entries.
    /// </summary>
    public ushort EntryCount { get; }

    /// <summary>
    /// Initializes a new instance of the <see cref="AppleSingleHeader"/> struct from its 26 bytes.
    /// </summary>
    /// <param name="data">The header's bytes.</param>
    /// <exception cref="ArgumentException">Thrown when <paramref name="data"/> is not 26 bytes or not an AppleSingle or AppleDouble header.</exception>
    public AppleSingleHeader(ReadOnlySpan<byte> data)
    {
        if (data.Length != Size)
        {
            throw new ArgumentException($"Data must be exactly {Size} bytes in length.", nameof(data));
        }

        if (!IsAppleSingleOrDouble(data))
        {
            throw new ArgumentException("Invalid AppleSingle or AppleDouble header: the magic number or version is not one Apple defines.", nameof(data));
        }

        Kind = (AppleSingleKind)BinaryPrimitives.ReadUInt32BigEndian(data);
        Version = BinaryPrimitives.ReadUInt32BigEndian(data[4..]);
        ReadOnlySpan<byte> filler = data.Slice(8, FillerSize);
        HomeFileSystem = MacRoman.GetString(filler.TrimEnd("\0 "u8));
        EntryCount = BinaryPrimitives.ReadUInt16BigEndian(data[24..]);
    }

    /// <summary>
    /// Determines whether bytes start with an AppleSingle or AppleDouble header: one of the two magic numbers followed
    /// by version 1 or 2.
    /// </summary>
    /// <param name="data">The first bytes of a file.</param>
    /// <returns><see langword="true"/> if they do.</returns>
    public static bool IsAppleSingleOrDouble(ReadOnlySpan<byte> data)
    {
        if (data.Length < Size)
        {
            return false;
        }

        var kind = (AppleSingleKind)BinaryPrimitives.ReadUInt32BigEndian(data);
        uint version = BinaryPrimitives.ReadUInt32BigEndian(data[4..]);
        return kind is AppleSingleKind.AppleSingle or AppleSingleKind.AppleDouble && version is Version1 or Version2;
    }
}

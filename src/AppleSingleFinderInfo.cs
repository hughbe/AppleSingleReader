using System.Buffers.Binary;
using AppleSingleReader.Utilities;

namespace AppleSingleReader;

/// <summary>
/// The Finder information entry: the file's <c>FInfo</c> (type, creator, flags, icon position and folder) and the
/// 16 bytes of <c>FXInfo</c> after it.
/// </summary>
public readonly struct AppleSingleFinderInfo
{
    /// <summary>
    /// The size of the Finder information in bytes.
    /// </summary>
    public const int Size = 32;

    // The size of FInfo, which FXInfo follows.
    private const int FInfoSize = 16;

    /// <summary>
    /// Gets the file type, such as <c>TEXT</c>.
    /// </summary>
    public String4 FileType { get; }

    /// <summary>
    /// Gets the file's creator, such as <c>ttxt</c>.
    /// </summary>
    public String4 Creator { get; }

    /// <summary>
    /// Gets the Finder flags.
    /// </summary>
    public FinderFlags FinderFlags { get; }

    /// <summary>
    /// Gets the vertical position of the file's icon in its window.
    /// </summary>
    public short VerticalPosition { get; }

    /// <summary>
    /// Gets the horizontal position of the file's icon in its window.
    /// </summary>
    public short HorizontalPosition { get; }

    /// <summary>
    /// Gets the folder the file is in, in the Finder's numbering.
    /// </summary>
    public short Folder { get; }

    /// <summary>
    /// Gets the 16 bytes of extended Finder information (<c>FXInfo</c>).
    /// </summary>
    public ExtendedFinderInfo ExtendedInfo { get; }

    /// <summary>
    /// Initializes a new instance of the <see cref="AppleSingleFinderInfo"/> struct from the entry's first 32 bytes.
    /// </summary>
    /// <param name="data">The entry's bytes; at least 32.</param>
    /// <exception cref="ArgumentException">Thrown when <paramref name="data"/> is shorter than 32 bytes.</exception>
    public AppleSingleFinderInfo(ReadOnlySpan<byte> data)
    {
        if (data.Length < Size)
        {
            throw new ArgumentException($"Data must be at least {Size} bytes in length.", nameof(data));
        }

        FileType = new String4(data[..4]);
        Creator = new String4(data.Slice(4, 4));
        FinderFlags = (FinderFlags)BinaryPrimitives.ReadUInt16BigEndian(data[8..]);
        VerticalPosition = BinaryPrimitives.ReadInt16BigEndian(data[10..]);
        HorizontalPosition = BinaryPrimitives.ReadInt16BigEndian(data[12..]);
        Folder = BinaryPrimitives.ReadInt16BigEndian(data[14..]);
        var extended = new ExtendedFinderInfo();
        data.Slice(FInfoSize, ExtendedFinderInfo.Size).CopyTo(extended);
        ExtendedInfo = extended;
    }
}

/// <summary>
/// The 16 bytes of extended Finder information (<c>FXInfo</c>), stored inline. Convert a copy to a span to read it.
/// </summary>
[System.Runtime.CompilerServices.InlineArray(Size)]
public struct ExtendedFinderInfo
{
    /// <summary>
    /// The size of the extended Finder information in bytes.
    /// </summary>
    public const int Size = 16;

    private byte _element0;
}

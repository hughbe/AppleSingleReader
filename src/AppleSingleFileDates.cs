using System.Buffers.Binary;

namespace AppleSingleReader;

/// <summary>
/// The file dates entry of a version 2 file.
/// </summary>
public readonly struct AppleSingleFileDates
{
    /// <summary>
    /// The size of the entry in bytes.
    /// </summary>
    public const int Size = 16;

    /// <summary>
    /// Gets the date the file was created.
    /// </summary>
    public AppleSingleDate Creation { get; }

    /// <summary>
    /// Gets the date the file was last modified.
    /// </summary>
    public AppleSingleDate Modification { get; }

    /// <summary>
    /// Gets the date the file was last backed up.
    /// </summary>
    public AppleSingleDate Backup { get; }

    /// <summary>
    /// Gets the date the file was last opened.
    /// </summary>
    public AppleSingleDate Access { get; }

    /// <summary>
    /// Initializes a new instance of the <see cref="AppleSingleFileDates"/> struct from the entry's 16 bytes.
    /// </summary>
    /// <param name="data">The entry's bytes; at least 16.</param>
    /// <exception cref="ArgumentException">Thrown when <paramref name="data"/> is shorter than 16 bytes.</exception>
    public AppleSingleFileDates(ReadOnlySpan<byte> data)
    {
        if (data.Length < Size)
        {
            throw new ArgumentException($"Data must be at least {Size} bytes in length.", nameof(data));
        }

        Creation = new AppleSingleDate(BinaryPrimitives.ReadInt32BigEndian(data));
        Modification = new AppleSingleDate(BinaryPrimitives.ReadInt32BigEndian(data[4..]));
        Backup = new AppleSingleDate(BinaryPrimitives.ReadInt32BigEndian(data[8..]));
        Access = new AppleSingleDate(BinaryPrimitives.ReadInt32BigEndian(data[12..]));
    }
}

using System.Buffers.Binary;

namespace AppleSingleReader;

/// <summary>
/// An entry descriptor: what an entry holds and where it is in the file.
/// </summary>
public readonly struct AppleSingleEntry
{
    /// <summary>
    /// The size of an entry descriptor in bytes.
    /// </summary>
    public const int Size = 12;

    /// <summary>
    /// Gets what the entry holds.
    /// </summary>
    public AppleSingleEntryId Id { get; }

    /// <summary>
    /// Gets the offset of the entry's data from the start of the file.
    /// </summary>
    public uint Offset { get; }

    /// <summary>
    /// Gets the length of the entry's data in bytes.
    /// </summary>
    public uint Length { get; }

    /// <summary>
    /// Initializes a new instance of the <see cref="AppleSingleEntry"/> struct from its 12 bytes.
    /// </summary>
    /// <param name="data">The descriptor's bytes.</param>
    /// <exception cref="ArgumentException">Thrown when <paramref name="data"/> is not 12 bytes long.</exception>
    public AppleSingleEntry(ReadOnlySpan<byte> data)
    {
        if (data.Length != Size)
        {
            throw new ArgumentException($"Data must be exactly {Size} bytes in length.", nameof(data));
        }

        Id = (AppleSingleEntryId)BinaryPrimitives.ReadUInt32BigEndian(data);
        Offset = BinaryPrimitives.ReadUInt32BigEndian(data[4..]);
        Length = BinaryPrimitives.ReadUInt32BigEndian(data[8..]);
    }
}

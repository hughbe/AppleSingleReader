using System.Buffers.Binary;
using System.Buffers;
using System.Text.Unicode;
using System.Text;
using AppleSingleReader.Utilities;
using MacOSRoman;

namespace AppleSingleReader;

/// <summary>
/// An AppleSingle or AppleDouble file: a header and a list of entries, each holding one part of a Macintosh file
/// (a fork, the name, the dates, the Finder information and so on). The header, the entry list and the small entries are
/// read when the file is opened; the forks and other entries are read from the stream when asked for, so the stream must
/// stay open while the file is used.
/// </summary>
public sealed class AppleSingleFile
{
    // In a macOS AppleDouble file the Finder information entry goes on after its 32 bytes with two bytes of padding
    // and then a block of extended attributes that starts with "ATTR".
    private const int AttributesOffset = AppleSingleFinderInfo.Size + 2;
    private const uint AttributesMagic = 0x41545452;
    private const int AttributesHeaderSize = 36;
    private const int AttributeEntryFixedSize = 11;

    // The longest entry read into memory when the file is opened: the name, comment and other small entries.
    private const int SmallEntryLimit = 64 * 1024;

    private readonly Stream _stream;
    private readonly long _start;
    private readonly AppleSingleEntry[] _entries;

    /// <summary>
    /// Gets the header.
    /// </summary>
    public AppleSingleHeader Header { get; }

    /// <summary>
    /// Gets whether the file is AppleSingle or AppleDouble.
    /// </summary>
    public AppleSingleKind Kind => Header.Kind;

    /// <summary>
    /// Gets the entry descriptors, in the order the file lists them.
    /// </summary>
    public IReadOnlyList<AppleSingleEntry> Entries => _entries;

    /// <summary>
    /// Gets the file's name on the system that created it, or <see langword="null"/> if there is no real name entry.
    /// The name is decoded as UTF-8 if it is valid UTF-8, as macOS writes it, and as Mac OS Roman otherwise, as the
    /// classic Mac OS writes it.
    /// </summary>
    public string? RealName { get; }

    /// <summary>
    /// Gets the Finder's Get Info comment, decoded as <see cref="RealName"/> is, or <see langword="null"/> if there is
    /// none.
    /// </summary>
    public string? Comment { get; }

    /// <summary>
    /// Gets the file dates (version 2), or <see langword="null"/> if there is no file dates entry.
    /// </summary>
    public AppleSingleFileDates? Dates { get; }

    /// <summary>
    /// Gets the Finder information, or <see langword="null"/> if there is no Finder information entry.
    /// </summary>
    public AppleSingleFinderInfo? FinderInfo { get; }

    /// <summary>
    /// Gets the Macintosh file attributes (version 2): bit 0 is locked and bit 1 protected. <see langword="null"/> if
    /// there is no Macintosh file info entry.
    /// </summary>
    public uint? MacintoshAttributes { get; }

    /// <summary>
    /// Gets whether the file is locked, from the Macintosh file attributes.
    /// </summary>
    public bool IsLocked => (MacintoshAttributes & 0x1) != 0;

    /// <summary>
    /// Gets whether the file is copy-protected, from the Macintosh file attributes.
    /// </summary>
    public bool IsProtected => (MacintoshAttributes & 0x2) != 0;

    /// <summary>
    /// Gets the extended attributes macOS stored after the Finder information, empty if there are none.
    /// </summary>
    public IReadOnlyList<ExtendedAttribute> ExtendedAttributes { get; }

    /// <summary>
    /// Initializes a new instance of the <see cref="AppleSingleFile"/> class from a stream positioned at the header.
    /// </summary>
    /// <param name="stream">The stream, which must be readable and seekable and stay open while the file is used.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="stream"/> is null.</exception>
    /// <exception cref="ArgumentException">Thrown when the stream cannot be read or sought, is not AppleSingle or AppleDouble, or is shorter than its entries.</exception>
    public AppleSingleFile(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);
        if (!stream.CanSeek || !stream.CanRead)
        {
            throw new ArgumentException("Stream must be seekable and readable.", nameof(stream));
        }

        _stream = stream;
        _start = stream.Position;
        long length = stream.Length - _start;

        Span<byte> header = stackalloc byte[AppleSingleHeader.Size];
        if (stream.ReadAtLeast(header, header.Length, throwOnEndOfStream: false) < header.Length)
        {
            throw new ArgumentException("Invalid AppleSingle file: the stream ends inside the header.", nameof(stream));
        }

        try
        {
            Header = new AppleSingleHeader(header);
        }
        catch (ArgumentException ex)
        {
            throw new ArgumentException(ex.Message, nameof(stream), ex);
        }

        int descriptorsLength = Header.EntryCount * AppleSingleEntry.Size;
        if (AppleSingleHeader.Size + descriptorsLength > length)
        {
            throw new ArgumentException("Invalid AppleSingle file: the stream ends inside the entry list.", nameof(stream));
        }

        byte[] descriptors = ArrayPool<byte>.Shared.Rent(descriptorsLength);
        try
        {
            stream.ReadExactly(descriptors, 0, descriptorsLength);
            _entries = new AppleSingleEntry[Header.EntryCount];
            for (int i = 0; i < _entries.Length; i++)
            {
                var entry = new AppleSingleEntry(descriptors.AsSpan(i * AppleSingleEntry.Size, AppleSingleEntry.Size));
                if ((long)entry.Offset + entry.Length > length)
                {
                    throw new ArgumentException($"Invalid AppleSingle file: entry {i} ({entry.Id}) runs past the end of the stream.", nameof(stream));
                }

                _entries[i] = entry;
            }
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(descriptors);
        }

        ExtendedAttributes = [];
        foreach (var entry in _entries)
        {
            switch (entry.Id)
            {
                case AppleSingleEntryId.RealName when RealName is null:
                    RealName = DecodeName(ReadSmall(entry));
                    break;
                case AppleSingleEntryId.Comment when Comment is null:
                    Comment = DecodeName(ReadSmall(entry));
                    break;
                case AppleSingleEntryId.FileDates when Dates is null && entry.Length >= AppleSingleFileDates.Size:
                    Dates = new AppleSingleFileDates(ReadSmall(entry));
                    break;
                case AppleSingleEntryId.MacintoshFileInfo when MacintoshAttributes is null && entry.Length >= sizeof(uint):
                    // Apple's format gives this entry 4 bytes; macOS writes 8, the last 4 of them 0.
                    MacintoshAttributes = BinaryPrimitives.ReadUInt32BigEndian(ReadSmall(entry));
                    break;
                case AppleSingleEntryId.FinderInfo when FinderInfo is null && entry.Length >= AppleSingleFinderInfo.Size:
                    byte[] finderInfo = ReadSmall(entry);
                    FinderInfo = new AppleSingleFinderInfo(finderInfo);
                    ExtendedAttributes = ReadAttributes(finderInfo, entry, length);
                    break;
            }
        }
    }

    /// <summary>
    /// Determines whether a stream holds an AppleSingle or AppleDouble file from its current position, as
    /// <see cref="AppleSingleHeader.IsAppleSingleOrDouble"/> decides. The stream's position is left where it was.
    /// </summary>
    /// <param name="stream">The stream, which must be readable and seekable.</param>
    /// <returns><see langword="true"/> if the stream starts with an AppleSingle or AppleDouble header.</returns>
    public static bool IsAppleSingleOrDouble(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);
        long start = stream.Position;
        Span<byte> header = stackalloc byte[AppleSingleHeader.Size];
        int read = stream.ReadAtLeast(header, header.Length, throwOnEndOfStream: false);
        stream.Position = start;
        return read == header.Length && AppleSingleHeader.IsAppleSingleOrDouble(header);
    }

    /// <summary>
    /// Finds the first entry with an ID.
    /// </summary>
    /// <param name="id">The ID.</param>
    /// <param name="entry">The entry, if there is one.</param>
    /// <returns><see langword="true"/> if the file has an entry with that ID.</returns>
    public bool TryGetEntry(AppleSingleEntryId id, out AppleSingleEntry entry)
    {
        foreach (var candidate in _entries)
        {
            if (candidate.Id == id)
            {
                entry = candidate;
                return true;
            }
        }

        entry = default;
        return false;
    }

    /// <summary>
    /// Reads an entry's data.
    /// </summary>
    /// <param name="entry">The entry, from <see cref="Entries"/>.</param>
    /// <returns>The entry's bytes.</returns>
    public byte[] GetEntryData(AppleSingleEntry entry)
    {
        if (entry.Length == 0)
        {
            return [];
        }

        var data = GC.AllocateUninitializedArray<byte>((int)entry.Length);
        _stream.Position = _start + entry.Offset;
        _stream.ReadExactly(data);
        return data;
    }

    /// <summary>
    /// Copies an entry's data to a stream.
    /// </summary>
    /// <param name="entry">The entry, from <see cref="Entries"/>.</param>
    /// <param name="destination">The stream to write to.</param>
    /// <returns>The number of bytes written.</returns>
    public long GetEntryData(AppleSingleEntry entry, Stream destination)
    {
        ArgumentNullException.ThrowIfNull(destination);
        _stream.Position = _start + entry.Offset;
        byte[] buffer = ArrayPool<byte>.Shared.Rent((int)Math.Min(entry.Length, 81920));
        try
        {
            long remaining = entry.Length;
            while (remaining > 0)
            {
                int chunk = (int)Math.Min(remaining, buffer.Length);
                _stream.ReadExactly(buffer, 0, chunk);
                destination.Write(buffer, 0, chunk);
                remaining -= chunk;
            }
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }

        return entry.Length;
    }

    /// <summary>
    /// Reads the data fork, which an AppleDouble file does not hold.
    /// </summary>
    /// <returns>The data fork's bytes; empty if there is no data fork entry.</returns>
    public byte[] GetDataFork() => TryGetEntry(AppleSingleEntryId.DataFork, out var entry) ? GetEntryData(entry) : [];

    /// <summary>
    /// Copies the data fork to a stream.
    /// </summary>
    /// <param name="destination">The stream to write to.</param>
    /// <returns>The number of bytes written; 0 if there is no data fork entry.</returns>
    public long GetDataFork(Stream destination) => TryGetEntry(AppleSingleEntryId.DataFork, out var entry) ? GetEntryData(entry, destination) : 0;

    /// <summary>
    /// Reads the resource fork.
    /// </summary>
    /// <returns>The resource fork's bytes; empty if there is no resource fork entry.</returns>
    public byte[] GetResourceFork() => TryGetEntry(AppleSingleEntryId.ResourceFork, out var entry) ? GetEntryData(entry) : [];

    /// <summary>
    /// Copies the resource fork to a stream.
    /// </summary>
    /// <param name="destination">The stream to write to.</param>
    /// <returns>The number of bytes written; 0 if there is no resource fork entry.</returns>
    public long GetResourceFork(Stream destination) => TryGetEntry(AppleSingleEntryId.ResourceFork, out var entry) ? GetEntryData(entry, destination) : 0;

    /// <summary>
    /// Reads an extended attribute's value.
    /// </summary>
    /// <param name="attribute">The attribute, from <see cref="ExtendedAttributes"/>.</param>
    /// <returns>The value's bytes.</returns>
    public byte[] GetExtendedAttribute(ExtendedAttribute attribute)
    {
        if (attribute.Length == 0)
        {
            return [];
        }

        var data = GC.AllocateUninitializedArray<byte>((int)attribute.Length);
        _stream.Position = _start + attribute.Offset;
        _stream.ReadExactly(data);
        return data;
    }

    private byte[] ReadSmall(AppleSingleEntry entry)
    {
        if (entry.Length > SmallEntryLimit)
        {
            throw new ArgumentException($"Invalid AppleSingle file: the {entry.Id} entry is longer than {SmallEntryLimit} bytes.", "stream");
        }

        return GetEntryData(entry);
    }

    private static string DecodeName(ReadOnlySpan<byte> name)
    {
        if (Ascii.IsValid(name))
        {
            return Encoding.ASCII.GetString(name);
        }

        return Utf8.IsValid(name) ? Encoding.UTF8.GetString(name) : MacRoman.GetString(name);
    }

    // Reads the extended attributes that macOS writes after the Finder information: an "ATTR" header, then for each
    // attribute its value's offset and length, flags, and a NUL-terminated UTF-8 name, padded to four bytes.
    private static ExtendedAttribute[] ReadAttributes(ReadOnlySpan<byte> finderInfo, AppleSingleEntry entry, long fileLength)
    {
        if (finderInfo.Length < AttributesOffset + AttributesHeaderSize
            || BinaryPrimitives.ReadUInt32BigEndian(finderInfo[AttributesOffset..]) != AttributesMagic)
        {
            return [];
        }

        ReadOnlySpan<byte> block = finderInfo[AttributesOffset..];
        int count = BinaryPrimitives.ReadUInt16BigEndian(block[34..]);
        var attributes = new ExtendedAttribute[count];
        int offset = AttributesHeaderSize;
        for (int i = 0; i < count; i++)
        {
            if (offset + AttributeEntryFixedSize > block.Length)
            {
                throw new ArgumentException("Invalid AppleDouble file: the extended attributes run past the Finder information.", "stream");
            }

            uint valueOffset = BinaryPrimitives.ReadUInt32BigEndian(block[offset..]);
            uint valueLength = BinaryPrimitives.ReadUInt32BigEndian(block[(offset + 4)..]);
            ushort flags = BinaryPrimitives.ReadUInt16BigEndian(block[(offset + 8)..]);
            int nameLength = block[offset + 10];
            if (offset + AttributeEntryFixedSize + nameLength > block.Length || (long)valueOffset + valueLength > fileLength)
            {
                throw new ArgumentException("Invalid AppleDouble file: an extended attribute runs past the end of the file.", "stream");
            }

            ReadOnlySpan<byte> name = block.Slice(offset + AttributeEntryFixedSize, nameLength);
            int terminator = name.IndexOf((byte)0);
            attributes[i] = new ExtendedAttribute(Encoding.UTF8.GetString(terminator < 0 ? name : name[..terminator]), valueOffset, valueLength, flags);
            offset = (offset + AttributeEntryFixedSize + nameLength + 3) & ~3;
        }

        return attributes;
    }
}

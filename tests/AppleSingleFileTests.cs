using System.Buffers.Binary;
using System.Text;

namespace AppleSingleReader.Tests;

public class AppleSingleFileTests
{
    // The files the samples were made from: name, type, creator, Finder flags, creation and modification dates (UTC;
    // the dates were set in UK time, so summer dates are an hour earlier), and whether the file is locked. AppleSingle samples were made with macOS's `applesingle encode` and AppleDouble
    // samples with `ditto -c -k --sequesterRsrc`. The forks are in Samples/Expected.
    public static TheoryData<string, string, string, FinderFlags, DateTime, DateTime, bool> Sources() => new()
    {
        { "Expenses", "XLBN", "XCEL", FinderFlags.None, new(1985, 6, 14, 8, 30, 0), new(1985, 7, 1, 16, 45, 12), false },
        { "Résumé ƒ", "TEXT", "ttxt", FinderFlags.HasBundle, new(1984, 1, 24, 8, 0, 0), new(1999, 12, 31, 23, 59, 59), true },
        { "Resource Only", "rsrc", "RSED", FinderFlags.IsInvisible, new(1990, 9, 9, 9, 10, 10), new(1990, 9, 9, 9, 10, 10), false },
        { "Runs", "BINA", "????", FinderFlags.None, new(2003, 3, 3, 3, 3, 3), new(2004, 4, 4, 3, 4, 4), false },
        { "Empty", "TEXT", "MPS ", FinderFlags.None, new(1988, 2, 29, 12, 0, 0), new(1988, 2, 29, 12, 0, 1), false },
    };

    private static byte[] Expected(string source, string fork) => File.ReadAllBytes(Path.Combine("Samples", "Expected", $"{source}.{fork}"));

    [Theory]
    [MemberData(nameof(Sources))]
    public void Ctor_AppleSingle_ReadsTheFileAsEncoded(string source, string type, string creator, FinderFlags flags, DateTime created, DateTime modified, bool locked)
    {
        using var stream = File.OpenRead(Path.Combine("Samples", source + ".as"));
        var file = new AppleSingleFile(stream);

        Assert.Equal(AppleSingleKind.AppleSingle, file.Kind);
        Assert.Equal(AppleSingleHeader.Version2, file.Header.Version);
        Assert.Equal("", file.Header.HomeFileSystem);
        Assert.Equal(source, file.RealName);
        Assert.Null(file.Comment);
        Assert.NotNull(file.FinderInfo);
        var finderInfo = file.FinderInfo.Value;
        Assert.Equal(type, finderInfo.FileType.ToString());
        Assert.Equal(creator, finderInfo.Creator.ToString());
        Assert.Equal(flags, finderInfo.FinderFlags);
        Assert.NotNull(file.Dates);
        Assert.Equal(DateTime.SpecifyKind(created, DateTimeKind.Utc), file.Dates.Value.Creation.ToDateTime());
        Assert.Equal(DateTime.SpecifyKind(modified, DateTimeKind.Utc), file.Dates.Value.Modification.ToDateTime());
        Assert.Equal(locked, file.IsLocked);
        Assert.False(file.IsProtected);
        Assert.Equal(Expected(source, "data"), file.GetDataFork());
        Assert.Equal(Expected(source, "rsrc"), file.GetResourceFork());
        Assert.Empty(file.ExtendedAttributes);
    }

    [Theory]
    [MemberData(nameof(Sources))]
    public void Ctor_AppleDouble_ReadsTheFileAsEncoded(string source, string type, string creator, FinderFlags flags, DateTime created, DateTime modified, bool locked)
    {
        _ = created;
        _ = modified;
        _ = locked;
        using var stream = File.OpenRead(Path.Combine("Samples", source + ".appledouble"));
        var file = new AppleSingleFile(stream);

        Assert.Equal(AppleSingleKind.AppleDouble, file.Kind);
        Assert.Equal(AppleSingleHeader.Version2, file.Header.Version);
        Assert.Equal("Mac OS X", file.Header.HomeFileSystem);
        Assert.Equal(2, file.Entries.Count);
        Assert.Null(file.RealName);
        Assert.Null(file.Dates);
        Assert.Null(file.MacintoshAttributes);
        var finderInfo = file.FinderInfo!.Value;
        Assert.Equal(type, finderInfo.FileType.ToString());
        Assert.Equal(creator, finderInfo.Creator.ToString());
        Assert.Equal(flags, finderInfo.FinderFlags);
        Assert.Empty(file.GetDataFork());
        Assert.Equal(Expected(source, "rsrc"), file.GetResourceFork());

        // ditto stored the provenance attribute macOS gives every file; the samples have its ID set to 0.
        var attribute = Assert.Single(file.ExtendedAttributes);
        Assert.Equal("com.apple.provenance", attribute.Name);
        Assert.Equal([1, 2, 0, 0, 0, 0, 0, 0, 0, 0, 0], file.GetExtendedAttribute(attribute));
    }

    [Fact]
    public void Entries_AppleSingle_ListsThemInOrder()
    {
        using var stream = File.OpenRead(Path.Combine("Samples", "Résumé ƒ.as"));
        var file = new AppleSingleFile(stream);
        Assert.Equal(
            [AppleSingleEntryId.RealName, AppleSingleEntryId.FileDates, AppleSingleEntryId.FinderInfo, AppleSingleEntryId.MacintoshFileInfo, AppleSingleEntryId.DataFork, AppleSingleEntryId.ResourceFork],
            file.Entries.Select(entry => entry.Id));
        Assert.True(file.TryGetEntry(AppleSingleEntryId.RealName, out var name));
        Assert.Equal(Encoding.UTF8.GetBytes("Résumé ƒ"), file.GetEntryData(name));
        Assert.False(file.TryGetEntry(AppleSingleEntryId.Comment, out _));
    }

    [Fact]
    public void GetForks_ToStream_CopiesTheSameBytes()
    {
        using var stream = File.OpenRead(Path.Combine("Samples", "Résumé ƒ.as"));
        var file = new AppleSingleFile(stream);
        using var data = new MemoryStream();
        using var resource = new MemoryStream();
        Assert.Equal(40, file.GetDataFork(data));
        Assert.Equal(1854, file.GetResourceFork(resource));
        Assert.Equal(Expected("Résumé ƒ", "data"), data.ToArray());
        Assert.Equal(Expected("Résumé ƒ", "rsrc"), resource.ToArray());
    }

    // Builds a version 1 AppleSingle file as the classic Mac OS wrote one: a Macintosh home file system, a name and
    // comment in Mac OS Roman, the version 1 file info entry, an entry ID Apple does not define, and the data fork.
    private static byte[] Version1File()
    {
        byte[] name = [0x52, 0x8E, 0x73, 0x75, 0x6D, 0x8E, 0x20, 0xC4];
        byte[] comment = Encoding.ASCII.GetBytes("Quarterly figures");
        byte[] fileInfo = new byte[16];
        byte[] other = [1, 2, 3];
        byte[] data = Encoding.ASCII.GetBytes("Hello\r");
        (uint Id, byte[] Data)[] entries = [(3, name), (4, comment), (7, fileInfo), (0x80000001, other), (1, data)];

        var file = new List<byte>();
        void UInt32(uint value)
        {
            byte[] word = new byte[sizeof(uint)];
            BinaryPrimitives.WriteUInt32BigEndian(word, value);
            file.AddRange(word);
        }

        UInt32(0x00051600);
        UInt32(0x00010000);
        file.AddRange(Encoding.ASCII.GetBytes("Macintosh       "));
        file.Add(0);
        file.Add((byte)entries.Length);
        uint offset = (uint)(26 + 12 * entries.Length);
        foreach (var (id, bytes) in entries)
        {
            UInt32(id);
            UInt32(offset);
            UInt32((uint)bytes.Length);
            offset += (uint)bytes.Length;
        }

        foreach (var (_, bytes) in entries)
        {
            file.AddRange(bytes);
        }

        return [.. file];
    }

    [Fact]
    public void Ctor_Version1_ReadsMacRomanNamesAndOtherEntries()
    {
        var file = new AppleSingleFile(new MemoryStream(Version1File()));
        Assert.Equal(AppleSingleHeader.Version1, file.Header.Version);
        Assert.Equal("Macintosh", file.Header.HomeFileSystem);
        Assert.Equal("Résumé ƒ", file.RealName);
        Assert.Equal("Quarterly figures", file.Comment);
        Assert.Null(file.Dates);
        Assert.Null(file.FinderInfo);
        Assert.Equal(5, file.Entries.Count);
        Assert.Equal((AppleSingleEntryId)0x80000001, file.Entries[3].Id);
        Assert.Equal([1, 2, 3], file.GetEntryData(file.Entries[3]));
        Assert.True(file.TryGetEntry(AppleSingleEntryId.FileInfo, out var fileInfo));
        Assert.Equal(16u, fileInfo.Length);
        Assert.Equal("Hello\r"u8.ToArray(), file.GetDataFork());
        Assert.Empty(file.GetResourceFork());
    }

    [Fact]
    public void Date_Unknown_HasNoDateTime()
    {
        var date = new AppleSingleDate(AppleSingleDate.Unknown);
        Assert.False(date.IsKnown);
        Assert.Null(date.ToDateTime());
        Assert.Equal(new DateTime(2000, 1, 1, 0, 0, 0, DateTimeKind.Utc), new AppleSingleDate(0).ToDateTime());
    }

    public static TheoryData<string, bool> Recognised() => new()
    {
        { "Expenses.as", true },
        { "Résumé ƒ.appledouble", true },
        { "Expected/Expenses.data", false },
        { "Expected/Résumé ƒ.rsrc", false },
    };

    [Theory]
    [MemberData(nameof(Recognised))]
    public void IsAppleSingleOrDouble_Samples(string sample, bool expected)
    {
        byte[] bytes = File.ReadAllBytes(Path.Combine("Samples", sample));
        Assert.Equal(expected, AppleSingleHeader.IsAppleSingleOrDouble(bytes));
        using var stream = new MemoryStream(bytes);
        Assert.Equal(expected, AppleSingleFile.IsAppleSingleOrDouble(stream));
        Assert.Equal(0, stream.Position);
    }

    [Fact]
    public void Ctor_UnknownVersion_Throws()
    {
        byte[] bytes = File.ReadAllBytes(Path.Combine("Samples", "Runs.as"));
        bytes[5] = 3;
        Assert.False(AppleSingleHeader.IsAppleSingleOrDouble(bytes));
        Assert.Throws<ArgumentException>("stream", () => new AppleSingleFile(new MemoryStream(bytes)));
    }

    [Fact]
    public void Ctor_EntryPastTheEnd_Throws()
    {
        byte[] bytes = File.ReadAllBytes(Path.Combine("Samples", "Résumé ƒ.as"));
        Assert.Throws<ArgumentException>("stream", () => new AppleSingleFile(new MemoryStream(bytes[..^10])));
        Assert.Throws<ArgumentException>("stream", () => new AppleSingleFile(new MemoryStream(bytes[..40])));
        Assert.Throws<ArgumentException>("stream", () => new AppleSingleFile(new MemoryStream(bytes[..10])));
    }

    [Fact]
    public void Ctor_NullStream_Throws()
    {
        Assert.Throws<ArgumentNullException>("stream", () => new AppleSingleFile(null!));
    }

    [Fact]
    public void Ctor_DamagedFiles_ReadOrThrowArgumentException()
    {
        // Stable seed, so a failure reproduces.
        var random = new Random(19900101);
        string[] samples = [.. Directory.GetFiles("Samples", "*.as"), .. Directory.GetFiles("Samples", "*.appledouble")];
        for (int i = 0; i < 20_000; i++)
        {
            byte[] bytes = File.ReadAllBytes(samples[random.Next(samples.Length)]);
            int changes = random.Next(1, 6);
            for (int c = 0; c < changes; c++)
            {
                // Mostly the header, the entry list and the Finder information with its attributes.
                bytes[random.Next(Math.Min(bytes.Length, 260))] = (byte)random.Next(256);
            }

            try
            {
                var file = new AppleSingleFile(new MemoryStream(bytes));
                _ = file.GetDataFork();
                _ = file.GetResourceFork();
                foreach (var entry in file.Entries)
                {
                    _ = file.GetEntryData(entry);
                }

                foreach (var attribute in file.ExtendedAttributes)
                {
                    _ = file.GetExtendedAttribute(attribute);
                }
            }
            catch (ArgumentException)
            {
            }
        }
    }
}

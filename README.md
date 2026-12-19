# AppleSingleReader

A lightweight .NET library for reading AppleSingle and AppleDouble files. Both formats store a Macintosh file's parts
(its data fork, resource fork, name, dates, Finder information and so on) as a list of entries, so that the file can
be kept on a system without forks. AppleSingle puts everything in one file. AppleDouble keeps the data fork as an
ordinary file and puts the rest in a second file; macOS writes these as the `._` files it leaves on FAT and network
volumes and in zip archives.

## Features

- Reads AppleSingle and AppleDouble, versions 1 and 2
- Reads the real name and comment, decoding UTF-8 as macOS writes it and Mac OS Roman as the classic Mac OS writes it
- Reads the file dates, the Finder information (type, creator, flags, icon position) and the locked and protected
  attributes
- Reads the extended attributes macOS stores in `._` files, such as `com.apple.quarantine`
- Lists every entry, including IDs Apple does not define, and reads any of them
- Reads the forks on demand, as byte arrays or by copying them to a stream
- Tells AppleSingle and AppleDouble from other data without throwing
- Decodes Mac OS Roman with [MacOSRoman](https://github.com/hughbe/MacOSRoman), and gives the file type and creator
  as a `FourCharCode` from [MacTypes](https://github.com/hughbe/MacTypes)

## Installation

```sh
dotnet add package AppleSingleReader
```

## Usage

### Reading an AppleSingle file

```csharp
using AppleSingleReader;

using var stream = File.OpenRead("Expenses.as");
var file = new AppleSingleFile(stream);

Console.WriteLine($"Kind: {file.Kind}");
Console.WriteLine($"Name: {file.RealName}");
if (file.FinderInfo is { } info)
{
    Console.WriteLine($"Type: {info.FileType}, creator: {info.Creator}");
}

if (file.Dates is { } dates)
{
    Console.WriteLine($"Modified: {dates.Modification.ToDateTime()}");
}

byte[] data = file.GetDataFork();
byte[] resources = file.GetResourceFork();
```

### Reading a macOS `._` file

```csharp
using var stream = File.OpenRead("__MACOSX/Documents/._Expenses");
var file = new AppleSingleFile(stream);

// The data fork is the file without "._"; this file holds the resource fork and Finder information.
byte[] resources = file.GetResourceFork();

foreach (ExtendedAttribute attribute in file.ExtendedAttributes)
{
    byte[] value = file.GetExtendedAttribute(attribute);
    Console.WriteLine($"{attribute.Name}: {value.Length} bytes");
}
```

### Reading any entry

```csharp
foreach (AppleSingleEntry entry in file.Entries)
{
    Console.WriteLine($"{entry.Id}: {entry.Length} bytes at {entry.Offset}");
}

if (file.TryGetEntry(AppleSingleEntryId.ProDosFileInfo, out var proDos))
{
    byte[] bytes = file.GetEntryData(proDos);
}
```

## API overview

### AppleSingleFile

| Member | Description |
|--------|-------------|
| `AppleSingleFile(Stream)` | Reads the header, the entry list and the small entries. The stream must be seekable and stay open. |
| `Header`, `Kind` | The header, and whether the file is AppleSingle or AppleDouble. |
| `Entries` | The entry descriptors, in the file's order. |
| `RealName`, `Comment` | The name and Get Info comment, or `null`. |
| `Dates` | The creation, modification, backup and access dates (version 2), or `null`. |
| `FinderInfo` | The Finder information, or `null`. |
| `MacintoshAttributes`, `IsLocked`, `IsProtected` | The Macintosh file attributes (version 2). |
| `ExtendedAttributes`, `GetExtendedAttribute` | The extended attributes macOS stores after the Finder information. |
| `TryGetEntry`, `GetEntryData` | Find and read any entry. |
| `GetDataFork`, `GetResourceFork` | The forks, empty if the file has no such entry. |
| `IsAppleSingleOrDouble(Stream)` | Whether the stream starts with an AppleSingle or AppleDouble header. |

### Format

The header is 26 bytes:

| Offset | Size | Field | Description |
|-------:|-----:|-------|-------------|
| 0 | 4 | Magic number | `0x00051600` for AppleSingle, `0x00051607` for AppleDouble. |
| 4 | 4 | Version | `0x00010000` or `0x00020000`. |
| 8 | 16 | Home file system | Version 1 names the file system (`Macintosh`, `ProDOS`, `MS-DOS`, `Unix`, `VAX VMS`). Version 2 leaves it 0, but macOS writes `Mac OS X`. |
| 24 | 2 | Entry count | |

Each entry descriptor that follows is 12 bytes: the entry ID, the offset of its data from the start of the file and its
length.

| ID | Entry | Description |
|---:|-------|-------------|
| 1 | Data fork | |
| 2 | Resource fork | |
| 3 | Real name | |
| 4 | Comment | |
| 5 | Black and white icon | |
| 6 | Colour icon | |
| 7 | File info | Version 1: dates and attributes, laid out for the home file system. |
| 8 | File dates | Version 2: creation, modification, backup and access, as signed seconds since 1 January 2000 UTC; `0x80000000` is unknown. |
| 9 | Finder info | `FInfo` and `FXInfo`, 16 bytes each. |
| 10 | Macintosh file info | Version 2: bit 0 locked, bit 1 protected. Apple gives it 4 bytes; macOS writes 8. |
| 11 | ProDOS file info | Version 2. |
| 12 | MS-DOS file info | Version 2. |
| 13 | Short name | Version 2. |
| 14 | AFP file info | Version 2. |
| 15 | Directory ID | Version 2. |

In a `._` file, macOS makes the Finder info entry longer than 32 bytes. After two bytes of padding comes a block that
starts with `ATTR` and lists the file's extended attributes: each has its value's offset from the start of the file, its
length, flags and a NUL-terminated UTF-8 name, padded to four bytes.

## Building

```sh
dotnet build
dotnet test
```

## Dumper CLI

```sh
dotnet run --project dumper -- info Expenses.as
dotnet run --project dumper -- extract ._Expenses -o out
```

`info` shows the header, the named entries, the entry list and the extended attributes. `extract` writes the data fork
and the resource fork, the latter with `.rsrc` added to the name.

## Benchmarks

```sh
dotnet run --project benchmarks -c Release
```

Results on an Apple M4 with .NET 10, measured while the machine was heavily loaded (load average above 40), so an idle
machine runs faster:

| Benchmark | Mean | Allocated |
|-----------|-----:|----------:|
| Open an AppleSingle file with 6 entries | 325 ns | 456 B |
| Open a `._` file | 244 ns | 496 B |
| Parse header | 42 ns | 0 B |
| Read a 1,854-byte resource fork | 203 ns | 1,880 B |

## Tests

The `.as` samples in `tests/Samples` were made with macOS's `applesingle encode` and the `.appledouble` samples are the
`._` files `ditto -c -k --sequesterRsrc` put in a zip archive, from five files whose type, creator, Finder flags, dates
and forks were set with `SetFile`. `Expected` holds the forks they were made from. The `._` files hold the
`com.apple.provenance` attribute macOS gives every file, with its ID set to 0. A version 1 file with Mac OS Roman names
is built in the tests.

## Requirements

- .NET 10.0 or later

## Releasing

Pushing a version tag such as `v1.0.1` runs `.github/workflows/release.yml`. It builds and tests the library, packs
it with the tag's version, and publishes the package and its symbols to NuGet with Trusted Publishing, so no API key
is stored. It needs a Trusted Publishing policy on nuget.org for this repository and `release.yml`, and the
repository secret `NUGET_USER` set to the nuget.org account name.

```bash
git tag v1.0.1
git push origin v1.0.1
```

## License

MIT License. See [LICENSE](LICENSE) for details.

Copyright (c) 2026 Hugh Bellamy

## About AppleSingle and AppleDouble

Apple defined both formats for A/UX, its Unix for the Macintosh, and published version 1 in 1990. Version 2 followed in
1994 and is described in RFC 1740, which also uses AppleDouble to send Mac files by MIME email.

## Related projects

- [MacBinaryReader](https://github.com/hughbe/MacBinaryReader): MacBinary I, II and III files
- [BinHexReader](https://github.com/hughbe/BinHexReader): BinHex 4.0 (`.hqx`) files
- [ResourceForkReader](https://github.com/hughbe/ResourceForkReader): Macintosh resource forks
- [HfsReader](https://github.com/hughbe/HfsReader): HFS volumes

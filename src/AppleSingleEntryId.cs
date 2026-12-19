namespace AppleSingleReader;

/// <summary>
/// What an entry of an AppleSingle or AppleDouble file holds. Apple defines IDs 1 to 15 and reserves 0; other IDs are
/// free for other uses.
/// </summary>
public enum AppleSingleEntryId : uint
{
    /// <summary>The data fork.</summary>
    DataFork = 1,

    /// <summary>The resource fork.</summary>
    ResourceFork = 2,

    /// <summary>The file's name on the system that created it.</summary>
    RealName = 3,

    /// <summary>The Finder's Get Info comment.</summary>
    Comment = 4,

    /// <summary>A black and white icon.</summary>
    BlackAndWhiteIcon = 5,

    /// <summary>A colour icon.</summary>
    ColorIcon = 6,

    /// <summary>Version 1 only: dates and attributes, laid out for the home file system.</summary>
    FileInfo = 7,

    /// <summary>Version 2: the creation, modification, backup and access dates.</summary>
    FileDates = 8,

    /// <summary>The Finder information: 16 bytes of <c>FInfo</c> and 16 of <c>FXInfo</c>.</summary>
    FinderInfo = 9,

    /// <summary>Version 2: the Macintosh file attributes (locked, protected).</summary>
    MacintoshFileInfo = 10,

    /// <summary>Version 2: the ProDOS access, file type and auxiliary type.</summary>
    ProDosFileInfo = 11,

    /// <summary>Version 2: the MS-DOS attributes.</summary>
    MsDosFileInfo = 12,

    /// <summary>Version 2: the AFP short name.</summary>
    ShortName = 13,

    /// <summary>Version 2: the AFP file information.</summary>
    AfpFileInfo = 14,

    /// <summary>Version 2: the AFP directory ID.</summary>
    DirectoryId = 15,
}

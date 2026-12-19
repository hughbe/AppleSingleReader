namespace AppleSingleReader;

/// <summary>
/// Whether a file is AppleSingle or AppleDouble, from its magic number.
/// </summary>
public enum AppleSingleKind : uint
{
    /// <summary>AppleSingle: one file that holds the data fork as well as everything else.</summary>
    AppleSingle = 0x00051600,

    /// <summary>AppleDouble: the header file of a pair, which holds everything but the data fork. The data fork is a
    /// separate file, and on macOS the header file has the same name with <c>._</c> in front.</summary>
    AppleDouble = 0x00051607,
}

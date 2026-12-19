namespace AppleSingleReader;

/// <summary>
/// An extended attribute that macOS stored in an AppleDouble file, after the Finder information.
/// </summary>
/// <param name="Name">The attribute's name, such as <c>com.apple.quarantine</c>.</param>
/// <param name="Offset">The offset of the attribute's value from the start of the file.</param>
/// <param name="Length">The length of the value in bytes.</param>
/// <param name="Flags">The attribute's flags.</param>
public readonly record struct ExtendedAttribute(string Name, uint Offset, uint Length, ushort Flags);

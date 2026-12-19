namespace AppleSingleReader;

/// <summary>
/// A date in a version 2 file: signed seconds since 1 January 2000, 00:00 UTC, with <see cref="Unknown"/> for a date
/// that is not known.
/// </summary>
/// <param name="value">The seconds since 1 January 2000.</param>
public readonly struct AppleSingleDate(int value) : IEquatable<AppleSingleDate>
{
    /// <summary>
    /// The value of a date that is not known.
    /// </summary>
    public const int Unknown = int.MinValue;

    private static readonly DateTime s_epoch = new(2000, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    /// <summary>
    /// Gets the seconds since 1 January 2000, 00:00 UTC.
    /// </summary>
    public int Value { get; } = value;

    /// <summary>
    /// Gets whether the date is known.
    /// </summary>
    public bool IsKnown => Value != Unknown;

    /// <summary>
    /// Converts the date to a UTC <see cref="DateTime"/>.
    /// </summary>
    /// <returns>The date, or <see langword="null"/> if it is not known.</returns>
    public DateTime? ToDateTime() => IsKnown ? s_epoch.AddSeconds(Value) : null;

    /// <inheritdoc/>
    public bool Equals(AppleSingleDate other) => Value == other.Value;

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is AppleSingleDate other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => Value;

    /// <inheritdoc/>
    public override string ToString() => ToDateTime()?.ToString("u") ?? "unknown";

    /// <summary>
    /// Determines whether two dates are equal.
    /// </summary>
    public static bool operator ==(AppleSingleDate left, AppleSingleDate right) => left.Equals(right);

    /// <summary>
    /// Determines whether two dates are not equal.
    /// </summary>
    public static bool operator !=(AppleSingleDate left, AppleSingleDate right) => !left.Equals(right);
}

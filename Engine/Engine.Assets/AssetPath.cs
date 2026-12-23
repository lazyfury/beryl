namespace Engine.Assets;

/// <summary>
/// Validated content-relative asset path. Separators are normalized to forward slashes;
/// absolute/rooted paths, empty segments, and <c>.</c>/<c>..</c> segments are rejected.
/// </summary>
public readonly struct AssetPath : IEquatable<AssetPath>
{
    private readonly string? _value;

    private AssetPath(string value)
    {
        _value = value;
    }

    /// <summary>Gets the normalized relative path using forward slashes.</summary>
    /// <exception cref="InvalidOperationException">Thrown when this instance is the default value.</exception>
    public string Value => _value ?? throw new InvalidOperationException("The asset path has not been initialized.");

    /// <summary>Gets whether this instance holds a validated path.</summary>
    public bool IsValid => _value is not null;

    /// <summary>Parses and validates a content-relative asset path.</summary>
    /// <param name="path">Path relative to the asset content root.</param>
    /// <returns>The normalized asset path.</returns>
    /// <exception cref="ArgumentException">
    /// Thrown when <paramref name="path"/> is null, empty, rooted/absolute, or contains empty,
    /// <c>.</c>, or <c>..</c> segments.
    /// </exception>
    public static AssetPath Parse(string path)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);

        if (string.IsNullOrWhiteSpace(path))
        {
            throw new ArgumentException("Asset path must not be whitespace.", nameof(path));
        }

        foreach (var character in path)
        {
            if (character < 0x20 || character == ':' || character == '\0')
            {
                throw new ArgumentException(
                    $"Asset path '{path}' contains an invalid control or reserved character.",
                    nameof(path));
            }
        }

        var normalized = path.Replace('\\', '/');

        if (normalized.StartsWith('/') || Path.IsPathRooted(path) || (normalized.Length >= 2 && normalized[1] == ':'))
        {
            throw new ArgumentException($"Asset path '{path}' must be relative to the content root.", nameof(path));
        }

        var segments = normalized.Split('/');
        foreach (var segment in segments)
        {
            if (segment.Length == 0 || segment == "." || segment == "..")
            {
                throw new ArgumentException(
                    $"Asset path '{path}' must not contain empty, '.' or '..' segments.",
                    nameof(path));
            }

            if (IsReservedDeviceName(segment))
            {
                throw new ArgumentException(
                    $"Asset path '{path}' contains a reserved device name segment '{segment}'.",
                    nameof(path));
            }
        }

        return new AssetPath(string.Join('/', segments));
    }

    private static bool IsReservedDeviceName(string segment)
    {
        var name = segment;
        var dotIndex = name.IndexOf('.');
        if (dotIndex >= 0)
        {
            name = name[..dotIndex];
        }

        if (name.EndsWith(' ') || name.EndsWith('.'))
        {
            name = name.TrimEnd(' ', '.');
        }

        if (name.Equals("CON", StringComparison.OrdinalIgnoreCase) ||
            name.Equals("PRN", StringComparison.OrdinalIgnoreCase) ||
            name.Equals("AUX", StringComparison.OrdinalIgnoreCase) ||
            name.Equals("NUL", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (name.Length == 4 &&
            (name.StartsWith("COM", StringComparison.OrdinalIgnoreCase) ||
             name.StartsWith("LPT", StringComparison.OrdinalIgnoreCase)) &&
            name[3] is >= '1' and <= '9')
        {
            return true;
        }

        return false;
    }

    /// <inheritdoc />
    public bool Equals(AssetPath other) => string.Equals(_value, other._value, StringComparison.Ordinal);

    /// <inheritdoc />
    public override bool Equals(object? obj) => obj is AssetPath other && Equals(other);

    /// <inheritdoc />
    public override int GetHashCode() => _value is null ? 0 : StringComparer.Ordinal.GetHashCode(_value);

    /// <summary>Returns the normalized path.</summary>
    public override string ToString() => _value ?? string.Empty;

    /// <summary>Compares two asset paths for ordinal equality.</summary>
    public static bool operator ==(AssetPath left, AssetPath right) => left.Equals(right);

    /// <summary>Compares two asset paths for ordinal inequality.</summary>
    public static bool operator !=(AssetPath left, AssetPath right) => !left.Equals(right);
}

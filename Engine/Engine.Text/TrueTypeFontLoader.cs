using Engine.Assets;

namespace Engine.Text;

/// <summary>
/// Loads TrueType/OpenType font files into <see cref="FontFace"/> instances. Errors are reported as
/// <see cref="AssetLoadException"/> with path context.
/// </summary>
public sealed class TrueTypeFontLoader(AssetLoadLimits? limits = null) : IAssetLoader<FontFace>
{
    private readonly AssetLoadLimits _limits = limits ?? AssetLoadLimits.Default;

    /// <summary>Loads a font from a file path.</summary>
    /// <param name="fullPath">Resolved absolute path to the TTF/OTF font file.</param>
    /// <returns>The loaded font face.</returns>
    /// <exception cref="ArgumentException">Thrown when <paramref name="fullPath"/> is null or empty.</exception>
    /// <exception cref="AssetLoadException">Thrown when the file is too large, cannot be read, or cannot be parsed.</exception>
    public FontFace Load(string fullPath)
    {
        ArgumentException.ThrowIfNullOrEmpty(fullPath);

        byte[] bytes;

        try
        {
            var info = new FileInfo(fullPath);
            if (info.Exists && info.Length > _limits.MaxFileBytes)
            {
                throw new AssetLoadException(
                    $"Font file '{fullPath}' is {info.Length} bytes, exceeding the limit of {_limits.MaxFileBytes} bytes.");
            }

            bytes = File.ReadAllBytes(fullPath);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            throw new AssetLoadException($"Failed to read font file '{fullPath}': {exception.Message}", exception);
        }

        return LoadBytes(bytes, fullPath, _limits);
    }

    /// <summary>Loads a font from an in-memory font byte buffer.</summary>
    /// <param name="data">TTF/OTF bytes.</param>
    /// <param name="limits">Optional resource limits; defaults to <see cref="AssetLoadLimits.Default"/>.</param>
    /// <returns>The loaded font face.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="data"/> is null.</exception>
    /// <exception cref="AssetLoadException">Thrown when the data is too large or cannot be parsed.</exception>
    public static FontFace LoadFromMemory(byte[] data, AssetLoadLimits? limits = null)
    {
        ArgumentNullException.ThrowIfNull(data);
        return LoadBytes(data, "<memory>", limits ?? AssetLoadLimits.Default);
    }

    private static FontFace LoadBytes(byte[] bytes, string source, AssetLoadLimits limits)
    {
        if (bytes.Length > limits.MaxFileBytes)
        {
            throw new AssetLoadException(
                $"Font data from {source} is {bytes.Length} bytes, exceeding the limit of {limits.MaxFileBytes} bytes.");
        }

        try
        {
            return FontFace.Create(bytes);
        }
        catch (AssetLoadException exception)
        {
            throw new AssetLoadException($"Failed to load font file '{source}': {exception.Message}", exception);
        }
    }
}

using Engine.Assets;

namespace Engine.Text;

/// <summary>
/// Loads TrueType/OpenType font files into <see cref="FontFace"/> instances. Errors are reported as
/// <see cref="AssetLoadException"/> with path context.
/// </summary>
public sealed class TrueTypeFontLoader : IAssetLoader<FontFace>
{
    /// <summary>Loads a font from a file path.</summary>
    /// <param name="fullPath">Resolved absolute path to a TTF/OTF font file.</param>
    /// <returns>The loaded font face.</returns>
    /// <exception cref="ArgumentException">Thrown when <paramref name="fullPath"/> is null or empty.</exception>
    /// <exception cref="AssetLoadException">Thrown when the file cannot be read or parsed.</exception>
    public FontFace Load(string fullPath)
    {
        ArgumentException.ThrowIfNullOrEmpty(fullPath);

        byte[] bytes;

        try
        {
            bytes = File.ReadAllBytes(fullPath);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            throw new AssetLoadException($"Failed to read font file '{fullPath}': {exception.Message}", exception);
        }

        try
        {
            return FontFace.Create(bytes);
        }
        catch (AssetLoadException exception)
        {
            throw new AssetLoadException($"Failed to load font file '{fullPath}': {exception.Message}", exception);
        }
    }

    /// <summary>Loads a font from an in-memory font byte buffer.</summary>
    /// <param name="data">TTF/OTF bytes.</param>
    /// <returns>The loaded font face.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="data"/> is null.</exception>
    /// <exception cref="AssetLoadException">Thrown when the data cannot be parsed.</exception>
    public static FontFace LoadFromMemory(byte[] data)
    {
        ArgumentNullException.ThrowIfNull(data);
        return FontFace.Create(data);
    }
}

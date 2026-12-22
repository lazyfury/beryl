using StbImageSharp;

namespace Engine.Assets;

/// <summary>
/// Decodes image files into RGBA8 pixel data using StbImageSharp.
/// This is a minimal Phase 2B loader; asset handles, caching and packs arrive with Engine.Assets later.
/// </summary>
public static class ImageLoader
{
    /// <summary>Loads and decodes an image file from disk.</summary>
    /// <param name="path">Path to the image file (PNG, JPEG, BMP, ... supported by StbImageSharp).</param>
    /// <returns>The decoded image data.</returns>
    /// <exception cref="ArgumentException">Thrown when <paramref name="path"/> is null or empty.</exception>
    /// <exception cref="AssetLoadException">Thrown when the file cannot be read or decoded.</exception>
    public static ImageData Load(string path)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);

        byte[] bytes;
        try
        {
            bytes = File.ReadAllBytes(path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            throw new AssetLoadException($"Failed to read image file '{path}': {exception.Message}", exception);
        }

        return Decode(bytes, path);
    }

    /// <summary>Decodes an image from an in-memory buffer.</summary>
    /// <param name="data">Encoded image bytes.</param>
    /// <returns>The decoded image data.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="data"/> is <see langword="null"/>.</exception>
    /// <exception cref="AssetLoadException">Thrown when the data cannot be decoded.</exception>
    public static ImageData LoadFromMemory(byte[] data)
    {
        ArgumentNullException.ThrowIfNull(data);
        return Decode(data, "<memory>");
    }

    private static ImageData Decode(byte[] data, string source)
    {
        ImageResult? result;

        try
        {
            result = ImageResult.FromMemory(data, ColorComponents.RedGreenBlueAlpha);
        }
        catch (Exception exception)
        {
            throw new AssetLoadException($"Failed to decode image from {source}: {exception.Message}", exception);
        }

        if (result?.Data is null || result.Width <= 0 || result.Height <= 0)
        {
            throw new AssetLoadException($"Failed to decode image from {source}: unsupported or invalid image data.");
        }

        return new ImageData(result.Width, result.Height, result.Data);
    }
}

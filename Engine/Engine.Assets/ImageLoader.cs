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
    /// <param name="limits">Optional resource limits; defaults to <see cref="AssetLoadLimits.Default"/>.</param>
    /// <returns>The decoded image data.</returns>
    /// <exception cref="ArgumentException">Thrown when <paramref name="path"/> is null or empty.</exception>
    /// <exception cref="AssetLoadException">Thrown when the file is too large, cannot be read, exceeds limits, or cannot be decoded.</exception>
    public static ImageData Load(string path, AssetLoadLimits? limits = null)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        var effectiveLimits = limits ?? AssetLoadLimits.Default;

        byte[] bytes;
        try
        {
            var info = new FileInfo(path);
            if (info.Exists && info.Length > effectiveLimits.MaxFileBytes)
            {
                throw new AssetLoadException(
                    $"Image file '{path}' is {info.Length} bytes, exceeding the limit of {effectiveLimits.MaxFileBytes} bytes.");
            }

            bytes = File.ReadAllBytes(path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            throw new AssetLoadException($"Failed to read image file '{path}': {exception.Message}", exception);
        }

        return Decode(bytes, path, effectiveLimits);
    }

    /// <summary>Decodes an image from an in-memory buffer.</summary>
    /// <param name="data">Encoded image bytes.</param>
    /// <param name="limits">Optional resource limits; defaults to <see cref="AssetLoadLimits.Default"/>.</param>
    /// <returns>The decoded image data.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="data"/> is <see langword="null"/>.</exception>
    /// <exception cref="AssetLoadException">Thrown when the data is too large, exceeds limits, or cannot be decoded.</exception>
    public static ImageData LoadFromMemory(byte[] data, AssetLoadLimits? limits = null)
    {
        ArgumentNullException.ThrowIfNull(data);
        return Decode(data, "<memory>", limits ?? AssetLoadLimits.Default);
    }

    private static ImageData Decode(byte[] data, string source, AssetLoadLimits limits)
    {
        if (data.Length > limits.MaxFileBytes)
        {
            throw new AssetLoadException(
                $"Image data from {source} is {data.Length} bytes, exceeding the limit of {limits.MaxFileBytes} bytes.");
        }

        ImageInfo? info;
        ImageResult? result;

        try
        {
            using var headerStream = new MemoryStream(data, writable: false);
            info = ImageInfo.FromStream(headerStream);
        }
        catch (Exception exception)
        {
            throw new AssetLoadException($"Failed to decode image from {source}: {exception.Message}", exception);
        }

        if (info is null || info.Value.Width <= 0 || info.Value.Height <= 0)
        {
            throw new AssetLoadException($"Failed to decode image from {source}: unsupported or invalid image data.");
        }

        if (info.Value.Width > limits.MaxImageDimension || info.Value.Height > limits.MaxImageDimension)
        {
            throw new AssetLoadException(
                $"Image {info.Value.Width}x{info.Value.Height} from {source} exceeds the maximum dimension {limits.MaxImageDimension}.");
        }

        if ((long)info.Value.Width * info.Value.Height > limits.MaxImagePixels)
        {
            throw new AssetLoadException(
                $"Image {info.Value.Width}x{info.Value.Height} from {source} exceeds the maximum pixel count {limits.MaxImagePixels}.");
        }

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

        if (result.Width > limits.MaxImageDimension ||
            result.Height > limits.MaxImageDimension ||
            (long)result.Width * result.Height > limits.MaxImagePixels)
        {
            throw new AssetLoadException(
                $"Decoded image {result.Width}x{result.Height} from {source} exceeds configured limits.");
        }

        return new ImageData(result.Width, result.Height, result.Data);
    }
}

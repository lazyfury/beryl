namespace Engine.Assets;

/// <summary>
/// Decoded image data. Pixels are RGBA8 in row-major order, starting at the top-left pixel.
/// </summary>
public sealed class ImageData
{
    /// <summary>Creates decoded image data.</summary>
    /// <param name="width">Image width in pixels; must be positive.</param>
    /// <param name="height">Image height in pixels; must be positive.</param>
    /// <param name="rgbaPixels">RGBA8 pixel data; length must be <c>width * height * 4</c>.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when width or height is not positive.</exception>
    /// <exception cref="ArgumentException">Thrown when the pixel buffer length does not match the dimensions.</exception>
    public ImageData(int width, int height, ReadOnlyMemory<byte> rgbaPixels)
    {
        if (width <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(width), width, "Width must be greater than zero.");
        }

        if (height <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(height), height, "Height must be greater than zero.");
        }

        var expected = checked(width * height * 4);
        if (rgbaPixels.Length != expected)
        {
            throw new ArgumentException(
                $"RGBA pixel data length {rgbaPixels.Length} does not match the expected {expected} bytes for {width}x{height}.",
                nameof(rgbaPixels));
        }

        Width = width;
        Height = height;
        RgbaPixels = rgbaPixels;
    }

    /// <summary>Gets the image width in pixels.</summary>
    public int Width { get; }

    /// <summary>Gets the image height in pixels.</summary>
    public int Height { get; }

    /// <summary>Gets the RGBA8 pixel data (row-major, top-left origin).</summary>
    public ReadOnlyMemory<byte> RgbaPixels { get; }
}

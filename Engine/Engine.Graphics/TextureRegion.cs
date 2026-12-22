namespace Engine.Graphics;

/// <summary>
/// Pixel-space sub-rectangle of a 2D texture, typically one frame of a spritesheet.
/// Coordinates use a top-left origin matching decoded image rows and texture UVs.
/// </summary>
public readonly record struct TextureRegion
{
    /// <summary>Creates a validated texture region.</summary>
    /// <param name="x">Left edge in pixels; must be non-negative.</param>
    /// <param name="y">Top edge in pixels; must be non-negative.</param>
    /// <param name="width">Region width in pixels; must be positive.</param>
    /// <param name="height">Region height in pixels; must be positive.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the origin is negative or the size is not positive.</exception>
    public TextureRegion(int x, int y, int width, int height)
    {
        if (x < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(x), x, "Texture region X must not be negative.");
        }

        if (y < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(y), y, "Texture region Y must not be negative.");
        }

        if (width <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(width), width, "Texture region width must be greater than zero.");
        }

        if (height <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(height), height, "Texture region height must be greater than zero.");
        }

        X = x;
        Y = y;
        Width = width;
        Height = height;
    }

    /// <summary>Gets the left edge in pixels.</summary>
    public int X { get; }

    /// <summary>Gets the top edge in pixels.</summary>
    public int Y { get; }

    /// <summary>Gets the region width in pixels.</summary>
    public int Width { get; }

    /// <summary>Gets the region height in pixels.</summary>
    public int Height { get; }
}

using Engine.Graphics;
using Engine.Mathematics;

namespace Engine.UI;

/// <summary>
/// Nine-slice image element. Draws a source texture/region as up to nine quads: four corners stay at
/// the configured border pixel size while the top/bottom/left/right edges and center stretch to fill
/// the resolved rectangle. Border insets are in source texture pixels and map 1:1 to logical UI
/// pixels; when the element is smaller than the combined borders, destination border sizes are scaled
/// down proportionally so the pieces never overlap.
/// </summary>
public sealed class UINineSliceImage : UIElement
{
    private int _borderLeft;
    private int _borderTop;
    private int _borderRight;
    private int _borderBottom;

    /// <summary>Gets or sets the optional texture. When null a single solid-color quad is drawn.</summary>
    public ITexture? Texture { get; set; }

    /// <summary>
    /// Gets or sets the optional pixel-space source region. When null the full texture is used.
    /// </summary>
    public TextureRegion? Region { get; set; }

    /// <summary>Gets or sets the tint color multiplied with the texture. Defaults to white.</summary>
    public Color Color { get; set; } = Color.White;

    /// <summary>Gets or sets the left border inset in source pixels (and logical pixels before scaling). Defaults to 0.</summary>
    public int BorderLeft
    {
        get => _borderLeft;
        set
        {
            if (value < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, "Border insets must not be negative.");
            }

            _borderLeft = value;
        }
    }

    /// <summary>Gets or sets the top border inset in source pixels. Defaults to 0.</summary>
    public int BorderTop
    {
        get => _borderTop;
        set
        {
            if (value < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, "Border insets must not be negative.");
            }

            _borderTop = value;
        }
    }

    /// <summary>Gets or sets the right border inset in source pixels. Defaults to 0.</summary>
    public int BorderRight
    {
        get => _borderRight;
        set
        {
            if (value < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, "Border insets must not be negative.");
            }

            _borderRight = value;
        }
    }

    /// <summary>Gets or sets the bottom border inset in source pixels. Defaults to 0.</summary>
    public int BorderBottom
    {
        get => _borderBottom;
        set
        {
            if (value < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, "Border insets must not be negative.");
            }

            _borderBottom = value;
        }
    }
}

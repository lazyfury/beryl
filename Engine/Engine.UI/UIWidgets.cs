using Engine.Graphics;
using Engine.Mathematics;

namespace Engine.UI;

/// <summary>Solid or textured background element filling its resolved rectangle.</summary>
public sealed class UIPanel : UIElement
{
    /// <summary>Gets or sets the background/tint color. Defaults to opaque white.</summary>
    public Color Color { get; set; } = Color.White;

    /// <summary>Gets or sets the optional texture; when null a solid color quad is drawn.</summary>
    public ITexture? Texture { get; set; }

    /// <summary>Gets or sets an optional sub-region of <see cref="Texture"/>.</summary>
    public TextureRegion? Region { get; set; }
}

/// <summary>
/// Draws an optional texture/region filling its resolved rectangle, with tint and UV flip flags.
/// Defaults to blocking pointer input like <see cref="UIPanel"/>; set
/// <see cref="UIElement.BlocksPointer"/> to false for decorative images.
/// </summary>
public sealed class UIImage : UIElement
{
    /// <summary>Gets or sets the optional texture; null draws a solid color quad.</summary>
    public ITexture? Texture { get; set; }

    /// <summary>Gets or sets an optional pixel-space sub-region of <see cref="Texture"/>.</summary>
    public TextureRegion? Region { get; set; }

    /// <summary>Gets or sets the tint color multiplied with the texture. Defaults to white.</summary>
    public Color Color { get; set; } = Color.White;

    /// <summary>Gets or sets whether texture coordinates are mirrored horizontally. Defaults to false.</summary>
    public bool FlipX { get; set; }

    /// <summary>Gets or sets whether texture coordinates are mirrored vertically. Defaults to false.</summary>
    public bool FlipY { get; set; }
}

/// <summary>
/// Non-interactive text element. Text is laid out inside the element rectangle using the shared
/// <see cref="Engine.Text"/> font/layout pipeline; labels do not block pointer input by default.
/// </summary>
public sealed class UILabel : UIElement
{
    private float _fontSize = 16f;
    private float _lineSpacing = 1f;

    /// <summary>Creates a label with <see cref="UIElement.BlocksPointer"/> disabled.</summary>
    public UILabel()
    {
        BlocksPointer = false;
    }

    /// <summary>Gets or sets the font face; null draws nothing.</summary>
    public Engine.Text.FontFace? Font { get; set; }

    /// <summary>Gets or sets the label text.</summary>
    public string Text { get; set; } = string.Empty;

    internal TextLayoutCache TextCache { get; } = new();

    /// <summary>Gets or sets the logical-pixel font size (finite, greater than zero). Defaults to 16.</summary>
    public float FontSize
    {
        get => _fontSize;
        set
        {
            if (!float.IsFinite(value) || value <= 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, "FontSize must be finite and greater than zero.");
            }

            _fontSize = value;
        }
    }

    /// <summary>Gets or sets the text color. Defaults to white.</summary>
    public Color Color { get; set; } = Color.White;

    /// <summary>Gets or sets horizontal alignment within the element rectangle. Defaults to left.</summary>
    public Engine.Text.TextHorizontalAlignment HorizontalAlignment { get; set; } = Engine.Text.TextHorizontalAlignment.Left;

    /// <summary>Gets or sets vertical alignment within the element rectangle. Defaults to top.</summary>
    public Engine.Text.TextVerticalAlignment VerticalAlignment { get; set; } = Engine.Text.TextVerticalAlignment.Top;

    /// <summary>Gets or sets whether lines wrap to the element width.</summary>
    public bool WordWrap { get; set; }

    /// <summary>Gets or sets line spacing multiplier (finite, greater than zero). Defaults to 1.</summary>
    public float LineSpacing
    {
        get => _lineSpacing;
        set
        {
            if (!float.IsFinite(value) || value <= 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, "LineSpacing must be finite and greater than zero.");
            }

            _lineSpacing = value;
        }
    }
}

/// <summary>Clickable button with state colors and a centered text label.</summary>
public sealed class UIButton : UIElement
{
    private float _fontSize = 16f;

    /// <summary>Raised when the left mouse button is pressed and released over this button.</summary>
    public event Action<UIButton>? Clicked;

    /// <summary>Gets or sets the button label text.</summary>
    public string Text { get; set; } = string.Empty;

    /// <summary>Gets or sets the font face; null draws no text.</summary>
    public Engine.Text.FontFace? Font { get; set; }

    internal TextLayoutCache TextCache { get; } = new();

    /// <summary>Gets or sets the logical-pixel font size (finite, greater than zero). Defaults to 16.</summary>
    public float FontSize
    {
        get => _fontSize;
        set
        {
            if (!float.IsFinite(value) || value <= 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, "FontSize must be finite and greater than zero.");
            }

            _fontSize = value;
        }
    }

    /// <summary>Gets or sets the background color in the normal state.</summary>
    public Color NormalColor { get; set; } = Color.FromBytes(60, 76, 104);

    /// <summary>Gets or sets the background color while hovered.</summary>
    public Color HoverColor { get; set; } = Color.FromBytes(84, 108, 150);

    /// <summary>Gets or sets the background color while pressed.</summary>
    public Color PressedColor { get; set; } = Color.FromBytes(40, 52, 72);

    /// <summary>Gets or sets the text color.</summary>
    public Color TextColor { get; set; } = Color.White;

    /// <summary>Gets or sets the optional background texture in the normal state. Null draws a solid color quad.</summary>
    public ITexture? NormalTexture { get; set; }

    /// <summary>Gets or sets the optional background texture while hovered. Falls back to <see cref="NormalTexture"/> when null.</summary>
    public ITexture? HoverTexture { get; set; }

    /// <summary>Gets or sets the optional background texture while pressed. Falls back to hover/normal texture when null.</summary>
    public ITexture? PressedTexture { get; set; }

    /// <summary>Gets or sets the optional background sub-region in the normal state.</summary>
    public TextureRegion? NormalRegion { get; set; }

    /// <summary>Gets or sets the optional background sub-region while hovered.</summary>
    public TextureRegion? HoverRegion { get; set; }

    /// <summary>Gets or sets the optional background sub-region while pressed.</summary>
    public TextureRegion? PressedRegion { get; set; }

    /// <summary>Gets whether the pointer is currently over this button (topmost blocking element).</summary>
    public bool IsHovered { get; internal set; }

    /// <summary>Gets whether the button is currently pressed (left button held over it after pressing).</summary>
    public bool IsPressed { get; internal set; }

    internal void RaiseClicked() => Clicked?.Invoke(this);
}

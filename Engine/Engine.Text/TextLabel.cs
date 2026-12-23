using System.Numerics;
using Engine.Mathematics;
using Engine.Scene;

namespace Engine.Text;

/// <summary>
/// World-space text label component. Position, rotation and scale come from the owning entity's
/// <see cref="Transform.WorldMatrix"/>; <see cref="FontSize"/> is the em height in world units and
/// <see cref="PixelsPerUnit"/> selects the glyph rasterization resolution. Drawn by
/// <see cref="TextRenderer.DrawWorldLabels"/> during the world render pass.
/// </summary>
public sealed class TextLabel : Component
{
    private string _text = string.Empty;
    private float _fontSize = 1f;
    private float _pixelsPerUnit = 64f;
    private float _wrapWidth;
    private float _lineSpacing = 1f;

    internal WorldTextLayoutCache TextCache { get; } = new();

    /// <summary>Gets or sets the font face. When <see langword="null"/>, nothing is drawn.</summary>
    public FontFace? Font { get; set; }

    /// <summary>Gets or sets the text to draw. Empty text draws nothing.</summary>
    public string Text
    {
        get => _text;
        set => _text = value ?? throw new ArgumentNullException(nameof(value));
    }

    /// <summary>Gets or sets the em font size in world units (finite, greater than zero). Defaults to 1.</summary>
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

    /// <summary>Gets or sets the glyph rasterization resolution in pixels per world unit (finite, greater than zero). Defaults to 64.</summary>
    public float PixelsPerUnit
    {
        get => _pixelsPerUnit;
        set
        {
            if (!float.IsFinite(value) || value <= 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, "PixelsPerUnit must be finite and greater than zero.");
            }

            _pixelsPerUnit = value;
        }
    }

    /// <summary>Gets or sets the tint color. Defaults to white.</summary>
    public Color Color { get; set; } = Color.White;

    /// <summary>Gets or sets horizontal alignment within the layout width. Defaults to left.</summary>
    public TextHorizontalAlignment HorizontalAlignment { get; set; } = TextHorizontalAlignment.Left;

    /// <summary>Gets or sets vertical alignment. Defaults to top.</summary>
    public TextVerticalAlignment VerticalAlignment { get; set; } = TextVerticalAlignment.Top;

    /// <summary>Gets or sets whether lines wrap to <see cref="WrapWidth"/>.</summary>
    public bool WordWrap { get; set; }

    /// <summary>Gets or sets the wrap/layout width in world units (finite, non-negative).</summary>
    public float WrapWidth
    {
        get => _wrapWidth;
        set
        {
            if (!float.IsFinite(value) || value < 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, "WrapWidth must be finite and non-negative.");
            }

            _wrapWidth = value;
        }
    }

    /// <summary>Gets or sets the line spacing multiplier (finite, greater than zero). Defaults to 1.</summary>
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

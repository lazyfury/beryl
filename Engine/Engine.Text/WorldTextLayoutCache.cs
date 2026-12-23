using System.Numerics;

namespace Engine.Text;

/// <summary>
/// Per-<see cref="TextLabel"/> cache of the most recent world-space text layout. Recomputes only when
/// the font, text, font size, rasterization scale, alignment, wrapping or line spacing changes, or
/// when the font was disposed (so <see cref="TextLayoutEngine.Layout"/> can raise its normal error).
/// </summary>
internal sealed class WorldTextLayoutCache
{
    private LayoutKey _key;
    private TextLayoutResult? _result;
    private bool _hasValue;

    public TextLayoutResult GetLayout(
        FontFace font,
        string text,
        float fontSize,
        float rasterScale,
        TextHorizontalAlignment horizontalAlignment,
        TextVerticalAlignment verticalAlignment,
        bool wordWrap,
        float wrapWidth,
        float lineSpacing,
        out bool cacheHit)
    {
        var key = new LayoutKey(
            font,
            text,
            fontSize,
            rasterScale,
            horizontalAlignment,
            verticalAlignment,
            wordWrap,
            wrapWidth,
            lineSpacing);

        if (_hasValue && !font.IsDisposed && _key.Equals(key))
        {
            cacheHit = true;
            return _result!;
        }

        cacheHit = false;

        var options = new TextLayoutOptions
        {
            FontSize = fontSize,
            RasterScale = rasterScale,
            HorizontalAlignment = horizontalAlignment,
            VerticalAlignment = verticalAlignment,
            WordWrap = wordWrap,
            WrapWidth = wrapWidth,
            LineSpacing = lineSpacing,
        };

        var result = TextLayoutEngine.Layout(font, text, options);
        _key = key;
        _result = result;
        _hasValue = true;
        return result;
    }

    private readonly struct LayoutKey(
        FontFace font,
        string text,
        float fontSize,
        float rasterScale,
        TextHorizontalAlignment horizontalAlignment,
        TextVerticalAlignment verticalAlignment,
        bool wordWrap,
        float wrapWidth,
        float lineSpacing) : IEquatable<LayoutKey>
    {
        private readonly FontFace _font = font;
        private readonly string _text = text;
        private readonly float _fontSize = fontSize;
        private readonly float _rasterScale = rasterScale;
        private readonly TextHorizontalAlignment _horizontalAlignment = horizontalAlignment;
        private readonly TextVerticalAlignment _verticalAlignment = verticalAlignment;
        private readonly bool _wordWrap = wordWrap;
        private readonly float _wrapWidth = wrapWidth;
        private readonly float _lineSpacing = lineSpacing;

        public bool Equals(LayoutKey other) =>
            ReferenceEquals(_font, other._font) &&
            _fontSize == other._fontSize &&
            _rasterScale == other._rasterScale &&
            _horizontalAlignment == other._horizontalAlignment &&
            _verticalAlignment == other._verticalAlignment &&
            _wordWrap == other._wordWrap &&
            _wrapWidth == other._wrapWidth &&
            _lineSpacing == other._lineSpacing &&
            string.Equals(_text, other._text, StringComparison.Ordinal);

        public override bool Equals(object? obj) => obj is LayoutKey other && Equals(other);

        public override int GetHashCode()
        {
            var hash = new HashCode();
            hash.Add(_font);
            hash.Add(_text, StringComparer.Ordinal);
            hash.Add(_fontSize);
            hash.Add(_rasterScale);
            hash.Add(_horizontalAlignment);
            hash.Add(_verticalAlignment);
            hash.Add(_wordWrap);
            hash.Add(_wrapWidth);
            hash.Add(_lineSpacing);
            return hash.ToHashCode();
        }
    }
}

using System.Numerics;
using Engine.Text;

namespace Engine.UI;

/// <summary>
/// Per-widget cache of the last text layout result. Recomputes only when the font, text, layout
/// options, container size or raster scale change (or the font was disposed, which lets
/// <see cref="TextLayoutEngine.Layout"/> raise its normal error).
/// </summary>
internal sealed class TextLayoutCache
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
        float lineSpacing,
        Vector2 containerSize,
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
            lineSpacing,
            containerSize);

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
            WrapWidth = wordWrap ? containerSize.X : 0f,
            LineSpacing = lineSpacing,
        };

        var result = TextLayoutEngine.Layout(font, text, options, containerSize);
        _key = key;
        _result = result;
        _hasValue = true;
        return result;
    }

    private readonly struct LayoutKey : IEquatable<LayoutKey>
    {
        private readonly FontFace _font;
        private readonly string _text;
        private readonly float _fontSize;
        private readonly float _rasterScale;
        private readonly TextHorizontalAlignment _horizontalAlignment;
        private readonly TextVerticalAlignment _verticalAlignment;
        private readonly bool _wordWrap;
        private readonly float _lineSpacing;
        private readonly Vector2 _containerSize;

        public LayoutKey(
            FontFace font,
            string text,
            float fontSize,
            float rasterScale,
            TextHorizontalAlignment horizontalAlignment,
            TextVerticalAlignment verticalAlignment,
            bool wordWrap,
            float lineSpacing,
            Vector2 containerSize)
        {
            _font = font;
            _text = text;
            _fontSize = fontSize;
            _rasterScale = rasterScale;
            _horizontalAlignment = horizontalAlignment;
            _verticalAlignment = verticalAlignment;
            _wordWrap = wordWrap;
            _lineSpacing = lineSpacing;
            _containerSize = containerSize;
        }

        public bool Equals(LayoutKey other) =>
            ReferenceEquals(_font, other._font) &&
            _fontSize == other._fontSize &&
            _rasterScale == other._rasterScale &&
            _horizontalAlignment == other._horizontalAlignment &&
            _verticalAlignment == other._verticalAlignment &&
            _wordWrap == other._wordWrap &&
            _lineSpacing == other._lineSpacing &&
            _containerSize == other._containerSize &&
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
            hash.Add(_lineSpacing);
            hash.Add(_containerSize);
            return hash.ToHashCode();
        }
    }
}

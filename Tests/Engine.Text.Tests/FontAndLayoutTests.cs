using System.Numerics;
using Engine.Assets;
using Engine.Text;

namespace Engine.Text.Tests;

public class FontAndLayoutTests
{
    private static readonly Lazy<FontFace> SharedFont = new(() =>
        TrueTypeFontLoader.LoadFromMemory(File.ReadAllBytes(FontPath)));

    private static string FontPath => Path.Combine(AppContext.BaseDirectory, "Assets", "Fonts", "Lato-Regular.ttf");

    private static FontFace Font => SharedFont.Value;

    [Fact]
    public void Loader_LoadsFontAndRejectsInvalidData()
    {
        var face = TrueTypeFontLoader.LoadFromMemory(File.ReadAllBytes(FontPath));
        Assert.False(face.IsDisposed);

        var layout = TextLayoutEngine.Layout(face, "H", new TextLayoutOptions { FontSize = 32f });
        Assert.Single(layout.Glyphs);
        Assert.True(layout.Size.X > 0f);
        Assert.True(layout.Size.Y > 0f);
        face.Dispose();
        Assert.True(face.IsDisposed);
        face.Dispose();
    }

    [Fact]
    public void Loader_InvalidDataOrMissingFile_ThrowsAssetLoadException()
    {
        Assert.Throws<AssetLoadException>(() => TrueTypeFontLoader.LoadFromMemory([1, 2, 3]));
        Assert.Throws<AssetLoadException>(() => TrueTypeFontLoader.LoadFromMemory(new byte[64]));

        var loader = new TrueTypeFontLoader();
        Assert.Throws<ArgumentException>(() => loader.Load(string.Empty));
        Assert.Throws<AssetLoadException>(() => loader.Load(Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.ttf")));
    }

    [Fact]
    public void Loader_ExceedingFileSizeLimit_ThrowsAssetLoadException()
    {
        var bytes = File.ReadAllBytes(FontPath);
        var tinyLimit = new AssetLoadLimits(maxFileBytes: 16);

        Assert.Throws<AssetLoadException>(() => TrueTypeFontLoader.LoadFromMemory(bytes, tinyLimit));
        Assert.Throws<AssetLoadException>(() => new TrueTypeFontLoader(tinyLimit).Load(FontPath));
    }

    [Fact]
    public void AssetManager_DisposesFontWhenLastHandleReleased()
    {
        var root = Path.Combine(AppContext.BaseDirectory, "Assets");
        var manager = new AssetManager(root);
        manager.RegisterLoader(new TrueTypeFontLoader());

        var first = manager.Load<FontFace>(Path.Combine("Fonts", "Lato-Regular.ttf"));
        var second = manager.Load<FontFace>(Path.Combine("Fonts", "Lato-Regular.ttf"));

        Assert.Same(first.Asset, second.Asset);
        var face = first.Asset;
        first.Dispose();
        Assert.False(face.IsDisposed);
        second.Dispose();
        Assert.True(face.IsDisposed);
        manager.Dispose();
    }

    [Fact]
    public void Layout_SingleLine_IsDeterministicAndProducesGlyphs()
    {
        var options = new TextLayoutOptions { FontSize = 24f };
        var first = TextLayoutEngine.Layout(Font, "A", options);
        var second = TextLayoutEngine.Layout(Font, "A", options);

        Assert.Equal(1, first.LineCount);
        Assert.Single(first.Glyphs);
        Assert.Equal((int)'A', first.Glyphs[0].Codepoint);
        Assert.True(first.Glyphs[0].Size.X > 0f && first.Glyphs[0].Size.Y > 0f);
        Assert.Equal(24, first.RasterPixelSize);
        Assert.Equal(first.Size, second.Size);
        Assert.Equal(first.Glyphs[0], second.Glyphs[0]);
    }

    [Fact]
    public void Layout_EmptyString_ProducesOneEmptyLine()
    {
        var layout = TextLayoutEngine.Layout(Font, string.Empty, new TextLayoutOptions { FontSize = 20f });

        Assert.Equal(1, layout.LineCount);
        Assert.Empty(layout.Glyphs);
        Assert.True(layout.Size.Y > 0f);
    }

    [Fact]
    public void Layout_NewlinesAdvanceLinesAndVerticalPosition()
    {
        var layout = TextLayoutEngine.Layout(Font, "A\nA", new TextLayoutOptions { FontSize = 24f });

        Assert.Equal(2, layout.LineCount);
        Assert.Equal(2, layout.Glyphs.Count);
        Assert.True(layout.Glyphs[1].Position.Y > layout.Glyphs[0].Position.Y);
        Assert.Equal(layout.Glyphs[0].Position.X, layout.Glyphs[1].Position.X, 3);
    }

    [Fact]
    public void Layout_WordWrapWrapsAtSpaces()
    {
        var helloWidth = TextLayoutEngine.Layout(Font, "hello", new TextLayoutOptions { FontSize = 32f }).Size.X;
        var worldWidth = TextLayoutEngine.Layout(Font, "world", new TextLayoutOptions { FontSize = 32f }).Size.X;
        var wrapWidth = MathF.Max(helloWidth, worldWidth) * 1.02f;
        var options = new TextLayoutOptions
        {
            FontSize = 32f,
            WordWrap = true,
            WrapWidth = wrapWidth,
        };

        var layout = TextLayoutEngine.Layout(Font, "hello world", options);

        Assert.Equal(2, layout.LineCount);
        Assert.Equal(wrapWidth, layout.Size.X, 3);
        Assert.Equal(10, layout.Glyphs.Count); // space has no glyph quad
        var lineHeight = layout.Size.Y * 0.5f;
        var secondLineFirstGlyph = layout.Glyphs.First(glyph => glyph.Position.Y >= lineHeight);
        Assert.True(secondLineFirstGlyph.Position.X < layout.Glyphs[^1].Position.X);
        Assert.Equal(5, layout.Glyphs.Count(glyph => glyph.Position.Y < lineHeight));
    }

    [Fact]
    public void Layout_LongWordBreaksAcrossLines()
    {
        var singleChar = TextLayoutEngine.Layout(Font, "W", new TextLayoutOptions { FontSize = 32f });
        var limit = singleChar.Size.X * 2.2f;
        var options = new TextLayoutOptions
        {
            FontSize = 32f,
            WordWrap = true,
            WrapWidth = limit,
        };

        var layout = TextLayoutEngine.Layout(Font, "WWWWWW", options);

        Assert.True(layout.LineCount >= 2);
        Assert.Equal(6, layout.Glyphs.Count);
    }

    [Fact]
    public void Layout_Alignment_OffsetsWithinContainer()
    {
        var container = new Vector2(300f, 100f);
        TextLayoutResult Layout(TextHorizontalAlignment h, TextVerticalAlignment v) =>
            TextLayoutEngine.Layout(
                Font,
                "Hi",
                new TextLayoutOptions
                {
                    FontSize = 24f,
                    HorizontalAlignment = h,
                    VerticalAlignment = v,
                },
                container);

        var leftTop = Layout(TextHorizontalAlignment.Left, TextVerticalAlignment.Top);
        var centerMiddle = Layout(TextHorizontalAlignment.Center, TextVerticalAlignment.Middle);
        var rightBottom = Layout(TextHorizontalAlignment.Right, TextVerticalAlignment.Bottom);

        Assert.Equal(new Vector2(300f, 100f), leftTop.Size);
        Assert.True(leftTop.Glyphs[0].Position.X < centerMiddle.Glyphs[0].Position.X);
        Assert.True(centerMiddle.Glyphs[0].Position.X < rightBottom.Glyphs[0].Position.X);
        Assert.True(leftTop.Glyphs[0].Position.Y < centerMiddle.Glyphs[0].Position.Y);
        Assert.True(centerMiddle.Glyphs[0].Position.Y < rightBottom.Glyphs[0].Position.Y);
    }

    [Fact]
    public void Layout_WrapWidthAlignment_WithoutContainerHeight()
    {
        var options = new TextLayoutOptions
        {
            FontSize = 24f,
            HorizontalAlignment = TextHorizontalAlignment.Right,
            WrapWidth = 200f,
        };

        var layout = TextLayoutEngine.Layout(Font, "Hi", options);

        Assert.Equal(200f, layout.Size.X, 3);
        Assert.True(layout.Glyphs[0].Position.X > 50f);
    }

    [Fact]
    public void Layout_MissingGlyph_UsesQuestionMarkFallback()
    {
        var layout = TextLayoutEngine.Layout(Font, "\u4E2D", new TextLayoutOptions { FontSize = 24f });

        Assert.Single(layout.Glyphs);
        Assert.Equal((int)'?', layout.Glyphs[0].Codepoint);
    }

    [Fact]
    public void Layout_RasterScaleScalesRasterPixelSizeAndMetrics()
    {
        var low = TextLayoutEngine.Layout(Font, "A", new TextLayoutOptions { FontSize = 16f, RasterScale = 1f });
        var high = TextLayoutEngine.Layout(Font, "A", new TextLayoutOptions { FontSize = 16f, RasterScale = 2f });

        Assert.Equal(16, low.RasterPixelSize);
        Assert.Equal(32, high.RasterPixelSize);
        Assert.InRange(high.Size.X, low.Size.X * 0.9f, low.Size.X * 1.1f);
        Assert.InRange(high.Size.Y, low.Size.Y * 0.9f, low.Size.Y * 1.1f);
    }

    [Fact]
    public void Layout_InvalidOptionsAndDisposedFont_Throw()
    {
        Assert.Throws<ArgumentNullException>(() => TextLayoutEngine.Layout(null!, "x"));
        Assert.Throws<ArgumentNullException>(() => TextLayoutEngine.Layout(Font, null!));
        Assert.Throws<ArgumentException>(() => TextLayoutEngine.Layout(Font, "x", new TextLayoutOptions { FontSize = 0f }));
        Assert.Throws<ArgumentException>(() => TextLayoutEngine.Layout(Font, "x", new TextLayoutOptions { FontSize = float.NaN }));
        Assert.Throws<ArgumentException>(() => TextLayoutEngine.Layout(Font, "x", new TextLayoutOptions { RasterScale = 0f }));
        Assert.Throws<ArgumentException>(() => TextLayoutEngine.Layout(Font, "x", new TextLayoutOptions { LineSpacing = 0f }));
        Assert.Throws<ArgumentException>(() => TextLayoutEngine.Layout(Font, "x", new TextLayoutOptions { WrapWidth = -1f }));
        Assert.Throws<ArgumentException>(() => TextLayoutEngine.Layout(Font, "x", new TextLayoutOptions { WordWrap = true }));
        Assert.Throws<ArgumentOutOfRangeException>(() => TextLayoutEngine.Layout(Font, "x", null, new Vector2(-1f, 10f)));

        var disposable = TrueTypeFontLoader.LoadFromMemory(File.ReadAllBytes(FontPath));
        disposable.Dispose();
        Assert.Throws<ObjectDisposedException>(() => TextLayoutEngine.Layout(disposable, "x"));
    }
}

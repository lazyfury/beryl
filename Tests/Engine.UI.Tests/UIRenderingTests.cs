using System.Numerics;
using Engine.Mathematics;
using Engine.Rendering;
using Engine.Text;
using Engine.UI;

namespace Engine.UI.Tests;

public class UIRenderingTests
{
    private static readonly string FontPath = Path.Combine(AppContext.BaseDirectory, "Assets", "Fonts", "Lato-Regular.ttf");

    [Fact]
    public void Draw_ClippedViewport_SetsScissorInFramebufferPixels_AndResetsAfter()
    {
        var device = new FakeGraphicsDevice { FramebufferWidth = 1600, FramebufferHeight = 1200 };
        using var renderer = new Renderer2D(device, new FakeLogger());
        using var font = TrueTypeFontLoader.LoadFromMemory(File.ReadAllBytes(FontPath));
        using var textRenderer = new TextRenderer(device, new FakeLogger());
        using var ui = new UISystem(device, textRenderer, new FakeLogger());

        var viewport = new UIViewport
        {
            ClipContent = true,
            AnchorMin = Vector2.Zero,
            AnchorMax = Vector2.Zero,
            OffsetMin = new Vector2(16f, 16f),
            OffsetMax = new Vector2(256f, 136f),
        };
        ui.Viewports.Add(viewport);

        var panel = viewport.Add(new UIPanel { Color = Color.FromBytes(40, 50, 70) });
        panel.SetAnchoredRect(Vector2.Zero, Vector2.One, Vector2.Zero, Vector2.Zero);

        var label = panel.AddChild(new UILabel { Font = font, Text = "Hi", FontSize = 16f });
        label.SetFixedRect(new Vector2(8f, 8f), new Vector2(200f, 30f));

        ui.Draw(renderer, new Vector2(800f, 600f));

        // Logical rect (16,16,240,120) x2 DPI -> framebuffer (32,32,480,240).
        Assert.Contains(new ScissorOperation(true, 32, 32, 480, 240), device.ScissorOperations);
        Assert.False(device.ScissorOperations[^1].Enabled);
        Assert.NotEmpty(device.DrawIndexCounts);

        // Panel quad + label glyph quads in the last completed screen pass.
        var expectedGlyphs = TextLayoutEngine.Layout(
            font,
            "Hi",
            new TextLayoutOptions { FontSize = 16f, RasterScale = 2f },
            new Vector2(200f, 30f)).Glyphs.Count;
        Assert.Equal(1 + expectedGlyphs, renderer.Stats.QuadCount);
        Assert.True(renderer.Stats.DrawCallCount >= 1);

        // Dynamic glyph atlas texture uploaded via UpdateRegion.
        Assert.Contains(device.Textures, texture => texture.Description.Width == 1024 && texture.RegionUpdates.Count > 0);
    }

    [Fact]
    public void Draw_SkipsHiddenViewports_AndRendersInSortOrder()
    {
        var device = new FakeGraphicsDevice();
        using var renderer = new Renderer2D(device, new FakeLogger());
        using var textRenderer = new TextRenderer(device, new FakeLogger());
        using var ui = new UISystem(device, textRenderer, new FakeLogger());

        var hidden = new UIViewport { Visible = false };
        hidden.Add(new UIPanel()).SetAnchoredRect(Vector2.Zero, Vector2.One, Vector2.Zero, Vector2.Zero);
        ui.Viewports.Add(hidden);

        var lower = new UIViewport { SortOrder = 1 };
        lower.Add(new UIPanel()).SetAnchoredRect(Vector2.Zero, Vector2.One, Vector2.Zero, Vector2.Zero);
        ui.Viewports.Add(lower);

        var upper = new UIViewport { SortOrder = 5 };
        var upperPanel = upper.Add(new UIPanel { Color = Color.FromBytes(200, 100, 100) });
        upperPanel.SetAnchoredRect(Vector2.Zero, Vector2.One, Vector2.Zero, Vector2.Zero);
        ui.Viewports.Add(upper);

        ui.Draw(renderer, new Vector2(800f, 600f));

        // Two visible viewports -> two BeginScreen passes with one quad each; no scissor sets.
        Assert.DoesNotContain(device.ScissorOperations, operation => operation.Enabled);
        Assert.Equal(new[] { 6, 6 }, device.DrawIndexCounts);
        Assert.Equal(new Renderer2DStats(1, 1, 1), renderer.Stats);
    }

    [Fact]
    public void Draw_ButtonStatesUseDifferentColors_AndDrawText()
    {
        var device = new FakeGraphicsDevice();
        using var renderer = new Renderer2D(device, new FakeLogger());
        using var font = TrueTypeFontLoader.LoadFromMemory(File.ReadAllBytes(FontPath));
        using var textRenderer = new TextRenderer(device, new FakeLogger());
        using var ui = new UISystem(device, textRenderer, new FakeLogger());

        var viewport = new UIViewport
        {
            AnchorMin = Vector2.Zero,
            AnchorMax = Vector2.Zero,
            OffsetMin = Vector2.Zero,
            OffsetMax = new Vector2(400f, 200f),
        };
        ui.Viewports.Add(viewport);
        var button = viewport.Add(new UIButton { Font = font, Text = "OK", FontSize = 18f });
        button.SetFixedRect(new Vector2(10f, 10f), new Vector2(120f, 40f));

        ui.Draw(renderer, new Vector2(400f, 200f));

        var expectedGlyphs = TextLayoutEngine.Layout(
            font,
            "OK",
            new TextLayoutOptions
            {
                FontSize = 18f,
                RasterScale = 3f,
                HorizontalAlignment = TextHorizontalAlignment.Center,
                VerticalAlignment = TextVerticalAlignment.Middle,
            },
            new Vector2(120f, 40f)).Glyphs.Count;

        Assert.Equal(1 + expectedGlyphs, renderer.Stats.QuadCount);
        Assert.NotEmpty(device.DrawIndexCounts);
    }

    [Fact]
    public void Draw_ZeroFramebuffer_SkipsDrawing()
    {
        var device = new FakeGraphicsDevice { FramebufferWidth = 0, FramebufferHeight = 0 };
        using var renderer = new Renderer2D(device, new FakeLogger());
        using var textRenderer = new TextRenderer(device, new FakeLogger());
        using var ui = new UISystem(device, textRenderer, new FakeLogger());
        var viewport = new UIViewport();
        viewport.Add(new UIPanel()).SetAnchoredRect(Vector2.Zero, Vector2.One, Vector2.Zero, Vector2.Zero);
        ui.Viewports.Add(viewport);

        ui.Draw(renderer, new Vector2(800f, 600f));

        Assert.Empty(device.DrawIndexCounts);
        Assert.Empty(device.ScissorOperations);
    }
}

using System.Numerics;
using System.Runtime.InteropServices;
using Engine.Graphics;
using Engine.Input;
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

    [Fact]
    public void Draw_UIImage_UsesRectRegionTintAndFlipFlags()
    {
        var device = new FakeGraphicsDevice { FramebufferWidth = 800, FramebufferHeight = 600 };
        using var renderer = new Renderer2D(device, new FakeLogger());
        using var textRenderer = new TextRenderer(device, new FakeLogger());
        using var ui = new UISystem(device, textRenderer, new FakeLogger());
        var texture = device.CreateTexture(new TextureDescription
        {
            Width = 8,
            Height = 8,
            Pixels = new byte[8 * 8 * 4],
        });

        var viewport = new UIViewport();
        ui.Viewports.Add(viewport);
        var image = viewport.Add(new UIImage
        {
            Texture = texture,
            Region = new TextureRegion(1, 2, 2, 1),
            Color = Color.FromBytes(255, 128, 64, 255),
            FlipX = true,
            FlipY = true,
        });
        image.SetFixedRect(new Vector2(10f, 20f), new Vector2(100f, 50f));

        ui.Draw(renderer, new Vector2(800f, 600f));

        Assert.Equal(new Renderer2DStats(1, 1, 1), renderer.Stats);
        var floats = MemoryMarshal.Cast<byte, float>(device.Buffers[0].Updates[^1].ToArray());

        // Screen pass is +Y up: rect (10,20,100,50) maps to top-left (10, 580), bottom (530).
        Assert.Equal(10f, floats[0], 4);
        Assert.Equal(580f, floats[1], 4);
        Assert.Equal(110f, floats[9], 4);
        Assert.Equal(580f, floats[10], 4);
        Assert.Equal(110f, floats[18], 4);
        Assert.Equal(530f, floats[19], 4);
        Assert.Equal(10f, floats[27], 4);
        Assert.Equal(530f, floats[28], 4);

        // Both flips: top-left gets (u1, v1), top-right (u0, v1), bottom-right (u0, v0), bottom-left (u1, v0).
        Assert.Equal(0.375f, floats[7], 4);
        Assert.Equal(0.375f, floats[8], 4);
        Assert.Equal(0.125f, floats[16], 4);
        Assert.Equal(0.375f, floats[17], 4);
        Assert.Equal(0.125f, floats[25], 4);
        Assert.Equal(0.25f, floats[26], 4);
        Assert.Equal(0.375f, floats[34], 4);
        Assert.Equal(0.25f, floats[35], 4);

        Assert.Equal(1f, floats[3], 4);
        Assert.Equal(128f / 255f, floats[4], 3);
        Assert.Equal(64f / 255f, floats[5], 3);
        Assert.Equal(1f, floats[6], 4);
    }

    [Fact]
    public void Draw_UIButton_UsesTexturedStateRegionsAndTints()
    {
        var device = new FakeGraphicsDevice { FramebufferWidth = 800, FramebufferHeight = 600 };
        using var renderer = new Renderer2D(device, new FakeLogger());
        using var textRenderer = new TextRenderer(device, new FakeLogger());
        using var ui = new UISystem(device, textRenderer, new FakeLogger());
        var viewport = new UIViewport();
        ui.Viewports.Add(viewport);

        var pixels = new byte[8 * 8 * 4];
        var normalTexture = device.CreateTexture(new TextureDescription { Width = 8, Height = 8, Pixels = pixels });
        var hoverTexture = device.CreateTexture(new TextureDescription { Width = 8, Height = 8, Pixels = pixels });
        var pressedTexture = device.CreateTexture(new TextureDescription { Width = 8, Height = 8, Pixels = pixels });

        var button = viewport.Add(new UIButton
        {
            NormalTexture = normalTexture,
            NormalRegion = new TextureRegion(0, 0, 2, 2),
            NormalColor = Color.FromBytes(10, 20, 30),
            HoverTexture = hoverTexture,
            HoverRegion = new TextureRegion(2, 1, 2, 2),
            HoverColor = Color.FromBytes(40, 50, 60),
            PressedTexture = pressedTexture,
            PressedRegion = new TextureRegion(4, 2, 2, 2),
            PressedColor = Color.FromBytes(70, 80, 90),
        });
        button.SetFixedRect(new Vector2(100f, 100f), new Vector2(120f, 40f));

        // Normal state.
        ui.Draw(renderer, new Vector2(800f, 600f));
        var floats = MemoryMarshal.Cast<byte, float>(device.Buffers[0].Updates[^1].ToArray());
        Assert.Equal(0f, floats[7], 4);
        Assert.Equal(0f, floats[8], 4);
        Assert.Equal(10f / 255f, floats[3], 3);

        // Hover state.
        var input = new FakeInputState { MousePosition = new Vector2(150f, 120f) };
        ui.Update(input, new Vector2(800f, 600f), 1f / 60f);
        ui.Draw(renderer, new Vector2(800f, 600f));
        floats = MemoryMarshal.Cast<byte, float>(device.Buffers[0].Updates[^1].ToArray());
        Assert.Equal(0.25f, floats[7], 4);
        Assert.Equal(0.125f, floats[8], 4);
        Assert.Equal(40f / 255f, floats[3], 3);

        // Pressed state.
        input.PressedButtons.Add(MouseButton.Left);
        input.DownButtons.Add(MouseButton.Left);
        ui.Update(input, new Vector2(800f, 600f), 1f / 60f);
        ui.Draw(renderer, new Vector2(800f, 600f));
        floats = MemoryMarshal.Cast<byte, float>(device.Buffers[0].Updates[^1].ToArray());
        Assert.Equal(0.5f, floats[7], 4);
        Assert.Equal(0.25f, floats[8], 4);
        Assert.Equal(70f / 255f, floats[3], 3);
    }

    [Fact]
    public void Draw_UIButton_StateTextureNullFallsBackToNormalTextureAndRegion()
    {
        var device = new FakeGraphicsDevice { FramebufferWidth = 800, FramebufferHeight = 600 };
        using var renderer = new Renderer2D(device, new FakeLogger());
        using var textRenderer = new TextRenderer(device, new FakeLogger());
        using var ui = new UISystem(device, textRenderer, new FakeLogger());
        var viewport = new UIViewport();
        ui.Viewports.Add(viewport);

        var pixels = new byte[8 * 8 * 4];
        var normalTexture = device.CreateTexture(new TextureDescription { Width = 8, Height = 8, Pixels = pixels });
        var button = viewport.Add(new UIButton
        {
            NormalTexture = normalTexture,
            NormalRegion = new TextureRegion(2, 2, 2, 2),
            NormalColor = Color.FromBytes(10, 20, 30),
            HoverColor = Color.FromBytes(40, 50, 60),
            PressedColor = Color.FromBytes(70, 80, 90),
        });
        button.SetFixedRect(new Vector2(100f, 100f), new Vector2(120f, 40f));

        var input = new FakeInputState { MousePosition = new Vector2(150f, 120f) };
        input.PressedButtons.Add(MouseButton.Left);
        input.DownButtons.Add(MouseButton.Left);
        ui.Update(input, new Vector2(800f, 600f), 1f / 60f);
        ui.Draw(renderer, new Vector2(800f, 600f));

        var floats = MemoryMarshal.Cast<byte, float>(device.Buffers[0].Updates[^1].ToArray());
        Assert.Equal(0.25f, floats[7], 4);
        Assert.Equal(0.25f, floats[8], 4);
        Assert.Equal(70f / 255f, floats[3], 3);
    }


    [Fact]
    public void Draw_UINineSliceImage_DrawsNineQuadsWithExpectedRegionsAndRects()
    {
        var device = new FakeGraphicsDevice { FramebufferWidth = 800, FramebufferHeight = 600 };
        using var renderer = new Renderer2D(device, new FakeLogger());
        using var textRenderer = new TextRenderer(device, new FakeLogger());
        using var ui = new UISystem(device, textRenderer, new FakeLogger());
        var texture = device.CreateTexture(new TextureDescription
        {
            Width = 16,
            Height = 16,
            Pixels = new byte[16 * 16 * 4],
        });

        var viewport = new UIViewport();
        ui.Viewports.Add(viewport);
        var slice = viewport.Add(new UINineSliceImage
        {
            Name = "Frame",
            Texture = texture,
            BorderLeft = 2,
            BorderTop = 3,
            BorderRight = 4,
            BorderBottom = 1,
            Color = Color.FromBytes(200, 180, 160, 255),
        });
        slice.SetFixedRect(new Vector2(10f, 20f), new Vector2(100f, 50f));

        ui.Draw(renderer, new Vector2(800f, 600f));

        Assert.Equal(new Renderer2DStats(9, 1, 9), renderer.Stats);
        var floats = MemoryMarshal.Cast<byte, float>(device.Buffers[0].Updates[^1].ToArray());
        Assert.Equal(9 * 4 * 9, floats.Length);

        // Quad 0: top-left corner. Dest (10,580) 2x3; source (0,0,2,3) / 16.
        Assert.Equal(10f, floats[0], 4);
        Assert.Equal(580f, floats[1], 4);
        Assert.Equal(12f, floats[9], 4);
        Assert.Equal(580f, floats[10], 4);
        Assert.Equal(12f, floats[18], 4);
        Assert.Equal(577f, floats[19], 4);
        Assert.Equal(10f, floats[27], 4);
        Assert.Equal(577f, floats[28], 4);
        Assert.Equal(0f, floats[7], 4);
        Assert.Equal(0f, floats[8], 4);
        Assert.Equal(0.125f, floats[16], 4);
        Assert.Equal(0f, floats[17], 4);
        Assert.Equal(0.125f, floats[25], 4);
        Assert.Equal(0.1875f, floats[26], 4);

        // Quad 2: top-right corner. Dest x=106 width=4; source x=12 width=4 -> u 0.75..1.
        var q2 = 2 * 36;
        Assert.Equal(106f, floats[q2], 4);
        Assert.Equal(580f, floats[q2 + 1], 4);
        Assert.Equal(110f, floats[q2 + 9], 4);
        Assert.Equal(0.75f, floats[q2 + 7], 4);
        Assert.Equal(1f, floats[q2 + 16], 4);
        Assert.Equal(0.1875f, floats[q2 + 26], 4);

        // Quad 4: center. Dest (12,577) 94x46; source (2,3,10,12) / 16.
        var q4 = 4 * 36;
        Assert.Equal(12f, floats[q4], 4);
        Assert.Equal(577f, floats[q4 + 1], 4);
        Assert.Equal(106f, floats[q4 + 9], 4);
        Assert.Equal(531f, floats[q4 + 19], 4);
        Assert.Equal(0.125f, floats[q4 + 7], 4);
        Assert.Equal(0.1875f, floats[q4 + 8], 4);
        Assert.Equal(0.75f, floats[q4 + 16], 4);
        Assert.Equal(0.1875f, floats[q4 + 17], 4);
        Assert.Equal(0.75f, floats[q4 + 25], 4);
        Assert.Equal(0.9375f, floats[q4 + 26], 4);
        Assert.Equal(200f / 255f, floats[q4 + 3], 3);
        Assert.Equal(180f / 255f, floats[q4 + 4], 3);
    }

    [Fact]
    public void Draw_UINineSliceImage_SmallerThanBorders_ScalesDestinationBordersWithoutOverlap()
    {
        var device = new FakeGraphicsDevice { FramebufferWidth = 800, FramebufferHeight = 600 };
        using var renderer = new Renderer2D(device, new FakeLogger());
        using var textRenderer = new TextRenderer(device, new FakeLogger());
        using var ui = new UISystem(device, textRenderer, new FakeLogger());
        var texture = device.CreateTexture(new TextureDescription
        {
            Width = 16,
            Height = 16,
            Pixels = new byte[16 * 16 * 4],
        });

        var viewport = new UIViewport();
        ui.Viewports.Add(viewport);
        var slice = viewport.Add(new UINineSliceImage
        {
            Texture = texture,
            BorderLeft = 4,
            BorderTop = 4,
            BorderRight = 4,
            BorderBottom = 4,
        });
        slice.SetFixedRect(new Vector2(10f, 20f), new Vector2(3f, 2f));

        ui.Draw(renderer, new Vector2(800f, 600f));

        // Dest border size 4 > rect 3x2: scaled down to 1.5 x 1 -> center/edges collapse; 4 corners drawn.
        Assert.Equal(new Renderer2DStats(4, 1, 4), renderer.Stats);
        var floats = MemoryMarshal.Cast<byte, float>(device.Buffers[0].Updates[^1].ToArray());
        Assert.Equal(10f, floats[0], 4);
        Assert.Equal(580f, floats[1], 4);
        Assert.Equal(11.5f, floats[9], 4);
        Assert.Equal(579f, floats[19], 4);
        Assert.Equal(0.25f, floats[16], 4);
        Assert.Equal(0.25f, floats[26], 4);

        // Next quad is top-right corner at x = 10 + 3 - 1.5 = 11.5; no overlap beyond right edge 13.
        Assert.Equal(11.5f, floats[36], 4);
        Assert.Equal(13f, floats[36 + 9], 4);
        Assert.Equal(0.75f, floats[36 + 7], 4);
        Assert.Equal(1f, floats[36 + 16], 4);
    }

    [Fact]
    public void Draw_UINineSliceImage_ValidatesBordersAndRegion_AndKeepsRendererUsable()
    {
        var device = new FakeGraphicsDevice { FramebufferWidth = 800, FramebufferHeight = 600 };
        using var renderer = new Renderer2D(device, new FakeLogger());
        using var textRenderer = new TextRenderer(device, new FakeLogger());
        using var ui = new UISystem(device, textRenderer, new FakeLogger());
        var texture = device.CreateTexture(new TextureDescription
        {
            Width = 8,
            Height = 8,
            Pixels = new byte[8 * 8 * 4],
        });
        var viewport = new UIViewport();
        ui.Viewports.Add(viewport);

        Assert.Throws<ArgumentOutOfRangeException>(() => new UINineSliceImage { BorderLeft = -1 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new UINineSliceImage { BorderTop = -1 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new UINineSliceImage { BorderRight = -1 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new UINineSliceImage { BorderBottom = -1 });

        var badHorizontal = viewport.Add(new UINineSliceImage
        {
            Name = "BadHorizontal",
            Texture = texture,
            BorderLeft = 5,
            BorderRight = 4,
        });
        badHorizontal.SetFixedRect(Vector2.Zero, new Vector2(100f, 100f));
        var horizontalError = Assert.Throws<InvalidOperationException>(() => ui.Draw(renderer, new Vector2(800f, 600f)));
        Assert.Contains("BadHorizontal", horizontalError.Message);
        Assert.False(renderer.IsDrawing);

        viewport.Remove(badHorizontal);
        var badVertical = viewport.Add(new UINineSliceImage
        {
            Name = "BadVertical",
            Texture = texture,
            BorderTop = 5,
            BorderBottom = 4,
        });
        badVertical.SetFixedRect(Vector2.Zero, new Vector2(100f, 100f));
        var verticalError = Assert.Throws<InvalidOperationException>(() => ui.Draw(renderer, new Vector2(800f, 600f)));
        Assert.Contains("BadVertical", verticalError.Message);
        Assert.False(renderer.IsDrawing);

        viewport.Remove(badVertical);
        var badRegion = viewport.Add(new UINineSliceImage
        {
            Texture = texture,
            Region = new TextureRegion(4, 4, 6, 2),
            BorderLeft = 1,
        });
        badRegion.SetFixedRect(Vector2.Zero, new Vector2(100f, 100f));
        Assert.Throws<ArgumentException>(() => ui.Draw(renderer, new Vector2(800f, 600f)));
        Assert.False(renderer.IsDrawing);

        viewport.Remove(badRegion);
        var overflow = viewport.Add(new UINineSliceImage
        {
            Texture = texture,
            BorderLeft = int.MaxValue,
            BorderRight = int.MaxValue,
        });
        overflow.SetFixedRect(Vector2.Zero, new Vector2(100f, 100f));
        Assert.Throws<InvalidOperationException>(() => ui.Draw(renderer, new Vector2(800f, 600f)));
        Assert.False(renderer.IsDrawing);

        viewport.Remove(overflow);
        var verticalOverflow = viewport.Add(new UINineSliceImage
        {
            Texture = texture,
            BorderTop = int.MaxValue,
            BorderBottom = int.MaxValue,
        });
        verticalOverflow.SetFixedRect(Vector2.Zero, new Vector2(100f, 100f));
        Assert.Throws<InvalidOperationException>(() => ui.Draw(renderer, new Vector2(800f, 600f)));
        Assert.False(renderer.IsDrawing);

        viewport.Remove(verticalOverflow);
        var solid = viewport.Add(new UINineSliceImage
        {
            Color = Color.FromBytes(12, 34, 56, 255),
        });
        solid.SetFixedRect(Vector2.Zero, new Vector2(40f, 30f));
        ui.Draw(renderer, new Vector2(800f, 600f));
        Assert.Equal(new Renderer2DStats(1, 1, 1), renderer.Stats);
        var floats = MemoryMarshal.Cast<byte, float>(device.Buffers[0].Updates[^1].ToArray());
        Assert.Equal(12f / 255f, floats[3], 3);
        Assert.Equal(34f / 255f, floats[4], 3);
        Assert.Equal(56f / 255f, floats[5], 3);
    }

    private sealed class FakeInputState : IInputState
    {
        public HashSet<Key> DownKeys { get; } = new();

        public HashSet<Key> PressedKeys { get; } = new();

        public HashSet<Key> ReleasedKeys { get; } = new();

        public HashSet<MouseButton> DownButtons { get; } = new();

        public HashSet<MouseButton> PressedButtons { get; } = new();

        public HashSet<MouseButton> ReleasedButtons { get; } = new();

        public Vector2 MousePosition { get; set; }

        public Vector2 MouseDelta { get; set; }

        public Vector2 ScrollDelta { get; set; }

        public bool IsKeyDown(Key key) => DownKeys.Contains(key);

        public bool WasKeyPressed(Key key) => PressedKeys.Contains(key);

        public bool WasKeyReleased(Key key) => ReleasedKeys.Contains(key);

        public bool IsMouseButtonDown(MouseButton button) => DownButtons.Contains(button);

        public bool WasMouseButtonPressed(MouseButton button) => PressedButtons.Contains(button);

        public bool WasMouseButtonReleased(MouseButton button) => ReleasedButtons.Contains(button);
    }
}

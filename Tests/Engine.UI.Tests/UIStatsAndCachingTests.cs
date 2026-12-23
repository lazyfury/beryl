using System.Numerics;
using Engine.Core;
using Engine.Graphics;
using Engine.Input;
using Engine.Mathematics;
using Engine.Rendering;
using Engine.Text;
using Engine.UI;

namespace Engine.UI.Tests;

public class UIStatsAndCachingTests
{
    private static readonly string FontPath = Path.Combine(AppContext.BaseDirectory, "Assets", "Fonts", "Lato-Regular.ttf");

    [Fact]
    public void Update_LayoutCaching_ResolvesOnlyWhenInvalidated()
    {
        using var fixture = new UiFixture();
        var panel = fixture.Viewport.Add(new UIPanel());
        panel.SetAnchoredRect(Vector2.Zero, Vector2.One, Vector2.Zero, Vector2.Zero);
        var label = panel.AddChild(new UILabel());
        label.SetFixedRect(new Vector2(5f, 5f), new Vector2(50f, 20f));

        fixture.Update();
        Assert.Equal(1, fixture.Ui.Stats.LayoutResolveCount);
        Assert.Equal(new UIRect(0f, 0f, 800f, 600f), panel.ResolvedRect);
        Assert.Equal(new UIRect(5f, 5f, 50f, 20f), label.ResolvedRect);

        fixture.Update();
        Assert.Equal(0, fixture.Ui.Stats.LayoutResolveCount);

        fixture.Update(screenSize: new Vector2(1024f, 768f));
        Assert.Equal(1, fixture.Ui.Stats.LayoutResolveCount);
        Assert.Equal(new UIRect(0f, 0f, 1024f, 768f), panel.ResolvedRect);

        fixture.Update();
        Assert.Equal(0, fixture.Ui.Stats.LayoutResolveCount);

        // Viewport property change invalidates.
        fixture.Viewport.OffsetMax = new Vector2(-10f, -10f);
        fixture.Update();
        Assert.Equal(1, fixture.Ui.Stats.LayoutResolveCount);
        Assert.Equal(new UIRect(0f, 0f, 1014f, 758f), panel.ResolvedRect);

        fixture.Update();
        Assert.Equal(0, fixture.Ui.Stats.LayoutResolveCount);

        // Element property change invalidates.
        panel.SetFixedRect(new Vector2(10f, 10f), new Vector2(200f, 100f));
        fixture.Update();
        Assert.Equal(1, fixture.Ui.Stats.LayoutResolveCount);
        Assert.Equal(new UIRect(10f, 10f, 200f, 100f), panel.ResolvedRect);

        fixture.Update();
        Assert.Equal(0, fixture.Ui.Stats.LayoutResolveCount);

        // Child add/remove invalidates the owning viewport (including nested changes).
        var extra = label.AddChild(new UIPanel());
        fixture.Update();
        Assert.Equal(1, fixture.Ui.Stats.LayoutResolveCount);

        fixture.Update();
        Assert.Equal(0, fixture.Ui.Stats.LayoutResolveCount);

        Assert.True(label.RemoveChild(extra));
        fixture.Update();
        Assert.Equal(1, fixture.Ui.Stats.LayoutResolveCount);

        // Root add/remove invalidates the viewport.
        var root = new UIPanel();
        fixture.Viewport.Add(root);
        fixture.Update();
        Assert.Equal(1, fixture.Ui.Stats.LayoutResolveCount);

        Assert.True(fixture.Viewport.Remove(root));
        fixture.Update();
        Assert.Equal(1, fixture.Ui.Stats.LayoutResolveCount);

        // Writing the same value does not invalidate.
        fixture.Viewport.OffsetMin = fixture.Viewport.OffsetMin;
        panel.OffsetMax = panel.OffsetMax;
        fixture.Update();
        Assert.Equal(0, fixture.Ui.Stats.LayoutResolveCount);
    }

    [Fact]
    public void Draw_LayoutCaching_HandlesStandaloneDrawAndChangesBetweenUpdateAndDraw()
    {
        using var fixture = new UiFixture();
        var panel = fixture.Viewport.Add(new UIPanel());
        panel.SetAnchoredRect(Vector2.Zero, Vector2.One, Vector2.Zero, Vector2.Zero);
        var input = new FakeInputState();

        // Draw without Update resolves once then hits the cache.
        fixture.Ui.Draw(fixture.Renderer, new Vector2(800f, 600f));
        Assert.Equal(1, fixture.Ui.Stats.LayoutResolveCount);
        Assert.Equal(new UIRect(0f, 0f, 800f, 600f), panel.ResolvedRect);

        fixture.Ui.Draw(fixture.Renderer, new Vector2(800f, 600f));
        Assert.Equal(0, fixture.Ui.Stats.LayoutResolveCount);

        // Draw-only screen size change re-resolves.
        fixture.Ui.Draw(fixture.Renderer, new Vector2(640f, 480f));
        Assert.Equal(1, fixture.Ui.Stats.LayoutResolveCount);
        Assert.Equal(new UIRect(0f, 0f, 640f, 480f), panel.ResolvedRect);

        // Update resolves on invalid size; following Draw hits cache.
        fixture.Update(input, new Vector2(640f, 480f));
        Assert.Equal(0, fixture.Ui.Stats.LayoutResolveCount);
        fixture.Ui.Draw(fixture.Renderer, new Vector2(640f, 480f));
        Assert.Equal(0, fixture.Ui.Stats.LayoutResolveCount);

        // A change between Update and Draw is picked up by Draw.
        fixture.Update(input, new Vector2(640f, 480f));
        Assert.Equal(0, fixture.Ui.Stats.LayoutResolveCount);
        panel.OffsetMax = new Vector2(-20f, -20f);
        fixture.Ui.Draw(fixture.Renderer, new Vector2(640f, 480f));
        Assert.Equal(1, fixture.Ui.Stats.LayoutResolveCount);
        Assert.Equal(new UIRect(0f, 0f, 620f, 460f), panel.ResolvedRect);

        fixture.Update(input, new Vector2(640f, 480f));
        Assert.Equal(0, fixture.Ui.Stats.LayoutResolveCount);
    }

    [Fact]
    public void Draw_Stats_ReportViewportsPassesElementsAndNineSliceQuads()
    {
        var device = new FakeGraphicsDevice { FramebufferWidth = 1600, FramebufferHeight = 1200 };
        using var renderer = new Renderer2D(device, new FakeLogger());
        using var textRenderer = new TextRenderer(device, new FakeLogger());
        using var ui = new UISystem(device, textRenderer, new FakeLogger());

        var hidden = new UIViewport { Name = "Hidden", Visible = false };
        hidden.Add(new UIPanel()).SetAnchoredRect(Vector2.Zero, Vector2.One, Vector2.Zero, Vector2.Zero);
        ui.Viewports.Add(hidden);

        var empty = new UIViewport
        {
            Name = "Empty",
            AnchorMin = Vector2.Zero,
            AnchorMax = Vector2.Zero,
            OffsetMin = Vector2.Zero,
            OffsetMax = Vector2.Zero,
        };
        empty.Add(new UIPanel()).SetAnchoredRect(Vector2.Zero, Vector2.One, Vector2.Zero, Vector2.Zero);
        ui.Viewports.Add(empty);

        var texture = device.CreateTexture(new TextureDescription { Width = 8, Height = 8, Pixels = new byte[8 * 8 * 4] });
        var main = new UIViewport { Name = "Main" };
        ui.Viewports.Add(main);
        main.Add(new UIPanel()).SetAnchoredRect(Vector2.Zero, Vector2.One, Vector2.Zero, Vector2.Zero);
        var image = main.Add(new UIImage { Texture = texture, Region = new TextureRegion(0, 0, 4, 4) });
        image.SetFixedRect(new Vector2(10f, 10f), new Vector2(20f, 20f));
        var texturedSlice = main.Add(new UINineSliceImage
        {
            Texture = texture,
            BorderLeft = 2,
            BorderTop = 2,
            BorderRight = 2,
            BorderBottom = 2,
        });
        texturedSlice.SetFixedRect(new Vector2(10f, 40f), new Vector2(40f, 40f));
        var solidSlice = main.Add(new UINineSliceImage { Color = Color.FromBytes(20, 30, 40) });
        solidSlice.SetFixedRect(new Vector2(10f, 90f), new Vector2(30f, 30f));

        ui.Update(new FakeInputState(), new Vector2(800f, 600f), 1f / 60f);
        ui.Draw(renderer, new Vector2(800f, 600f));

        var stats = ui.Stats;
        Assert.Equal(new UIStats(
            ViewportCount: 3,
            VisibleViewportCount: 2,
            ButtonCount: 0,
            LayoutResolveCount: 3,
            DrawPassCount: 1,
            DrawnElementCount: 4,
            NineSliceQuadCount: 10,
            TextLayoutBuildCount: 0,
            TextLayoutCacheHitCount: 0), stats);
        Assert.Equal(new Renderer2DStats(12, 3, 10, 0, 2), renderer.Stats);
        Assert.DoesNotContain(device.ScissorOperations, operation => operation.Enabled);
    }

    [Fact]
    public void Draw_TextLayoutCache_BuildsOnceThenHits_AndInvalidatesOnChanges()
    {
        var device = new FakeGraphicsDevice { FramebufferWidth = 800, FramebufferHeight = 600 };
        using var renderer = new Renderer2D(device, new FakeLogger());
        using var font = TrueTypeFontLoader.LoadFromMemory(File.ReadAllBytes(FontPath));
        using var textRenderer = new TextRenderer(device, new FakeLogger());
        using var ui = new UISystem(device, textRenderer, new FakeLogger());
        var viewport = new UIViewport();
        ui.Viewports.Add(viewport);

        var label = viewport.Add(new UILabel { Font = font, Text = "Hello", FontSize = 16f });
        label.SetFixedRect(new Vector2(10f, 10f), new Vector2(200f, 40f));
        var button = viewport.Add(new UIButton { Font = font, Text = "OK", FontSize = 14f });
        button.SetFixedRect(new Vector2(10f, 60f), new Vector2(100f, 30f));
        var input = new FakeInputState();
        var screen = new Vector2(800f, 600f);

        ui.Update(input, screen, 1f / 60f);
        ui.Draw(renderer, screen);
        Assert.Equal(2, ui.Stats.TextLayoutBuildCount);
        Assert.Equal(0, ui.Stats.TextLayoutCacheHitCount);

        ui.Update(input, screen, 1f / 60f);
        ui.Draw(renderer, screen);
        Assert.Equal(0, ui.Stats.TextLayoutBuildCount);
        Assert.Equal(2, ui.Stats.TextLayoutCacheHitCount);

        // Text change rebuilds only the changed label.
        label.Text = "Changed";
        ui.Update(input, screen, 1f / 60f);
        ui.Draw(renderer, screen);
        Assert.Equal(1, ui.Stats.TextLayoutBuildCount);
        Assert.Equal(1, ui.Stats.TextLayoutCacheHitCount);

        // Font size change rebuilds the label.
        label.FontSize = 18f;
        ui.Update(input, screen, 1f / 60f);
        ui.Draw(renderer, screen);
        Assert.Equal(1, ui.Stats.TextLayoutBuildCount);
        Assert.Equal(1, ui.Stats.TextLayoutCacheHitCount);

        // Rect size change rebuilds the label (container size is part of the key).
        label.SetFixedRect(new Vector2(10f, 10f), new Vector2(240f, 50f));
        ui.Update(input, screen, 1f / 60f);
        ui.Draw(renderer, screen);
        Assert.Equal(1, ui.Stats.TextLayoutBuildCount);
        Assert.Equal(1, ui.Stats.TextLayoutCacheHitCount);

        // Alignment change rebuilds the label.
        label.HorizontalAlignment = TextHorizontalAlignment.Center;
        ui.Update(input, screen, 1f / 60f);
        ui.Draw(renderer, screen);
        Assert.Equal(1, ui.Stats.TextLayoutBuildCount);
        Assert.Equal(1, ui.Stats.TextLayoutCacheHitCount);

        // DPI scale change rebuilds both layouts.
        device.FramebufferHeight = 1200;
        ui.Update(input, screen, 1f / 60f);
        ui.Draw(renderer, screen);
        Assert.Equal(2, ui.Stats.TextLayoutBuildCount);
        Assert.Equal(0, ui.Stats.TextLayoutCacheHitCount);
    }

    [Fact]
    public void Draw_TextLayoutCache_DisposedFontStillThrows()
    {
        var device = new FakeGraphicsDevice { FramebufferWidth = 800, FramebufferHeight = 600 };
        using var renderer = new Renderer2D(device, new FakeLogger());
        var font = TrueTypeFontLoader.LoadFromMemory(File.ReadAllBytes(FontPath));
        using var textRenderer = new TextRenderer(device, new FakeLogger());
        using var ui = new UISystem(device, textRenderer, new FakeLogger());
        var viewport = new UIViewport();
        ui.Viewports.Add(viewport);
        var label = viewport.Add(new UILabel { Font = font, Text = "Cached", FontSize = 16f });
        label.SetFixedRect(Vector2.Zero, new Vector2(100f, 30f));
        var input = new FakeInputState();
        var screen = new Vector2(800f, 600f);

        ui.Update(input, screen, 1f / 60f);
        ui.Draw(renderer, screen);
        Assert.Equal(1, ui.Stats.TextLayoutBuildCount);

        font.Dispose();
        ui.Update(input, screen, 1f / 60f);
        Assert.Throws<ObjectDisposedException>(() => ui.Draw(renderer, screen));
        Assert.False(renderer.IsDrawing);
    }

    [Fact]
    public void Update_ButtonTraversal_HandlesNestedHiddenDisabledAndHiddenViewports()
    {
        using var fixture = new UiFixture();
        var panel = fixture.Viewport.Add(new UIPanel());
        panel.SetAnchoredRect(Vector2.Zero, Vector2.One, Vector2.Zero, Vector2.Zero);
        var nested = panel.AddChild(new UIButton { Text = "Nested" });
        nested.SetFixedRect(new Vector2(10f, 10f), new Vector2(80f, 30f));
        var hidden = panel.AddChild(new UIButton { Text = "Hidden", Visible = false });
        hidden.SetFixedRect(new Vector2(10f, 10f), new Vector2(80f, 30f));
        var disabled = fixture.Viewport.Add(new UIButton { Text = "Disabled", Enabled = false });
        disabled.SetFixedRect(new Vector2(200f, 10f), new Vector2(80f, 30f));

        var overlayViewport = new UIViewport { SortOrder = 5 };
        var overlay = overlayViewport.Add(new UIButton { Text = "Overlay" });
        overlay.SetFixedRect(new Vector2(10f, 10f), new Vector2(80f, 30f));
        fixture.Ui.Viewports.Add(overlayViewport);

        var input = new FakeInputState { MousePosition = new Vector2(50f, 25f) };
        fixture.Update(input);
        Assert.Equal(3, fixture.Ui.Stats.ButtonCount); // nested, disabled, overlay; hidden excluded
        Assert.True(overlay.IsHovered);
        Assert.False(nested.IsHovered);
        Assert.False(hidden.IsHovered);

        // Hiding a viewport clears stale hover state on its buttons while lower buttons take over.
        overlayViewport.Visible = false;
        fixture.Update(input);
        Assert.False(overlay.IsHovered);
        Assert.True(nested.IsHovered);
        Assert.False(disabled.IsHovered);
        Assert.Equal(1, fixture.Ui.Stats.VisibleViewportCount);

        input.MousePosition = new Vector2(210f, 20f);
        fixture.Update(input);
        Assert.False(disabled.IsHovered);
        Assert.False(nested.IsHovered);
    }

    [Fact]
    public void Update_EqualSortOrderViewports_KeepStableRegistrationOrder()
    {
        using var fixture = new UiFixture();
        var firstButton = fixture.Viewport.Add(new UIButton());
        firstButton.SetFixedRect(new Vector2(10f, 10f), new Vector2(100f, 40f));

        var secondViewport = new UIViewport { SortOrder = 0 };
        var secondButton = secondViewport.Add(new UIButton());
        secondButton.SetFixedRect(new Vector2(10f, 10f), new Vector2(100f, 40f));
        fixture.Ui.Viewports.Add(secondViewport);

        var input = new FakeInputState { MousePosition = new Vector2(50f, 20f) };
        fixture.Update(input);
        Assert.True(secondButton.IsHovered);
        Assert.False(firstButton.IsHovered);

        // Re-ordering later re-sorts the reused list without stale order.
        fixture.Viewport.SortOrder = 1;
        fixture.Update(input);
        Assert.True(firstButton.IsHovered);
        Assert.False(secondButton.IsHovered);
    }

    [Fact]
    public void Draw_ScissorResetsOnlyWhenNeeded()
    {
        using var fixture = new UiFixture();
        fixture.Viewport.AnchorMin = Vector2.Zero;
        fixture.Viewport.AnchorMax = Vector2.Zero;
        fixture.Viewport.OffsetMin = Vector2.Zero;
        fixture.Viewport.OffsetMax = new Vector2(100f, 100f);
        fixture.Viewport.ClipContent = true;
        fixture.Viewport.Add(new UIPanel()).SetAnchoredRect(Vector2.Zero, Vector2.One, Vector2.Zero, Vector2.Zero);

        var plain = new UIViewport { SortOrder = 1 };
        plain.Add(new UIPanel()).SetAnchoredRect(Vector2.Zero, Vector2.One, Vector2.Zero, Vector2.Zero);
        fixture.Ui.Viewports.Add(plain);

        fixture.Update();
        fixture.Ui.Draw(fixture.Renderer, new Vector2(800f, 600f));

        Assert.Equal(2, fixture.Device.ScissorOperations.Count);
        Assert.True(fixture.Device.ScissorOperations[0].Enabled);
        Assert.False(fixture.Device.ScissorOperations[1].Enabled);
    }

    private sealed class UiFixture : IDisposable
    {
        public UiFixture()
        {
            Device = new FakeGraphicsDevice();
            Renderer = new Renderer2D(Device, new FakeLogger());
            TextRenderer = new TextRenderer(Device, new FakeLogger());
            Ui = new UISystem(Device, TextRenderer, new FakeLogger());
            Viewport = new UIViewport();
            Ui.Viewports.Add(Viewport);
        }

        public FakeGraphicsDevice Device { get; }

        public Renderer2D Renderer { get; }

        public TextRenderer TextRenderer { get; }

        public UISystem Ui { get; }

        public UIViewport Viewport { get; }

        public Vector2 ScreenSize { get; private set; } = new(800f, 600f);

        public void Update(FakeInputState? input = null, Vector2? screenSize = null)
        {
            if (screenSize is { } size)
            {
                ScreenSize = size;
            }

            Ui.Update(input ?? new FakeInputState(), ScreenSize, 1f / 60f);
        }

        public void Dispose()
        {
            Ui.Dispose();
            TextRenderer.Dispose();
            Renderer.Dispose();
        }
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

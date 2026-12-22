using System.Numerics;
using Engine.Core;
using Engine.Graphics;
using Engine.Input;
using Engine.Mathematics;
using Engine.Rendering;
using Engine.Text;
using Engine.UI;

namespace Engine.UI.Tests;

public class UISystemInputTests
{
    private const float Dt = 1f / 60f;

    [Fact]
    public void Button_HoverPressRelease_FiresClickedOnce()
    {
        using var fixture = new UiFixture();
        var button = fixture.AddButton(new UIRect(100f, 100f, 120f, 40f), "Play");
        var clicks = 0;
        button.Clicked += _ => clicks++;
        var input = new FakeInputState { MousePosition = new Vector2(150f, 120f) };

        // Hover only.
        fixture.Update(input);
        Assert.True(button.IsHovered);
        Assert.False(button.IsPressed);
        Assert.True(fixture.Ui.PointerOverUI);

        // Press.
        input.PressedButtons.Add(MouseButton.Left);
        input.DownButtons.Add(MouseButton.Left);
        fixture.Update(input);
        Assert.True(button.IsPressed);
        Assert.Equal(0, clicks);

        // Release while over button.
        input.PressedButtons.Clear();
        input.DownButtons.Remove(MouseButton.Left);
        input.ReleasedButtons.Add(MouseButton.Left);
        fixture.Update(input);
        Assert.False(button.IsPressed);
        Assert.Equal(1, clicks);
    }

    [Fact]
    public void Button_ReleaseOutside_DoesNotClick_AndCancelsPressed()
    {
        using var fixture = new UiFixture();
        var button = fixture.AddButton(new UIRect(100f, 100f, 120f, 40f), "Play");
        var clicks = 0;
        button.Clicked += _ => clicks++;
        var input = new FakeInputState { MousePosition = new Vector2(150f, 120f) };

        input.PressedButtons.Add(MouseButton.Left);
        input.DownButtons.Add(MouseButton.Left);
        fixture.Update(input);
        Assert.True(button.IsPressed);

        input.PressedButtons.Clear();
        input.MousePosition = new Vector2(500f, 400f);
        fixture.Update(input);
        Assert.False(button.IsHovered);
        Assert.False(button.IsPressed);
        Assert.False(fixture.Ui.PointerOverUI);

        input.DownButtons.Remove(MouseButton.Left);
        input.ReleasedButtons.Add(MouseButton.Left);
        fixture.Update(input);
        Assert.Equal(0, clicks);
        Assert.False(button.IsPressed);
    }

    [Fact]
    public void HiddenAndDisabledButtons_AreIgnored()
    {
        using var fixture = new UiFixture();
        var hidden = fixture.AddButton(new UIRect(10f, 10f, 50f, 30f), "Hidden");
        hidden.Visible = false;
        var disabled = fixture.AddButton(new UIRect(100f, 10f, 50f, 30f), "Disabled");
        disabled.Enabled = false;
        var clicks = 0;
        hidden.Clicked += _ => clicks++;
        disabled.Clicked += _ => clicks++;
        var input = new FakeInputState { MousePosition = new Vector2(20f, 20f) };

        fixture.Update(input);
        Assert.False(fixture.Ui.PointerOverUI);
        Assert.False(hidden.IsHovered);

        input.MousePosition = new Vector2(110f, 20f);
        input.PressedButtons.Add(MouseButton.Left);
        input.DownButtons.Add(MouseButton.Left);
        fixture.Update(input);
        input.DownButtons.Remove(MouseButton.Left);
        input.ReleasedButtons.Add(MouseButton.Left);
        fixture.Update(input);

        Assert.Equal(0, clicks);
        Assert.False(disabled.IsHovered);
    }

    [Fact]
    public void OverlappingElements_TopmostDrawOrderWins()
    {
        using var fixture = new UiFixture();
        var button = fixture.AddButton(new UIRect(10f, 10f, 100f, 40f), "Under");
        var panel = fixture.Viewport.Add(new UIPanel());
        panel.Name = "Overlay";
        panel.SetFixedRect(new Vector2(50f, 10f), new Vector2(100f, 40f));
        var clicks = 0;
        button.Clicked += _ => clicks++;
        var input = new FakeInputState { MousePosition = new Vector2(70f, 20f) };

        input.PressedButtons.Add(MouseButton.Left);
        input.DownButtons.Add(MouseButton.Left);
        fixture.Update(input);
        Assert.False(button.IsHovered);
        Assert.False(button.IsPressed);
        Assert.True(fixture.Ui.PointerOverUI);

        input.DownButtons.Remove(MouseButton.Left);
        input.ReleasedButtons.Add(MouseButton.Left);
        fixture.Update(input);
        Assert.Equal(0, clicks);
    }

    [Fact]
    public void ClippedViewport_ExcludesElementsOutsideRectFromHitTesting()
    {
        using var fixture = new UiFixture();
        fixture.Viewport.AnchorMin = Vector2.Zero;
        fixture.Viewport.AnchorMax = Vector2.Zero;
        fixture.Viewport.OffsetMin = Vector2.Zero;
        fixture.Viewport.OffsetMax = new Vector2(100f, 100f);
        fixture.Viewport.ClipContent = true;
        var button = fixture.AddButton(new UIRect(150f, 10f, 80f, 30f), "Outside");
        var input = new FakeInputState { MousePosition = new Vector2(170f, 20f) };

        fixture.Update(input);
        Assert.False(fixture.Ui.PointerOverUI);
        Assert.False(button.IsHovered);

        // Inside clipped viewport works.
        input.MousePosition = new Vector2(50f, 50f);
        fixture.Update(input);
        Assert.False(fixture.Ui.PointerOverUI);

        button.SetFixedRect(new Vector2(20f, 20f), new Vector2(60f, 30f));
        input.MousePosition = new Vector2(50f, 30f);
        fixture.Update(input);
        Assert.True(fixture.Ui.PointerOverUI);
        Assert.True(button.IsHovered);
    }

    [Fact]
    public void SortOrder_HigherViewportWinsInput()
    {
        using var fixture = new UiFixture();
        var lowerButton = fixture.AddButton(new UIRect(10f, 10f, 100f, 40f), "Lower");
        var lowerViewport = fixture.Viewport;

        var higherViewport = new UIViewport { SortOrder = 10 };
        var higherButton = higherViewport.Add(new UIButton());
        higherButton.SetFixedRect(new Vector2(10f, 10f), new Vector2(100f, 40f));
        fixture.Ui.Viewports.Add(higherViewport);

        var lowerClicks = 0;
        var higherClicks = 0;
        lowerButton.Clicked += _ => lowerClicks++;
        higherButton.Clicked += _ => higherClicks++;

        var input = new FakeInputState { MousePosition = new Vector2(50f, 20f) };
        input.PressedButtons.Add(MouseButton.Left);
        input.DownButtons.Add(MouseButton.Left);
        fixture.Update(input);
        input.DownButtons.Remove(MouseButton.Left);
        input.ReleasedButtons.Add(MouseButton.Left);
        fixture.Update(input);

        Assert.Equal(0, lowerClicks);
        Assert.Equal(1, higherClicks);
        Assert.False(lowerButton.IsHovered);
        _ = lowerViewport;
    }

    [Fact]
    public void AnchoredButton_MovesWithWindowResize()
    {
        using var fixture = new UiFixture();
        fixture.Viewport.AnchorMin = new Vector2(1f, 1f);
        fixture.Viewport.AnchorMax = new Vector2(1f, 1f);
        fixture.Viewport.OffsetMin = new Vector2(-130f, -60f);
        fixture.Viewport.OffsetMax = new Vector2(-10f, -10f);
        var button = fixture.AddButton(new UIRect(0f, 0f, 120f, 50f), "Corner");
        var input = new FakeInputState { MousePosition = new Vector2(800f - 70f, 600f - 35f) };

        fixture.Update(input, new Vector2(800f, 600f));
        Assert.Equal(new UIRect(670f, 540f, 120f, 50f), button.ResolvedRect);
        Assert.True(button.IsHovered);

        input.MousePosition = new Vector2(1280f - 70f, 720f - 35f);
        fixture.Update(input, new Vector2(1280f, 720f));
        Assert.Equal(new UIRect(1150f, 660f, 120f, 50f), button.ResolvedRect);
        Assert.True(button.IsHovered);
    }

    [Fact]
    public void Update_ValidatesArgumentsAndDisposal()
    {
        using var fixture = new UiFixture();
        var input = new FakeInputState();

        Assert.Throws<ArgumentNullException>(() => fixture.Ui.Update(null!, new Vector2(800f, 600f), Dt));
        Assert.Throws<ArgumentOutOfRangeException>(() => fixture.Ui.Update(input, Vector2.Zero, Dt));
        Assert.Throws<ArgumentOutOfRangeException>(() => fixture.Ui.Update(input, new Vector2(800f, 600f), -1f));

        fixture.Ui.Dispose();
        fixture.Ui.Dispose();
        Assert.Throws<ObjectDisposedException>(() => fixture.Ui.Update(input, new Vector2(800f, 600f), Dt));
        Assert.Throws<ObjectDisposedException>(() => fixture.Ui.Draw(fixture.Renderer, new Vector2(800f, 600f)));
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

        public UIButton AddButton(UIRect rect, string text)
        {
            var button = Viewport.Add(new UIButton { Text = text });
            button.SetFixedRect(rect.Position, rect.Size);
            return button;
        }

        public void Update(FakeInputState input, Vector2? screenSize = null)
        {
            Ui.Update(input, screenSize ?? new Vector2(800f, 600f), Dt);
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

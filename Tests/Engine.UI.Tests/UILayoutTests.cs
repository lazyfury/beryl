using System.Numerics;
using Engine.UI;

namespace Engine.UI.Tests;

public class UILayoutTests
{
    [Fact]
    public void Viewport_DefaultsToFullScreen_AndResolvesOnResize()
    {
        var viewport = new UIViewport();

        Assert.Equal(new UIRect(0f, 0f, 1280f, 720f), viewport.ResolveRect(new Vector2(1280f, 720f)));
        Assert.Equal(new UIRect(0f, 0f, 800f, 600f), viewport.ResolveRect(new Vector2(800f, 600f)));
        Assert.True(viewport.ClipContent == false);
        Assert.True(viewport.Visible);
    }

    [Fact]
    public void Viewport_AnchoredRects_StayRelativeToScreen()
    {
        var topLeft = new UIViewport
        {
            AnchorMin = new Vector2(0f, 0f),
            AnchorMax = new Vector2(0f, 0f),
            OffsetMin = new Vector2(16f, 16f),
            OffsetMax = new Vector2(256f, 136f),
        };

        var bottomRight = new UIViewport
        {
            AnchorMin = new Vector2(1f, 1f),
            AnchorMax = new Vector2(1f, 1f),
            OffsetMin = new Vector2(-176f, -176f),
            OffsetMax = new Vector2(-16f, -16f),
        };

        var centered = new UIViewport
        {
            AnchorMin = new Vector2(0.5f, 0.5f),
            AnchorMax = new Vector2(0.5f, 0.5f),
            OffsetMin = new Vector2(-300f, -200f),
            OffsetMax = new Vector2(300f, 200f),
        };

        Assert.Equal(new UIRect(16f, 16f, 240f, 120f), topLeft.ResolveRect(new Vector2(1280f, 720f)));
        Assert.Equal(new UIRect(16f, 16f, 240f, 120f), topLeft.ResolveRect(new Vector2(800f, 600f)));

        Assert.Equal(new UIRect(1104f, 544f, 160f, 160f), bottomRight.ResolveRect(new Vector2(1280f, 720f)));
        Assert.Equal(new UIRect(624f, 424f, 160f, 160f), bottomRight.ResolveRect(new Vector2(800f, 600f)));

        Assert.Equal(new UIRect(100f, 100f, 600f, 400f), centered.ResolveRect(new Vector2(800f, 600f)));
        Assert.Equal(new UIRect(340f, 160f, 600f, 400f), centered.ResolveRect(new Vector2(1280f, 720f)));
    }

    [Fact]
    public void Viewport_StretchAnchors_ResolveInsets()
    {
        var viewport = new UIViewport
        {
            AnchorMin = Vector2.Zero,
            AnchorMax = Vector2.One,
            OffsetMin = new Vector2(20f, 30f),
            OffsetMax = new Vector2(-20f, -30f),
        };

        Assert.Equal(new UIRect(20f, 30f, 760f, 540f), viewport.ResolveRect(new Vector2(800f, 600f)));
    }

    [Fact]
    public void Viewport_RejectsInvalidInputsAndNegativeSize()
    {
        var viewport = new UIViewport();
        Assert.Throws<ArgumentOutOfRangeException>(() => viewport.ResolveRect(Vector2.Zero));
        Assert.Throws<ArgumentOutOfRangeException>(() => viewport.ResolveRect(new Vector2(float.NaN, 100f)));
        Assert.Throws<ArgumentOutOfRangeException>(() => viewport.AnchorMin = new Vector2(-0.1f, 0f));
        Assert.Throws<ArgumentOutOfRangeException>(() => viewport.AnchorMax = new Vector2(1.5f, 1f));
        Assert.Throws<ArgumentOutOfRangeException>(() => viewport.OffsetMin = new Vector2(float.PositiveInfinity, 0f));

        var inverted = new UIViewport
        {
            AnchorMin = Vector2.Zero,
            AnchorMax = Vector2.Zero,
            OffsetMin = new Vector2(100f, 100f),
            OffsetMax = new Vector2(50f, 50f),
        };

        Assert.Throws<InvalidOperationException>(() => inverted.ResolveRect(new Vector2(800f, 600f)));
    }

    [Fact]
    public void Elements_ResolveRelativeToParentAnchorsAndOffsets()
    {
        var viewport = new UIViewport
        {
            AnchorMin = Vector2.Zero,
            AnchorMax = Vector2.Zero,
            OffsetMin = new Vector2(10f, 20f),
            OffsetMax = new Vector2(110f, 70f), // 100x50 at (10,20)
        };

        var panel = viewport.Add(new UIPanel { Name = "Panel" });
        panel.SetAnchoredRect(Vector2.Zero, Vector2.One, Vector2.Zero, Vector2.Zero);

        var centered = panel.AddChild(new UIPanel { Name = "Centered" });
        centered.SetAnchoredRect(
            new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f),
            new Vector2(-10f, -5f),
            new Vector2(10f, 5f));

        var fixedChild = centered.AddChild(new UIPanel { Name = "Fixed" });
        fixedChild.SetFixedRect(Vector2.Zero, new Vector2(20f, 20f));

        viewport.ResolveLayout(new Vector2(800f, 600f));

        Assert.Equal(new UIRect(10f, 20f, 100f, 50f), panel.ResolvedRect);
        Assert.Equal(new UIRect(50f, 40f, 20f, 10f), centered.ResolvedRect);
        Assert.Equal(new UIRect(50f, 40f, 20f, 20f), fixedChild.ResolvedRect);
    }

    [Fact]
    public void Element_Validation_Works()
    {
        var element = new UIPanel();

        Assert.Throws<ArgumentNullException>(() => element.AddChild<UIPanel>(null!));
        Assert.Throws<InvalidOperationException>(() => element.AddChild(element));
        Assert.Throws<ArgumentOutOfRangeException>(() => element.SetFixedRect(Vector2.Zero, new Vector2(-1f, 1f)));
        Assert.Throws<ArgumentOutOfRangeException>(() => element.AnchorMin = new Vector2(2f, 0f));

        var child = element.AddChild(new UIPanel());
        Assert.Same(element, child.Parent);
        Assert.Throws<InvalidOperationException>(() => element.AddChild(new UIPanel()).AddChild<UIPanel>(child));
        Assert.True(element.RemoveChild(child));
        Assert.Null(child.Parent);
    }
}

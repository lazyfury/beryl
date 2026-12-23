using System.Numerics;
using Engine.Rendering;

namespace Engine.Rendering.Tests;

public class Camera2DTests
{
    [Fact]
    public void Defaults_CenterOriginWithTenUnitHalfHeight()
    {
        var camera = new Camera2D();

        Assert.Equal(Vector2.Zero, camera.Position);
        Assert.Equal(10f, camera.OrthographicSize);
    }

    [Fact]
    public void ViewProjection_MapsCameraPositionToCenter_AndExtentToClipEdges()
    {
        var camera = new Camera2D
        {
            Position = new Vector2(5f, -2f),
            OrthographicSize = 10f,
        };
        const float aspect = 16f / 9f;

        var viewProjection = camera.GetViewProjectionMatrix(aspect);

        var center = Vector4.Transform(new Vector4(camera.Position.X, camera.Position.Y, 0f, 1f), viewProjection);
        Assert.Equal(0f, center.X / center.W, 5);
        Assert.Equal(0f, center.Y / center.W, 5);
        Assert.InRange(center.Z / center.W, 0f, 1f);

        var topRight = Vector4.Transform(
            new Vector4(camera.Position.X + (10f * aspect), camera.Position.Y + 10f, 0f, 1f),
            viewProjection);
        Assert.Equal(1f, topRight.X / topRight.W, 4);
        Assert.Equal(1f, topRight.Y / topRight.W, 4);

        var bottomLeft = Vector4.Transform(
            new Vector4(camera.Position.X - (10f * aspect), camera.Position.Y - 10f, 0f, 1f),
            viewProjection);
        Assert.Equal(-1f, bottomLeft.X / bottomLeft.W, 4);
        Assert.Equal(-1f, bottomLeft.Y / bottomLeft.W, 4);
    }

    [Fact]
    public void GetProjectionMatrix_RejectsInvalidInputs()
    {
        Assert.Throws<InvalidOperationException>(() =>
            new Camera2D { OrthographicSize = 0f }.GetProjectionMatrix(1f));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new Camera2D().GetProjectionMatrix(0f));
    }

    [Fact]
    public void ScreenToWorld_MapsViewportCornersAndCenter()
    {
        var camera = new Camera2D { Position = Vector2.Zero, OrthographicSize = 6f };
        var viewport = new Vector2(800f, 600f); // aspect 4/3 -> half width 8

        Assert.Equal(new Vector2(-8f, 6f), camera.ScreenToWorld(new Vector2(0f, 0f), viewport));
        Assert.Equal(new Vector2(8f, 6f), camera.ScreenToWorld(new Vector2(800f, 0f), viewport));
        Assert.Equal(new Vector2(0f, 0f), camera.ScreenToWorld(new Vector2(400f, 300f), viewport));
        Assert.Equal(new Vector2(8f, -6f), camera.ScreenToWorld(new Vector2(800f, 600f), viewport));
    }

    [Fact]
    public void ScreenToWorld_RespectsCameraPositionAndZoom()
    {
        var camera = new Camera2D { Position = new Vector2(2f, -3f), OrthographicSize = 4f };
        var viewport = new Vector2(1000f, 500f); // aspect 2 -> half width 8

        Assert.Equal(new Vector2(2f, -3f), camera.ScreenToWorld(new Vector2(500f, 250f), viewport));
        Assert.Equal(new Vector2(-6f, 1f), camera.ScreenToWorld(new Vector2(0f, 0f), viewport));
    }

    [Fact]
    public void WorldToScreen_IsInverseOfScreenToWorld()
    {
        var camera = new Camera2D { Position = new Vector2(1.5f, -2.5f), OrthographicSize = 5f };
        var viewport = new Vector2(1280f, 720f);
        var screenPoints = new[]
        {
            new Vector2(0f, 0f),
            new Vector2(640f, 360f),
            new Vector2(1280f, 720f),
            new Vector2(123f, 456f),
        };

        foreach (var screenPoint in screenPoints)
        {
            var world = camera.ScreenToWorld(screenPoint, viewport);
            var roundTrip = camera.WorldToScreen(world, viewport);

            Assert.Equal(screenPoint.X, roundTrip.X, 3);
            Assert.Equal(screenPoint.Y, roundTrip.Y, 3);
        }
    }

    [Fact]
    public void ScreenMapping_RejectsInvalidViewportOrPosition()
    {
        var camera = new Camera2D();
        var viewport = new Vector2(800f, 600f);

        Assert.Throws<ArgumentOutOfRangeException>(() => camera.ScreenToWorld(Vector2.Zero, new Vector2(0f, 600f)));
        Assert.Throws<ArgumentOutOfRangeException>(() => camera.WorldToScreen(Vector2.Zero, new Vector2(800f, -1f)));
        Assert.Throws<ArgumentOutOfRangeException>(() => camera.ScreenToWorld(Vector2.Zero, new Vector2(float.NaN, 600f)));
        Assert.Throws<ArgumentOutOfRangeException>(() => camera.ScreenToWorld(new Vector2(float.PositiveInfinity, 0f), viewport));
        Assert.Throws<InvalidOperationException>(() =>
            new Camera2D { OrthographicSize = 0f }.ScreenToWorld(Vector2.Zero, viewport));
    }

    [Fact]
    public void GetVisibleWorldBounds_RespectsPositionAspectAndSize()
    {
        var camera = new Camera2D { Position = new Vector2(5f, -3f), OrthographicSize = 10f };
        var bounds = camera.GetVisibleWorldBounds(16f / 9f);

        Assert.Equal(5f - (10f * 16f / 9f), bounds.MinX, 4);
        Assert.Equal(5f + (10f * 16f / 9f), bounds.MaxX, 4);
        Assert.Equal(-13f, bounds.MinY, 4);
        Assert.Equal(7f, bounds.MaxY, 4);
        Assert.Equal(new Vector2(bounds.MaxX - bounds.MinX, 20f), bounds.Size);
        Assert.True(bounds.Contains(new Vector2(5f, -3f)));
        Assert.False(bounds.Contains(new Vector2(100f, 0f)));

        var touching = new WorldBounds2D(bounds.MaxX, -1f, bounds.MaxX + 2f, 1f);
        Assert.True(bounds.Intersects(touching));
        Assert.False(bounds.Intersects(new WorldBounds2D(bounds.MaxX + 0.1f, -1f, bounds.MaxX + 2f, 1f)));

        Assert.Throws<ArgumentOutOfRangeException>(() => camera.GetVisibleWorldBounds(0f));
        Assert.Throws<ArgumentOutOfRangeException>(() => camera.GetVisibleWorldBounds(float.NaN));
        Assert.Throws<InvalidOperationException>(() => new Camera2D { OrthographicSize = 0f }.GetVisibleWorldBounds(1f));
        Assert.Throws<InvalidOperationException>(() => new Camera2D { OrthographicSize = float.PositiveInfinity }.GetVisibleWorldBounds(1f));
    }
}

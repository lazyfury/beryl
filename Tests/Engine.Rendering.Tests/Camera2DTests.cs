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
}

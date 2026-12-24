using System.Numerics;
using Engine.Mathematics;

namespace Engine.Mathematics.Tests;

public class Polygon2DTests
{
    [Fact]
    public void Constructor_CopiesPoints_ComputesAreaAndClosedEdges()
    {
        var source = new List<Vector2>
        {
            new(0f, 0f),
            new(2f, 0f),
            new(2f, 3f),
            new(0f, 3f),
        };

        var polygon = new Polygon2D(source);
        source[0] = new Vector2(99f, 99f);

        Assert.Equal(4, polygon.Count);
        Assert.Equal(6f, polygon.Area, 4);
        Assert.Equal(new Vector2(0f, 0f), polygon.Points[0]);
        Assert.Equal(4, polygon.PointSpan.Length);
        Assert.Equal((new Vector2(2f, 0f), new Vector2(2f, 3f)), polygon.GetEdge(1));
        Assert.Equal((new Vector2(0f, 3f), new Vector2(0f, 0f)), polygon.GetEdge(3));
        Assert.Throws<NotSupportedException>(() => ((IList<Vector2>)polygon.Points).Add(Vector2.One));
        Assert.Throws<ArgumentOutOfRangeException>(() => polygon.GetEdge(4));
    }

    [Fact]
    public void ConcavePolygon_IsSupported()
    {
        var polygon = new Polygon2D(
        [
            new Vector2(0f, 1f),
            new Vector2(1f, 0f),
            new Vector2(0.25f, 0f),
            new Vector2(0.25f, -1f),
            new Vector2(-0.25f, -1f),
            new Vector2(-0.25f, 0f),
            new Vector2(-1f, 0f),
        ]);

        Assert.Equal(7, polygon.Count);
        Assert.True(polygon.Area > 0f);
    }

    [Fact]
    public void Constructor_RejectsInvalidPoints()
    {
        Assert.Throws<ArgumentNullException>(() => new Polygon2D(null!));
        Assert.Throws<ArgumentException>(() => new Polygon2D([Vector2.Zero, Vector2.One]));
        Assert.Throws<ArgumentOutOfRangeException>(() => new Polygon2D(
            [Vector2.Zero, new Vector2(1f, 0f), new Vector2(float.NaN, 1f)]));
        Assert.Throws<ArgumentOutOfRangeException>(() => new Polygon2D(
            [Vector2.Zero, new Vector2(1f, 0f), new Vector2(0f, float.PositiveInfinity)]));
        Assert.Throws<ArgumentException>(() => new Polygon2D(
            [Vector2.Zero, new Vector2(1f, 0f), new Vector2(2f, 0f)]));
        Assert.Throws<ArgumentException>(() => new Polygon2D(
            [Vector2.Zero, new Vector2(1e38f, 0f), new Vector2(0f, 1e38f)]));
    }
}

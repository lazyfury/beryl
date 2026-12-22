using Engine.Mathematics;

namespace Engine.Mathematics.Tests;

public class ColorTests
{
    [Fact]
    public void Constructor_DefaultsAlphaToOne()
    {
        var color = new Color(0.1f, 0.2f, 0.3f);

        Assert.Equal(0.1f, color.R);
        Assert.Equal(0.2f, color.G);
        Assert.Equal(0.3f, color.B);
        Assert.Equal(1f, color.A);
    }

    [Fact]
    public void FromBytes_MapsToUnitRange()
    {
        var color = Color.FromBytes(255, 128, 0, 51);

        Assert.Equal(1f, color.R, 5);
        Assert.Equal(128f / 255f, color.G, 5);
        Assert.Equal(0f, color.B, 5);
        Assert.Equal(51f / 255f, color.A, 5);
    }

    [Fact]
    public void ToVector4_AndFromVector4_RoundTrip()
    {
        var color = new Color(0.25f, 0.5f, 0.75f, 0.125f);

        var vector = color.ToVector4();

        Assert.Equal(color, Color.FromVector4(vector));
        Assert.Equal(0.25f, vector.X);
        Assert.Equal(0.5f, vector.Y);
        Assert.Equal(0.75f, vector.Z);
        Assert.Equal(0.125f, vector.W);
    }

    [Fact]
    public void Constants_HaveExpectedValues()
    {
        Assert.Equal(new Color(0f, 0f, 0f, 1f), Color.Black);
        Assert.Equal(new Color(1f, 1f, 1f, 1f), Color.White);
        Assert.Equal(new Color(0f, 0f, 0f, 0f), Color.Transparent);
    }
}

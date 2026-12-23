using Engine.Assets;

namespace Engine.Assets.Tests;

public class AssetPathTests
{
    [Fact]
    public void Parse_NormalizesSeparators()
    {
        var path = AssetPath.Parse("Textures\\sprites\\hero.png");

        Assert.True(path.IsValid);
        Assert.Equal("Textures/sprites/hero.png", path.Value);
        Assert.Equal("Textures/sprites/hero.png", path.ToString());
    }

    [Fact]
    public void Equality_IsOrdinalAcrossNormalizedSeparators()
    {
        var first = AssetPath.Parse("Textures/hero.png");
        var second = AssetPath.Parse("Textures\\hero.png");
        var third = AssetPath.Parse("Textures/other.png");

        Assert.Equal(first, second);
        Assert.Equal(first.GetHashCode(), second.GetHashCode());
        Assert.True(first == second);
        Assert.False(first != second);
        Assert.NotEqual(first, third);
        Assert.True(first != third);
        Assert.False(first.Equals(null));
    }

    [Fact]
    public void DefaultInstance_IsInvalid()
    {
        var path = default(AssetPath);

        Assert.False(path.IsValid);
        Assert.Throws<InvalidOperationException>(() => path.Value);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("/absolute/path.png")]
    [InlineData("../secret.png")]
    [InlineData("Textures/../secret.png")]
    [InlineData("./hero.png")]
    [InlineData("Textures//hero.png")]
    [InlineData("Textures/")]
    [InlineData("C:/Windows/hero.png")]
    [InlineData("C:\\Windows\\hero.png")]
    public void Parse_InvalidPath_ThrowsArgumentException(string invalidPath)
    {
        Assert.ThrowsAny<ArgumentException>(() => AssetPath.Parse(invalidPath));
    }

    [Fact]
    public void Parse_Null_ThrowsArgumentException()
    {
        Assert.ThrowsAny<ArgumentException>(() => AssetPath.Parse(null!));
    }

    [Theory]
    [InlineData("Textures/hero:stream.png")]
    [InlineData("Textures/\0bad.png")]
    [InlineData("CON")]
    [InlineData("Textures/NUL.txt")]
    [InlineData("COM1")]
    [InlineData("Textures/LPT9")]
    public void Parse_ReservedOrControlCharacters_ThrowsArgumentException(string invalidPath)
    {
        Assert.ThrowsAny<ArgumentException>(() => AssetPath.Parse(invalidPath));
    }

    [Fact]
    public void Parse_SimilarToReservedName_IsAllowed()
    {
        var path = AssetPath.Parse("Textures/console.png");
        Assert.Equal("Textures/console.png", path.Value);
    }
}

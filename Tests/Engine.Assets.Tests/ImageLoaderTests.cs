using Engine.Assets;

namespace Engine.Assets.Tests;

public class ImageLoaderTests
{
    // A 2x2 PNG: row 0 = red, green; row 1 = blue, white (RGBA8).
    private const string TinyPngBase64 =
        "iVBORw0KGgoAAAANSUhEUgAAAAIAAAACCAYAAABytg0kAAAAEklEQVR42mP4z8DwHwyBNBgAAEnICfcD2WTxAAAAAElFTkSuQmCC";

    [Fact]
    public void LoadFromMemory_DecodesRgbaPixels()
    {
        var bytes = Convert.FromBase64String(TinyPngBase64);

        var image = ImageLoader.LoadFromMemory(bytes);

        Assert.Equal(2, image.Width);
        Assert.Equal(2, image.Height);

        var pixels = image.RgbaPixels.Span;
        Assert.Equal(16, pixels.Length);

        Assert.Equal(new byte[] { 255, 0, 0, 255 }, pixels[..4].ToArray());
        Assert.Equal(new byte[] { 0, 255, 0, 255 }, pixels[4..8].ToArray());
        Assert.Equal(new byte[] { 0, 0, 255, 255 }, pixels[8..12].ToArray());
        Assert.Equal(new byte[] { 255, 255, 255, 255 }, pixels[12..16].ToArray());
    }

    [Fact]
    public void LoadFromMemory_InvalidData_ThrowsAssetLoadException()
    {
        Assert.Throws<AssetLoadException>(() => ImageLoader.LoadFromMemory([1, 2, 3, 4]));
    }

    [Fact]
    public void Load_MissingFile_ThrowsAssetLoadException()
    {
        var path = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.png");

        Assert.Throws<AssetLoadException>(() => ImageLoader.Load(path));
    }

    [Fact]
    public void Load_RejectsEmptyPath()
    {
        Assert.Throws<ArgumentException>(() => ImageLoader.Load(string.Empty));
    }

    [Fact]
    public void ImageData_ValidatesDimensionsAndLength()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new ImageData(0, 1, ReadOnlyMemory<byte>.Empty));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ImageData(1, 0, ReadOnlyMemory<byte>.Empty));
        Assert.Throws<ArgumentException>(() => new ImageData(2, 2, new byte[3]));
        Assert.Throws<ArgumentException>(() => new ImageData(1, 1, new byte[3]));
    }

    [Fact]
    public void LoadFromMemory_ExceedingLimits_ThrowsAssetLoadException()
    {
        var bytes = Convert.FromBase64String(TinyPngBase64);

        Assert.Throws<AssetLoadException>(() =>
            ImageLoader.LoadFromMemory(bytes, new AssetLoadLimits(maxFileBytes: 8)));
        Assert.Throws<AssetLoadException>(() =>
            ImageLoader.LoadFromMemory(bytes, new AssetLoadLimits(maxImageDimension: 1)));
        Assert.Throws<AssetLoadException>(() =>
            ImageLoader.LoadFromMemory(bytes, new AssetLoadLimits(maxImagePixels: 3)));

        var image = ImageLoader.LoadFromMemory(bytes, new AssetLoadLimits(
            maxFileBytes: 1024,
            maxImageDimension: 2,
            maxImagePixels: 4));
        Assert.Equal(2, image.Width);
        Assert.Equal(2, image.Height);
    }

    [Fact]
    public void Load_ExceedingFileSizeLimit_ThrowsAssetLoadException()
    {
        var path = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.png");
        File.WriteAllBytes(path, Convert.FromBase64String(TinyPngBase64));

        try
        {
            Assert.Throws<AssetLoadException>(() =>
                ImageLoader.Load(path, new AssetLoadLimits(maxFileBytes: 8)));
        }
        finally
        {
            File.Delete(path);
        }
    }
}

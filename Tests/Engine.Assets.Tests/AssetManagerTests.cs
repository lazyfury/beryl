using Engine.Assets;

namespace Engine.Assets.Tests;

public class AssetManagerTests
{
    private static readonly string Root = Path.Combine(Path.GetTempPath(), "mygameengine-assets-tests");

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Constructor_InvalidRoot_ThrowsArgumentException(string? root)
    {
        Assert.ThrowsAny<ArgumentException>(() => new AssetManager(root!));
    }

    [Fact]
    public void Constructor_ResolvesContentRootToFullPath()
    {
        var manager = new AssetManager(Path.Combine(Root, "sub", ".."));

        Assert.Equal(Path.GetFullPath(Path.Combine(Root, "sub", "..")), manager.ContentRoot);
        Assert.Equal(0, manager.LoadedAssetCount);
        Assert.False(manager.IsDisposed);
    }

    [Fact]
    public void RegisterLoader_RejectsNullAndDuplicateRegistration()
    {
        using var manager = new AssetManager(Root);
        var loader = new FakeLoader<TestAsset>(_ => new TestAsset());

        Assert.Throws<ArgumentNullException>(() => manager.RegisterLoader<TestAsset>(null!));

        manager.RegisterLoader(loader);
        Assert.Throws<InvalidOperationException>(() => manager.RegisterLoader(new FakeLoader<TestAsset>(_ => new TestAsset())));
    }

    [Fact]
    public void Load_WithoutRegisteredLoader_ThrowsInvalidOperationException()
    {
        using var manager = new AssetManager(Root);

        Assert.Throws<InvalidOperationException>(() => manager.Load<TestAsset>("Textures/hero.png"));
    }

    [Fact]
    public void Load_InvalidPath_ThrowsBeforeInvokingLoader()
    {
        using var manager = new AssetManager(Root);
        var loader = new FakeLoader<TestAsset>(_ => new TestAsset());
        manager.RegisterLoader(loader);

        Assert.ThrowsAny<ArgumentException>(() => manager.Load<TestAsset>("../escape.png"));
        Assert.ThrowsAny<ArgumentException>(() => manager.Load<TestAsset>("Textures/file:stream.png"));
        Assert.ThrowsAny<ArgumentException>(() => manager.Load<TestAsset>("CON"));
        Assert.Equal(0, loader.LoadCount);
    }

    [Fact]
    public void Load_SymlinkEscapingContentRoot_IsRejectedBeforeInvokingLoader()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        var root = Path.Combine(Path.GetTempPath(), $"beryl-assets-symlink-{Guid.NewGuid():N}");
        var outside = Path.Combine(Path.GetTempPath(), $"beryl-assets-outside-{Guid.NewGuid():N}.txt");
        Directory.CreateDirectory(root);
        File.WriteAllText(outside, "outside");

        try
        {
            var linkPath = Path.Combine(root, "escape.txt");
            File.CreateSymbolicLink(linkPath, outside);
            var directoryLink = Path.Combine(root, "escapeDir");
            Directory.CreateSymbolicLink(directoryLink, Path.GetDirectoryName(outside)!);

            using var manager = new AssetManager(root);
            var loader = new FakeLoader<TestAsset>(_ => new TestAsset());
            manager.RegisterLoader(loader);

            Assert.ThrowsAny<ArgumentException>(() => manager.Load<TestAsset>("escape.txt"));
            Assert.ThrowsAny<ArgumentException>(() =>
                manager.Load<TestAsset>($"escapeDir/{Path.GetFileName(outside)}"));
            Assert.Equal(0, loader.LoadCount);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
            File.Delete(outside);
        }
    }

    [Fact]
    public void Load_SameTypeAndPath_SharesInstanceAndInvokesLoaderOnce()
    {
        using var manager = new AssetManager(Root);
        var loader = new FakeLoader<TestAsset>(_ => new TestAsset());
        manager.RegisterLoader(loader);

        using var first = manager.Load<TestAsset>("Textures\\hero.png");
        using var second = manager.Load<TestAsset>("Textures/hero.png");

        Assert.Same(first.Asset, second.Asset);
        Assert.Equal(1, loader.LoadCount);
        Assert.Equal(1, manager.LoadedAssetCount);
        Assert.Equal(
            Path.Combine(manager.ContentRoot, "Textures", "hero.png"),
            loader.LastFullPath);
    }

    [Fact]
    public void Load_DifferentPathsOrTypes_LoadSeparately()
    {
        using var manager = new AssetManager(Root);
        var firstLoader = new FakeLoader<TestAsset>(_ => new TestAsset());
        var secondLoader = new FakeLoader<OtherAsset>(_ => new OtherAsset());
        manager.RegisterLoader(firstLoader);
        manager.RegisterLoader(secondLoader);

        using var first = manager.Load<TestAsset>("Textures/hero.png");
        using var second = manager.Load<TestAsset>("Textures/other.png");
        using var third = manager.Load<OtherAsset>("Textures/hero.png");

        Assert.NotSame(first.Asset, second.Asset);
        Assert.Equal(2, firstLoader.LoadCount);
        Assert.Equal(1, secondLoader.LoadCount);
        Assert.Equal(3, manager.LoadedAssetCount);
        Assert.NotNull(third.Asset);
    }

    [Fact]
    public void LastHandleDisposal_DisposesAndEvictsAsset_ThenReloadCreatesNewInstance()
    {
        using var manager = new AssetManager(Root);
        var instances = new List<TestAsset>();
        var loader = new FakeLoader<TestAsset>(_ =>
        {
            var asset = new TestAsset();
            instances.Add(asset);
            return asset;
        });
        manager.RegisterLoader(loader);

        var first = manager.Load<TestAsset>("Textures/hero.png");
        var second = manager.Load<TestAsset>("Textures/hero.png");
        var asset = first.Asset;

        first.Dispose();
        Assert.Equal(0, asset.DisposeCount);
        Assert.Equal(1, manager.LoadedAssetCount);
        Assert.False(second.IsDisposed);

        second.Dispose();
        Assert.Equal(1, asset.DisposeCount);
        Assert.Equal(0, manager.LoadedAssetCount);
        Assert.True(second.IsDisposed);

        using var reloaded = manager.Load<TestAsset>("Textures/hero.png");
        Assert.NotSame(asset, reloaded.Asset);
        Assert.Equal(2, loader.LoadCount);
        Assert.Equal(2, instances.Count);
        Assert.Equal(0, reloaded.Asset.DisposeCount);
    }

    [Fact]
    public void HandleDisposal_IsIdempotent_AndAssetAccessThrows()
    {
        using var manager = new AssetManager(Root);
        manager.RegisterLoader(new FakeLoader<TestAsset>(_ => new TestAsset()));

        var handle = manager.Load<TestAsset>("Textures/hero.png");
        var asset = handle.Asset;

        handle.Dispose();
        handle.Dispose();

        Assert.True(handle.IsDisposed);
        Assert.Throws<ObjectDisposedException>(() => handle.Asset);
        Assert.Equal(1, asset.DisposeCount);
    }

    [Fact]
    public void FailedLoad_IsNotCached_AndCanRetry()
    {
        using var manager = new AssetManager(Root);
        var shouldFail = true;
        var loader = new FakeLoader<TestAsset>(_ =>
        {
            if (shouldFail)
            {
                throw new AssetLoadException("decode failed");
            }

            return new TestAsset();
        });
        manager.RegisterLoader(loader);

        Assert.Throws<AssetLoadException>(() => manager.Load<TestAsset>("Textures/hero.png"));
        Assert.Equal(0, manager.LoadedAssetCount);

        shouldFail = false;

        using var handle = manager.Load<TestAsset>("Textures/hero.png");
        Assert.NotNull(handle.Asset);
        Assert.Equal(2, loader.LoadCount);
        Assert.Equal(1, manager.LoadedAssetCount);
    }

    [Fact]
    public void LoaderReturningNull_ThrowsAssetLoadException_AndIsNotCached()
    {
        using var manager = new AssetManager(Root);
        manager.RegisterLoader(new FakeLoader<TestAsset>(_ => null!));

        Assert.Throws<AssetLoadException>(() => manager.Load<TestAsset>("Textures/hero.png"));
        Assert.Equal(0, manager.LoadedAssetCount);
    }

    [Fact]
    public void ManagerDisposal_DisposesRemainingAssets_AndInvalidatesHandles()
    {
        var manager = new AssetManager(Root);
        manager.RegisterLoader(new FakeLoader<TestAsset>(_ => new TestAsset()));

        var handle = manager.Load<TestAsset>("Textures/hero.png");
        var asset = handle.Asset;

        manager.Dispose();

        Assert.True(manager.IsDisposed);
        Assert.Equal(1, asset.DisposeCount);
        Assert.Equal(0, manager.LoadedAssetCount);
        Assert.True(handle.IsDisposed);
        Assert.Throws<ObjectDisposedException>(() => handle.Asset);
        handle.Dispose();
        Assert.Equal(1, asset.DisposeCount);

        Assert.Throws<ObjectDisposedException>(() => manager.Load<TestAsset>("Textures/hero.png"));
        Assert.Throws<ObjectDisposedException>(() => manager.RegisterLoader(new FakeLoader<TestAsset>(_ => new TestAsset())));
        manager.Dispose();
    }

    [Fact]
    public void ManagerDisposal_DisposesAllAssets_EvenWhenOneThrows()
    {
        var manager = new AssetManager(Root);
        manager.RegisterLoader(new FakeLoader<TestAsset>(path => path.EndsWith("bad.png", StringComparison.Ordinal)
            ? new TestAsset { ThrowOnDispose = true }
            : new TestAsset()));

        var badHandle = manager.Load<TestAsset>("Textures/bad.png");
        var goodHandle = manager.Load<TestAsset>("Textures/good.png");
        var bad = badHandle.Asset;
        var good = goodHandle.Asset;

        Assert.Throws<InvalidOperationException>(() => manager.Dispose());

        Assert.Equal(1, bad.DisposeCount);
        Assert.Equal(1, good.DisposeCount);
        Assert.Equal(0, manager.LoadedAssetCount);
        Assert.True(manager.IsDisposed);
    }

    private sealed class TestAsset : IDisposable
    {
        public bool ThrowOnDispose { get; init; }

        public int DisposeCount { get; private set; }

        public void Dispose()
        {
            DisposeCount++;

            if (ThrowOnDispose)
            {
                throw new InvalidOperationException("asset dispose failed");
            }
        }
    }

    private sealed class OtherAsset;

    private sealed class FakeLoader<T>(Func<string, T> factory) : IAssetLoader<T>
        where T : class
    {
        private readonly Func<string, T> _factory = factory;

        public int LoadCount { get; private set; }

        public string? LastFullPath { get; private set; }

        public T Load(string fullPath)
        {
            LoadCount++;
            LastFullPath = fullPath;
            return _factory(fullPath);
        }
    }
}

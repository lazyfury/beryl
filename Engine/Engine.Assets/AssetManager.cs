using System.Runtime.ExceptionServices;

namespace Engine.Assets;

/// <summary>
/// Owns the asset cache and typed loaders for a content root directory. Assets are identified by
/// <c>(typeof(T), AssetPath)</c> and shared between handles; each handle holds one reference.
/// Single-threaded; all calls (including GPU-backed loads and disposal) must run on the thread
/// that owns the graphics context, before that context is destroyed.
/// </summary>
public sealed class AssetManager : IDisposable
{
    private readonly string _contentRoot;
    private readonly Dictionary<Type, object> _loaders = [];
    private readonly Dictionary<AssetKey, CacheEntry> _cache = [];
    private bool _disposed;

    /// <summary>Creates an asset manager rooted at <paramref name="contentRoot"/>.</summary>
    /// <param name="contentRoot">Directory that contains all assets; resolved to an absolute path.</param>
    /// <exception cref="ArgumentException">Thrown when <paramref name="contentRoot"/> is null, empty or whitespace.</exception>
    public AssetManager(string contentRoot)
    {
        ArgumentException.ThrowIfNullOrEmpty(contentRoot);

        if (string.IsNullOrWhiteSpace(contentRoot))
        {
            throw new ArgumentException("Content root must not be whitespace.", nameof(contentRoot));
        }

        _contentRoot = Path.TrimEndingDirectorySeparator(Path.GetFullPath(contentRoot));
    }

    /// <summary>Gets the absolute content root directory used to resolve asset paths.</summary>
    public string ContentRoot => _contentRoot;

    /// <summary>Gets the number of assets currently held in the cache.</summary>
    public int LoadedAssetCount => _cache.Count;

    /// <summary>Gets whether this manager has been disposed.</summary>
    public bool IsDisposed => _disposed;

    /// <summary>Registers the loader used for assets of type <typeparamref name="T"/>.</summary>
    /// <param name="loader">Loader implementation; must not be null.</param>
    /// <typeparam name="T">Asset type produced by the loader.</typeparam>
    /// <exception cref="ObjectDisposedException">Thrown when the manager has been disposed.</exception>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="loader"/> is null.</exception>
    /// <exception cref="InvalidOperationException">Thrown when a loader is already registered for <typeparamref name="T"/>.</exception>
    public void RegisterLoader<T>(IAssetLoader<T> loader)
        where T : class
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(loader);

        if (_loaders.ContainsKey(typeof(T)))
        {
            throw new InvalidOperationException(
                $"A loader for asset type '{typeof(T).Name}' is already registered.");
        }

        _loaders[typeof(T)] = loader;
    }

    /// <summary>
    /// Loads an asset or returns a new handle to the cached instance. Repeated loads for the same
    /// type and normalized path increment the reference count instead of invoking the loader again.
    /// </summary>
    /// <typeparam name="T">Asset type; a loader must be registered for it.</typeparam>
    /// <param name="relativePath">Content-relative path validated by <see cref="AssetPath.Parse"/>.</param>
    /// <returns>A disposable handle holding one reference to the asset.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the manager has been disposed.</exception>
    /// <exception cref="ArgumentException">Thrown when the path is invalid.</exception>
    /// <exception cref="InvalidOperationException">Thrown when no loader is registered for <typeparamref name="T"/>.</exception>
    /// <exception cref="AssetLoadException">Thrown when the loader returns null or fails to load.</exception>
    public AssetHandle<T> Load<T>(string relativePath)
        where T : class
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        var path = AssetPath.Parse(relativePath);
        var key = new AssetKey(typeof(T), path);

        if (_cache.TryGetValue(key, out var cached))
        {
            cached.ReferenceCount++;
            return new AssetHandle<T>(this, key, (T)cached.Asset);
        }

        if (!_loaders.TryGetValue(typeof(T), out var registered))
        {
            throw new InvalidOperationException(
                $"No asset loader is registered for type '{typeof(T).Name}'.");
        }

        var loader = (IAssetLoader<T>)registered;
        var fullPath = ResolveFullPath(path);
        var asset = loader.Load(fullPath) ?? throw new AssetLoadException(
                $"The loader for asset type '{typeof(T).Name}' returned null for '{path}' ({fullPath}).");
        _cache[key] = new CacheEntry(asset, 1);
        return new AssetHandle<T>(this, key, asset);
    }

    /// <summary>
    /// Disposes all remaining cached assets, clears the cache, and invalidates outstanding handles.
    /// Handles may still be disposed safely afterwards. Idempotent.
    /// </summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;

        var entries = _cache.Values.ToArray();
        _cache.Clear();
        _loaders.Clear();

        List<Exception>? exceptions = null;

        foreach (var entry in entries)
        {
            if (entry.Asset is not IDisposable disposable)
            {
                continue;
            }

            try
            {
                disposable.Dispose();
            }
            catch (Exception exception)
            {
                exceptions ??= [];
                exceptions.Add(exception);
            }
        }

        if (exceptions is { Count: 1 })
        {
            ExceptionDispatchInfo.Capture(exceptions[0]).Throw();
        }

        if (exceptions is { Count: > 1 })
        {
            throw new AggregateException("One or more cached assets failed to dispose.", exceptions);
        }
    }

    internal void Release(AssetKey key)
    {
        if (_disposed)
        {
            return;
        }

        if (!_cache.TryGetValue(key, out var entry))
        {
            return;
        }

        entry.ReferenceCount--;
        if (entry.ReferenceCount > 0)
        {
            return;
        }

        _cache.Remove(key);

        if (entry.Asset is IDisposable disposable)
        {
            disposable.Dispose();
        }
    }

    private string ResolveFullPath(AssetPath path)
    {
        var platformPath = path.Value.Replace('/', Path.DirectorySeparatorChar);
        var fullPath = Path.GetFullPath(Path.Combine(_contentRoot, platformPath));

        if (!IsWithinContentRoot(fullPath))
        {
            throw new ArgumentException($"Asset path '{path}' resolves outside the content root.", nameof(path));
        }

        // Resolve symlinks/junctions along the existing path so links inside the content root cannot
        // escape it. Missing files are allowed here and fail later in the loader with a read error.
        var relative = Path.GetRelativePath(_contentRoot, fullPath);
        var segments = relative.Split(
            [Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar],
            StringSplitOptions.RemoveEmptyEntries);
        var current = _contentRoot;

        foreach (var segment in segments)
        {
            current = Path.Combine(current, segment);

            if (Directory.Exists(current))
            {
                var linkTarget = new DirectoryInfo(current).ResolveLinkTarget(returnFinalTarget: true);
                if (linkTarget is not null)
                {
                    var resolved = Path.GetFullPath(linkTarget.FullName);
                    if (!IsWithinContentRoot(resolved))
                    {
                        throw new ArgumentException($"Asset path '{path}' traverses a link outside the content root.", nameof(path));
                    }

                    current = resolved;
                }
            }
            else if (File.Exists(current))
            {
                var linkTarget = new FileInfo(current).ResolveLinkTarget(returnFinalTarget: true);
                if (linkTarget is not null)
                {
                    var resolved = Path.GetFullPath(linkTarget.FullName);
                    if (!IsWithinContentRoot(resolved))
                    {
                        throw new ArgumentException($"Asset path '{path}' traverses a link outside the content root.", nameof(path));
                    }

                    current = resolved;
                }
            }
        }

        return fullPath;
    }

    private bool IsWithinContentRoot(string fullPath)
    {
        var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        var rootWithSeparator = _contentRoot.EndsWith(Path.DirectorySeparatorChar)
            ? _contentRoot
            : _contentRoot + Path.DirectorySeparatorChar;
        return fullPath.StartsWith(rootWithSeparator, comparison);
    }

    internal readonly record struct AssetKey(Type AssetType, AssetPath Path);

    private sealed class CacheEntry(object asset, int referenceCount)
    {
        public object Asset { get; } = asset;

        public int ReferenceCount { get; set; } = referenceCount;
    }
}

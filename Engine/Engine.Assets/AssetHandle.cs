namespace Engine.Assets;

/// <summary>
/// One reference-counted lease on a cached asset returned by <see cref="AssetManager.Load{T}"/>.
/// Disposing the handle releases the reference; when the last reference is released the cache
/// evicts the asset and disposes it if it implements <see cref="IDisposable"/>.
/// Handles must not outlive the <see cref="AssetManager"/> that created them.
/// </summary>
/// <typeparam name="T">Asset type.</typeparam>
public sealed class AssetHandle<T> : IDisposable
    where T : class
{
    private AssetManager? _manager;
    private T? _asset;

    internal AssetHandle(AssetManager manager, AssetManager.AssetKey key, T asset)
    {
        _manager = manager;
        Key = key;
        _asset = asset;
    }

    internal AssetManager.AssetKey Key { get; }

    /// <summary>Gets whether this handle or its owning manager has been disposed.</summary>
    public bool IsDisposed => _manager is null || _manager.IsDisposed;

    /// <summary>Gets the leased asset.</summary>
    /// <exception cref="ObjectDisposedException">Thrown when the handle or its manager has been disposed.</exception>
    public T Asset
    {
        get
        {
            var manager = _manager;
            if (manager is null || manager.IsDisposed)
            {
                throw new ObjectDisposedException(typeof(AssetHandle<T>).Name);
            }

            return _asset!;
        }
    }

    /// <summary>
    /// Releases this handle's reference. Idempotent; safe to call after the manager was disposed.
    /// </summary>
    public void Dispose()
    {
        var manager = _manager;
        if (manager is null)
        {
            return;
        }

        _manager = null;
        _asset = null;
        manager.Release(Key);
    }
}

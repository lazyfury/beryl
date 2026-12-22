namespace Engine.Assets;

/// <summary>
/// Loads one asset kind from a resolved absolute path. Loaders are registered per asset type with
/// <see cref="AssetManager"/> and run synchronously on the calling thread.
/// </summary>
/// <typeparam name="T">Asset type produced by this loader.</typeparam>
public interface IAssetLoader<T>
    where T : class
{
    /// <summary>Loads an asset from <paramref name="fullPath"/>.</summary>
    /// <param name="fullPath">Resolved absolute path under the manager's content root.</param>
    /// <returns>The loaded asset; must not be <see langword="null"/>.</returns>
    T Load(string fullPath);
}

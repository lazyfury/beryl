using Engine.Mathematics;

namespace Engine.Graphics;

/// <summary>
/// Backend-agnostic graphics device. All members must be called on the thread that owns
/// and has made current the associated graphics context.
/// </summary>
public interface IGraphicsDevice : IDisposable
{
    /// <summary>Gets whether <see cref="Initialize"/> has completed successfully.</summary>
    bool IsInitialized { get; }

    /// <summary>Gets information about the active backend. Valid after <see cref="Initialize"/>.</summary>
    GraphicsDeviceInfo Info { get; }

    /// <summary>
    /// Binds the device to the current graphics context and validates that the required
    /// API version and profile are available.
    /// Throws <see cref="GraphicsException"/> with diagnostic details on failure.
    /// </summary>
    void Initialize();

    /// <summary>
    /// Clears the current render target's color attachment to <paramref name="color"/>,
    /// keeping the viewport matched to the current framebuffer size.
    /// </summary>
    /// <param name="color">The color to clear to.</param>
    void Clear(Color color);

    /// <summary>Presents the completed frame by swapping the front and back buffers.</summary>
    void Present();
}

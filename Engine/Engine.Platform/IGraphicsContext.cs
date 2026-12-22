namespace Engine.Platform;

/// <summary>
/// Abstraction over the native graphics context owned by an <see cref="IPlatformWindow"/>.
/// The window owns the context's lifetime; consumers must not dispose it directly.
/// All members must be called on the thread that owns the window, while the context is alive.
/// </summary>
public interface IGraphicsContext
{
    /// <summary>Gets whether this context is current on the calling thread.</summary>
    bool IsCurrent { get; }

    /// <summary>Gets the current framebuffer width in physical pixels.</summary>
    int FramebufferWidth { get; }

    /// <summary>Gets the current framebuffer height in physical pixels.</summary>
    int FramebufferHeight { get; }

    /// <summary>Makes this context current on the calling thread.</summary>
    void MakeCurrent();

    /// <summary>Swaps the front and back buffers, presenting the rendered frame.</summary>
    void SwapBuffers();

    /// <summary>Sets the swap interval (0 disables vsync, 1 synchronizes to the display refresh).</summary>
    /// <param name="interval">The swap interval to apply.</param>
    void SetSwapInterval(int interval);

    /// <summary>
    /// Resolves the address of a native graphics function (for example an OpenGL entry point).
    /// Used by graphics backends to load their bindings without exposing native context types.
    /// </summary>
    /// <param name="name">The function name.</param>
    /// <returns>The function address, or <see cref="IntPtr.Zero"/> if it cannot be resolved.</returns>
    nint GetProcAddress(string name);
}

using Engine.Input;

namespace Engine.Platform;

/// <summary>
/// Backend-agnostic desktop window. Implementations create the native window and, on
/// <see cref="Initialize"/>, an OpenGL 3.3 Core Profile context owned by the window.
/// All members must be called on the thread that creates and owns the window.
/// </summary>
public interface IPlatformWindow : IDisposable
{
    /// <summary>Gets whether the native window and graphics context have been created.</summary>
    bool IsInitialized { get; }

    /// <summary>
    /// Gets whether the window should close, either because the user requested it
    /// or because <see cref="RequestClose"/> was called.
    /// </summary>
    bool IsCloseRequested { get; }

    /// <summary>Gets the current client size in logical pixels.</summary>
    WindowSize Size { get; }

    /// <summary>Gets the current framebuffer size in physical pixels (differs from <see cref="Size"/> on high-DPI displays).</summary>
    WindowSize FramebufferSize { get; }

    /// <summary>
    /// Gets the graphics context owned by this window, or <see langword="null"/> before
    /// <see cref="Initialize"/> completes successfully.
    /// </summary>
    IGraphicsContext? GraphicsContext { get; }

    /// <summary>
    /// Creates the native window and its OpenGL 3.3 Core context, and makes the context
    /// current on the calling thread. Throws if the window or context cannot be created.
    /// </summary>
    void Initialize();

    /// <summary>
    /// Pumps and dispatches pending OS/window events without rendering or swapping buffers.
    /// Updates <see cref="IsCloseRequested"/> and the size properties.
    /// </summary>
    void DoEvents();

    /// <summary>Requests that the window close, setting <see cref="IsCloseRequested"/>.</summary>
    void RequestClose();

    /// <summary>
    /// Creates a new input source bound to this window. The caller owns the returned source and
    /// must dispose it before disposing the window (the source wraps an input context owned by
    /// the windowing layer).
    /// </summary>
    /// <returns>A raw input source for the current window.</returns>
    /// <exception cref="InvalidOperationException">Thrown when the window has not been initialized.</exception>
    IInputSource CreateInputSource();

    /// <summary>
    /// Destroys the graphics context and the native window.
    /// Callers must dispose all graphics resources before calling this method.
    /// </summary>
    new void Dispose();
}

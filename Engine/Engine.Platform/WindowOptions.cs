namespace Engine.Platform;

/// <summary>
/// Creation settings for an <see cref="IPlatformWindow"/>.
/// The platform implementation requests an OpenGL 3.3 Core Profile context implicitly.
/// </summary>
public sealed class WindowOptions
{
    /// <summary>Initial window title. Defaults to "MyGameEngine".</summary>
    public string Title { get; init; } = "MyGameEngine";

    /// <summary>Initial client width in logical pixels. Must be positive. Defaults to 1280.</summary>
    public int Width { get; init; } = 1280;

    /// <summary>Initial client height in logical pixels. Must be positive. Defaults to 720.</summary>
    public int Height { get; init; } = 720;

    /// <summary>Whether buffer swaps synchronize with the display refresh rate. Defaults to true.</summary>
    public bool VSync { get; init; } = true;

    /// <summary>
    /// Multisample anti-aliasing sample count for the back buffer. Supported values are 1 (off),
    /// 2, 4 and 8. Defaults to 4. Drivers may clamp the requested count to their maximum.
    /// </summary>
    public int SampleCount { get; init; } = 4;
}

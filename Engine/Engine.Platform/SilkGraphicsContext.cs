using Silk.NET.Core.Contexts;
using Silk.NET.Windowing;

namespace Engine.Platform;

/// <summary>
/// Adapter that exposes a Silk.NET <see cref="IGLContext"/> through the engine's
/// <see cref="IGraphicsContext"/> abstraction without leaking Silk.NET types.
/// Lifetime is owned by the owning window; this class is not disposable.
/// </summary>
internal sealed class SilkGraphicsContext : IGraphicsContext
{
    private readonly IWindow _window;
    private readonly IGLContext _context;

    public SilkGraphicsContext(IWindow window, IGLContext context)
    {
        _window = window;
        _context = context;
    }

    public bool IsCurrent => _context.IsCurrent;

    public int FramebufferWidth => _window.FramebufferSize.X;

    public int FramebufferHeight => _window.FramebufferSize.Y;

    public void MakeCurrent() => _context.MakeCurrent();

    public void SwapBuffers() => _context.SwapBuffers();

    public void SetSwapInterval(int interval)
    {
        if (interval < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(interval), interval, "Swap interval must not be negative.");
        }

        _context.SwapInterval(interval);
    }

    public nint GetProcAddress(string name)
    {
        ArgumentException.ThrowIfNullOrEmpty(name);

        return _context.TryGetProcAddress(name, out var address, null) ? address : 0;
    }
}

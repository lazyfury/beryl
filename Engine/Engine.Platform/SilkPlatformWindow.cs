using Engine.Core;
using Engine.Input;
using Silk.NET.Maths;
using Silk.NET.Windowing;
using SilkWindowOptions = Silk.NET.Windowing.WindowOptions;

namespace Engine.Platform;

/// <summary>
/// Silk.NET-backed implementation of <see cref="IPlatformWindow"/>.
/// Creates a native window with an OpenGL 3.3 Core Profile (forward-compatible) context.
/// All members must be used from the thread that creates and owns the window.
/// </summary>
public sealed class SilkPlatformWindow : IPlatformWindow
{
    private readonly WindowOptions _options;
    private readonly ILogger _logger;

    private IWindow? _window;
    private SilkGraphicsContext? _context;
    private bool _isCloseRequested;
    private bool _disposed;

    /// <summary>Creates a window description. The native window is created by <see cref="Initialize"/>.</summary>
    /// <param name="options">Window creation settings.</param>
    /// <param name="logger">Logger used for lifecycle diagnostics.</param>
    /// <exception cref="ArgumentNullException">Thrown when an argument is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when width or height is not positive.</exception>
    public SilkPlatformWindow(WindowOptions options, ILogger logger)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(logger);

        if (options.Width <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(options), options.Width, "Width must be greater than zero.");
        }

        if (options.Height <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(options), options.Height, "Height must be greater than zero.");
        }

        if (options.SampleCount is not (1 or 2 or 4 or 8))
        {
            throw new ArgumentOutOfRangeException(
                nameof(options),
                options.SampleCount,
                "SampleCount must be 1 (off), 2, 4 or 8.");
        }

        _options = options;
        _logger = logger;
    }

    /// <inheritdoc />
    public bool IsInitialized => _window is { IsInitialized: true };

    /// <inheritdoc />
    public bool IsCloseRequested => _isCloseRequested || (_window?.IsClosing ?? false);

    /// <inheritdoc />
    public WindowSize Size
    {
        get
        {
            var window = GetWindow();
            return new WindowSize(window.Size.X, window.Size.Y);
        }
    }

    /// <inheritdoc />
    public WindowSize FramebufferSize
    {
        get
        {
            var window = GetWindow();
            return new WindowSize(window.FramebufferSize.X, window.FramebufferSize.Y);
        }
    }

    /// <inheritdoc />
    public IGraphicsContext? GraphicsContext => _context;

    /// <inheritdoc />
    public void Initialize()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (_window is not null)
        {
            throw new InvalidOperationException("The window has already been initialized.");
        }

        // Silk.NET's WindowOptions is a struct and `new WindowOptions()` leaves IsVisible=false
        // (and other fields at zero values). Always start from WindowOptions.Default, then override.
        var silkOptions = SilkWindowOptions.Default;
        silkOptions.Title = _options.Title;
        silkOptions.Size = new Vector2D<int>(_options.Width, _options.Height);
        silkOptions.VSync = _options.VSync;
        silkOptions.IsVisible = true;
        // 3D rendering requires a depth buffer; request 24 bits explicitly.
        silkOptions.PreferredDepthBufferBits = 24;
        silkOptions.Samples = _options.SampleCount;
        // Presentation is explicit through IGraphicsDevice.Present(); the windowing layer must not also swap.
        silkOptions.ShouldSwapAutomatically = false;
        silkOptions.API = new GraphicsAPI(
            ContextAPI.OpenGL,
            ContextProfile.Core,
            ContextFlags.ForwardCompatible,
            new APIVersion(3, 3));

        IWindow? window = null;

        try
        {
            window = Window.Create(silkOptions);
            window.Closing += HandleClosing;
            window.Initialize();

            var glContext = window.GLContext
                ?? throw new InvalidOperationException("The platform did not create an OpenGL context.");

            var context = new SilkGraphicsContext(window, glContext);
            context.MakeCurrent();
            context.SetSwapInterval(_options.VSync ? 1 : 0);

            _window = window;
            _context = context;

            _logger.LogInformation(
                $"Window initialized: {window.Size.X}x{window.Size.Y} logical, " +
                $"{window.FramebufferSize.X}x{window.FramebufferSize.Y} framebuffer, " +
                $"OpenGL 3.3 Core requested, vsync={_options.VSync}, msaa={_options.SampleCount}x.");
        }
        catch
        {
            if (window is not null)
            {
                window.Closing -= HandleClosing;

                try
                {
                    window.Dispose();
                }
                catch (Exception disposeException)
                {
                    _logger.LogError("Failed to dispose the native window after an initialization error.", disposeException);
                }
            }

            throw;
        }
    }

    /// <inheritdoc />
    public void DoEvents()
    {
        var window = GetWindow();
        window.DoEvents();

        if (window.IsClosing)
        {
            _isCloseRequested = true;
        }
    }

    /// <inheritdoc />
    public void RequestClose()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        _isCloseRequested = true;
        _window?.Close();
    }

    /// <inheritdoc />
    public IInputSource CreateInputSource()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        var window = GetWindow();
        if (!window.IsInitialized)
        {
            throw new InvalidOperationException("The window must be initialized before creating an input source.");
        }

        return SilkInputSource.Create(window);
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _isCloseRequested = true;

        var window = _window;
        _window = null;
        _context = null;

        if (window is null)
        {
            return;
        }

        window.Closing -= HandleClosing;

        try
        {
            // The Silk.NET window owns the GL context and disposes context + native window together.
            window.Dispose();
        }
        catch (Exception exception)
        {
            _logger.LogError("Failed to dispose the native window or graphics context.", exception);
        }
    }

    private void HandleClosing() => _isCloseRequested = true;

    private IWindow GetWindow()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        return _window ?? throw new InvalidOperationException("The window has not been initialized.");
    }
}

using Engine.Core;
using Engine.Mathematics;
using Engine.Platform;
using Silk.NET.OpenGL;

namespace Engine.Graphics.OpenGL;

/// <summary>
/// OpenGL 3.3 Core Profile implementation of <see cref="IGraphicsDevice"/>.
/// All members must be called on the thread that owns and has made current the associated context.
/// </summary>
public sealed class OpenGLGraphicsDevice : IGraphicsDevice
{
    private const int RequiredMajorVersion = 3;
    private const int RequiredMinorVersion = 3;

    private readonly IGraphicsContext _context;
    private readonly ILogger _logger;

    private GL? _gl;
    private GraphicsDeviceInfo? _info;
    private bool _initialized;
    private bool _disposed;
    private int _viewportWidth = -1;
    private int _viewportHeight = -1;

    /// <summary>Creates a device bound to a platform graphics context.</summary>
    /// <param name="context">The context owned by the platform window; it must be current during initialization and usage.</param>
    /// <param name="logger">Logger used for backend diagnostics.</param>
    /// <exception cref="ArgumentNullException">Thrown when an argument is <see langword="null"/>.</exception>
    public OpenGLGraphicsDevice(IGraphicsContext context, ILogger logger)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(logger);

        _context = context;
        _logger = logger;
    }

    /// <inheritdoc />
    public bool IsInitialized => _initialized;

    /// <inheritdoc />
    public GraphicsDeviceInfo Info =>
        _info ?? throw new InvalidOperationException("The graphics device has not been initialized.");

    /// <inheritdoc />
    public int FramebufferWidth => _context.FramebufferWidth;

    /// <inheritdoc />
    public int FramebufferHeight => _context.FramebufferHeight;

    /// <inheritdoc />
    public void Initialize()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (_initialized)
        {
            throw new InvalidOperationException("The graphics device has already been initialized.");
        }

        if (!_context.IsCurrent)
        {
            throw new GraphicsException(
                "The graphics context must be current on the calling thread before initializing the OpenGL backend.");
        }

        GL? gl = null;
        GraphicsDeviceInfo info;

        try
        {
            gl = GL.GetApi(name => _context.GetProcAddress(name));

            var versionString = gl.GetStringS(StringName.Version) ?? string.Empty;
            var vendor = gl.GetStringS(StringName.Vendor) ?? string.Empty;
            var renderer = gl.GetStringS(StringName.Renderer) ?? string.Empty;
            var shadingLanguageVersion = gl.GetStringS(StringName.ShadingLanguageVersion) ?? string.Empty;

            var major = gl.GetInteger(GLEnum.MajorVersion);
            var minor = gl.GetInteger(GLEnum.MinorVersion);
            var profileMask = gl.GetInteger(GLEnum.ContextProfileMask);
            var isCoreProfile = (profileMask & (int)GLEnum.ContextCoreProfileBit) != 0;

            if (major < RequiredMajorVersion ||
                (major == RequiredMajorVersion && minor < RequiredMinorVersion) ||
                !isCoreProfile)
            {
                throw new GraphicsException(
                    $"OpenGL {RequiredMajorVersion}.{RequiredMinorVersion} Core Profile is required, " +
                    $"but the active context reported version {major}.{minor} " +
                    $"(\"{versionString}\"), profile mask 0x{profileMask:X8} " +
                    $"({(isCoreProfile ? "Core" : "non-Core")}), " +
                    $"renderer \"{renderer}\", vendor \"{vendor}\".");
            }

            info = new GraphicsDeviceInfo
            {
                Backend = "OpenGL",
                ApiVersion = new Version(major, minor),
                VersionString = versionString,
                Vendor = vendor,
                Renderer = renderer,
                ShadingLanguageVersion = shadingLanguageVersion,
            };
        }
        catch (Exception exception)
        {
            gl?.Dispose();

            if (exception is GraphicsException)
            {
                throw;
            }

            throw new GraphicsException(
                "Failed to load or validate the OpenGL 3.3 Core backend against the current context.",
                exception);
        }

        _gl = gl;
        _info = info;
        _initialized = true;

        // 2D-first engine baseline: standard alpha blending for textured sprites.
        // (GL core disables fixed-function blend setup; we configure standard alpha blending once.)
        gl.Enable(EnableCap.Blend);
        gl.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);
        // Multisampling is enabled by default in core GL, but request it explicitly for MSAA windows.
        gl.Enable(EnableCap.Multisample);
        // Counter-clockwise front faces; culling itself is enabled per 3D pass.
        gl.FrontFace(FrontFaceDirection.Ccw);
        gl.Disable(EnableCap.CullFace);

        _logger.LogInformation(
            $"OpenGL backend initialized: {info.VersionString} | renderer: {info.Renderer} | " +
            $"vendor: {info.Vendor} | GLSL: {info.ShadingLanguageVersion}");
    }

    /// <inheritdoc />
    public void Clear(Color color)
    {
        EnsureReady();
        var gl = _gl!;

        var width = _context.FramebufferWidth;
        var height = _context.FramebufferHeight;

        if (width > 0 && height > 0 && (width != _viewportWidth || height != _viewportHeight))
        {
            gl.Viewport(0, 0, (uint)width, (uint)height);
            _viewportWidth = width;
            _viewportHeight = height;
        }

        gl.ClearColor(color.R, color.G, color.B, color.A);
        gl.ClearDepth(1.0);
        gl.Clear(ClearBufferMask.ColorBufferBit | ClearBufferMask.DepthBufferBit);
    }

    /// <inheritdoc />
    public void Present()
    {
        EnsureReady();
        _context.SwapBuffers();
    }

    /// <inheritdoc />
    public IShader CreateShader(ShaderDescription description)
    {
        ArgumentNullException.ThrowIfNull(description);
        EnsureReady();
        return OpenGLShader.Create(_gl!, description);
    }

    /// <inheritdoc />
    public IBuffer CreateBuffer(BufferDescription description)
    {
        ArgumentNullException.ThrowIfNull(description);
        EnsureReady();
        return OpenGLBuffer.Create(_gl!, description);
    }

    /// <inheritdoc />
    public ITexture CreateTexture(TextureDescription description)
    {
        ArgumentNullException.ThrowIfNull(description);
        EnsureReady();
        return OpenGLTexture.Create(_gl!, description);
    }

    /// <inheritdoc />
    public IVertexArray CreateVertexArray(VertexArrayDescription description)
    {
        ArgumentNullException.ThrowIfNull(description);
        EnsureReady();
        return OpenGLVertexArray.Create(_gl!, description);
    }

    /// <inheritdoc />
    /// <inheritdoc />
    public void SetScissor(int x, int y, int width, int height)
    {
        EnsureReady();

        if (x < 0 || y < 0 || width < 0 || height < 0 ||
            (long)x + width > _context.FramebufferWidth ||
            (long)y + height > _context.FramebufferHeight)
        {
            throw new ArgumentOutOfRangeException(
                nameof(x),
                $"Scissor rectangle ({x},{y} {width}x{height}) must be non-negative and within the framebuffer " +
                $"{_context.FramebufferWidth}x{_context.FramebufferHeight}.");
        }

        // Contract origin is top-left framebuffer pixels; OpenGL uses a bottom-left origin.
        var glY = _context.FramebufferHeight - y - height;
        _gl!.Scissor(x, glY, (uint)width, (uint)height);
        _gl.Enable(EnableCap.ScissorTest);
    }

    /// <inheritdoc />
    public void ResetScissor()
    {
        EnsureReady();
        _gl!.Disable(EnableCap.ScissorTest);
    }

    /// <inheritdoc />
    public void EnableDepthTest(bool enabled)
    {
        EnsureReady();

        if (enabled)
        {
            _gl!.Enable(EnableCap.DepthTest);
            _gl.DepthFunc(DepthFunction.Lequal);
            _gl.DepthMask(true);
        }
        else
        {
            _gl!.Disable(EnableCap.DepthTest);
        }
    }

    /// <inheritdoc />
    public void EnableCulling(bool enabled)
    {
        EnsureReady();

        if (enabled)
        {
            _gl!.Enable(EnableCap.CullFace);
        }
        else
        {
            _gl!.Disable(EnableCap.CullFace);
        }
    }

    /// <inheritdoc />
    public void SetCullFace(CullFaceMode mode)
    {
        EnsureReady();
        _gl!.CullFace(mode == CullFaceMode.Front ? TriangleFace.Front : TriangleFace.Back);
    }

    /// <inheritdoc />
    public void SetBlendMode(BlendMode mode)
    {
        EnsureReady();

        switch (mode)
        {
            case BlendMode.Alpha:
                _gl!.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);
                break;
            case BlendMode.Additive:
                _gl!.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.One);
                break;
            case BlendMode.Multiply:
                _gl!.BlendFunc(BlendingFactor.DstColor, BlendingFactor.Zero);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(mode), mode, "Unknown blend mode.");
        }
    }

    public void DrawIndexed(int indexCount)
    {
        EnsureReady();

        if (indexCount <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(indexCount), indexCount, "Index count must be greater than zero.");
        }

        // Pass a null pointer as the byte offset into the element buffer. Silk.NET's generic
        // `ref T` overload takes the address of the argument and would pass a stack pointer here.
        unsafe
        {
            _gl!.DrawElements(
                PrimitiveType.Triangles,
                (uint)indexCount,
                DrawElementsType.UnsignedShort,
                (void*)0);
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _initialized = false;

        var gl = _gl;
        _gl = null;

        if (gl is null)
        {
            return;
        }

        if (!_context.IsCurrent)
        {
            _logger.LogWarning(
                "Disposing the OpenGL backend while the graphics context is not current on the calling thread.");
        }

        try
        {
            gl.Dispose();
        }
        catch (Exception exception)
        {
            _logger.LogError("Failed to dispose the OpenGL function table.", exception);
        }
    }

    private void EnsureReady()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (!_initialized)
        {
            throw new InvalidOperationException("The graphics device has not been initialized.");
        }

        if (!_context.IsCurrent)
        {
            throw new GraphicsException("The graphics context is not current on the calling thread.");
        }
    }
}

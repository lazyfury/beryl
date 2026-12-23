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

    /// <summary>Gets the current framebuffer width in physical pixels.</summary>
    int FramebufferWidth { get; }

    /// <summary>Gets the current framebuffer height in physical pixels.</summary>
    int FramebufferHeight { get; }

    /// <summary>
    /// Binds the device to the current graphics context and validates that the required
    /// API version and profile are available.
    /// Throws <see cref="GraphicsException"/> with diagnostic details on failure.
    /// </summary>
    void Initialize();

    /// <summary>
    /// Enables scissor clipping to a framebuffer-pixel rectangle with a top-left origin.
    /// Rendering outside the rectangle is discarded until <see cref="ResetScissor"/> is called.
    /// </summary>
    /// <param name="x">Left edge in framebuffer pixels (non-negative).</param>
    /// <param name="y">Top edge in framebuffer pixels (non-negative).</param>
    /// <param name="width">Width in framebuffer pixels (non-negative).</param>
    /// <param name="height">Height in framebuffer pixels (non-negative).</param>
    void SetScissor(int x, int y, int width, int height);

    /// <summary>Disables scissor clipping and restores full-framebuffer rendering.</summary>
    void ResetScissor();

    /// <summary>
    /// Enables or disables depth testing (with depth writes) for subsequent draws. Depth testing is
    /// disabled by default (2D/UI passes); 3D passes enable it and disable it again in End().
    /// </summary>
    /// <param name="enabled">True to enable depth testing; false to disable it.</param>
    void EnableDepthTest(bool enabled);

    /// <summary>
    /// Enables or disables face culling for subsequent draws. Counter-clockwise triangles are
    /// considered front-facing. Face culling is disabled by default (2D/UI passes); 3D passes enable
    /// it with <see cref="SetCullFace"/> and disable it again when the 3D pass ends.
    /// </summary>
    /// <param name="enabled">True to enable face culling; false to disable it.</param>
    void EnableCulling(bool enabled);

    /// <summary>Selects which face winding is culled while face culling is enabled.</summary>
    /// <param name="mode">Back-face (default) or front-face culling.</param>
    void SetCullFace(CullFaceMode mode);

    /// <summary>
    /// Selects the color blend mode for subsequent draws. Implementations default to
    /// <see cref="BlendMode.Alpha"/>; backends that do not override this method behave as alpha-blend only.
    /// </summary>
    /// <param name="mode">Blend mode to apply.</param>
    void SetBlendMode(BlendMode mode)
    {
    }

    /// <summary>
    /// Clears the current render target's color attachment to <paramref name="color"/>,
    /// keeping the viewport matched to the current framebuffer size.
    /// </summary>
    /// <param name="color">The color to clear to.</param>
    void Clear(Color color);

    /// <summary>Presents the completed frame by swapping the front and back buffers.</summary>
    void Present();

    /// <summary>Creates a shader program from source. Throws <see cref="GraphicsException"/> on compile/link failure.</summary>
    /// <param name="description">Shader source description.</param>
    IShader CreateShader(ShaderDescription description);

    /// <summary>Creates a GPU buffer with the requested capacity and usage.</summary>
    /// <param name="description">Buffer description.</param>
    IBuffer CreateBuffer(BufferDescription description);

    /// <summary>Creates a 2D texture initialized with the provided pixel data.</summary>
    /// <param name="description">Texture description.</param>
    ITexture CreateTexture(TextureDescription description);

    /// <summary>Creates a vertex array binding a vertex buffer, layout and optional index buffer.</summary>
    /// <param name="description">Vertex array description.</param>
    IVertexArray CreateVertexArray(VertexArrayDescription description);

    /// <summary>
    /// Draws indexed triangles using 16-bit unsigned indices of the currently bound vertex array,
    /// shader and textures.
    /// </summary>
    /// <param name="indexCount">Number of indices to draw.</param>
    void DrawIndexed(int indexCount);
}

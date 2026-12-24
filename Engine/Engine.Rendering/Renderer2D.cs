using System.Numerics;
using System.Runtime.InteropServices;
using Engine.Core;
using Engine.Graphics;
using Engine.Mathematics;
using Engine.Scene;
using SceneType = Engine.Scene.Scene;

namespace Engine.Rendering;

/// <summary>
/// Batched 2D renderer. Quads are accumulated into dynamic vertex and static index buffers and
/// flushed when the texture changes, when the batch capacity is reached, or on <see cref="End"/>.
/// Draw order is deterministic: insertion order for direct <see cref="DrawSprite"/> calls, or
/// <see cref="SpriteRenderer.SortingOrder"/> (stable within equal order) via <see cref="DrawSprites"/>,
/// with a flush whenever the texture changes. World passes cull offscreen sprites by default.
/// </summary>
public sealed class Renderer2D : IDisposable
{
    /// <summary>Maximum number of quads in one batch (16-bit indices, 4 vertices per quad).</summary>
    public const int MaxQuadsPerBatch = 4096;

    private const int VerticesPerQuad = 4;
    private const int IndicesPerQuad = 6;

    private readonly IGraphicsDevice _device;
    private readonly IShader _shader;
    private readonly IBuffer _vertexBuffer;
    private readonly IBuffer _indexBuffer;
    private readonly IVertexArray _vertexArray;
    private readonly ITexture _whiteTexture;
    private readonly SpriteVertex[] _vertices = new SpriteVertex[MaxQuadsPerBatch * VerticesPerQuad];
    private readonly List<SpriteSortEntry> _sceneSprites = [];

    private ITexture? _currentTexture;
    private WorldBounds2D _visibleBounds;
    private BlendMode _blendMode = BlendMode.Alpha;
    private bool _cullingEnabled;
    private int _quadCount;
    private int _statsQuadCount;
    private int _statsDrawCallCount;
    private int _statsMaxQuadsInBatch;
    private int _statsCulledQuadCount;
    private int _statsTextureSwitchCount;
    private bool _isDrawing;
    private bool _skipFrame;
    private bool _disposed;

    /// <summary>Creates the renderer and its GPU resources on the current context thread.</summary>
    /// <param name="device">An initialized graphics device.</param>
    /// <param name="logger">Logger for diagnostics.</param>
    /// <exception cref="ArgumentNullException">Thrown when an argument is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">Thrown when the device is not initialized.</exception>
    public Renderer2D(IGraphicsDevice device, ILogger logger)
    {
        ArgumentNullException.ThrowIfNull(device);
        ArgumentNullException.ThrowIfNull(logger);

        if (!device.IsInitialized)
        {
            throw new InvalidOperationException("The graphics device must be initialized before creating the renderer.");
        }

        _device = device;

        IShader? shader = null;
        IBuffer? vertexBuffer = null;
        IBuffer? indexBuffer = null;
        IVertexArray? vertexArray = null;
        ITexture? whiteTexture = null;

        try
        {
            shader = device.CreateShader(DefaultSpriteShader.Description);
            vertexBuffer = device.CreateBuffer(
                new BufferDescription(MaxQuadsPerBatch * VerticesPerQuad * SpriteVertex.SizeInBytes, BufferUsage.Dynamic));
            indexBuffer = device.CreateBuffer(
                new BufferDescription(MaxQuadsPerBatch * IndicesPerQuad * sizeof(ushort), BufferUsage.Static));
            vertexArray = device.CreateVertexArray(
                new VertexArrayDescription(vertexBuffer, SpriteVertex.Layout, indexBuffer));
            whiteTexture = device.CreateTexture(new TextureDescription
            {
                Width = 1,
                Height = 1,
                Pixels = new byte[] { 255, 255, 255, 255 },
                Filter = TextureFilter.Nearest,
            });

            var indices = BuildIndices();
            indexBuffer.UpdateData(MemoryMarshal.AsBytes(indices.AsSpan()));

            _shader = shader;
            _vertexBuffer = vertexBuffer;
            _indexBuffer = indexBuffer;
            _vertexArray = vertexArray;
            _whiteTexture = whiteTexture;
        }
        catch
        {
            whiteTexture?.Dispose();
            vertexArray?.Dispose();
            indexBuffer?.Dispose();
            vertexBuffer?.Dispose();
            shader?.Dispose();
            throw;
        }

        logger.LogDebug($"Renderer2D created (max quads per batch: {MaxQuadsPerBatch}).");
    }

    /// <summary>Gets whether a draw pass is currently active (between <see cref="Begin"/> and <see cref="End"/>).</summary>
    public bool IsDrawing => _isDrawing;

    /// <summary>
    /// Gets diagnostics for the most recently completed frame (updated in <see cref="End"/>).
    /// Zero before the first frame or after a zero-sized framebuffer frame.
    /// </summary>
    public Renderer2DStats Stats { get; private set; }

    /// <summary>
    /// Begins a draw pass for one frame with camera-based offscreen sprite culling enabled.
    /// Must be paired with <see cref="End"/>.
    /// </summary>
    /// <param name="camera">The camera used to compute the view-projection matrix and visible bounds.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="camera"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">Thrown when a draw pass is already active.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the renderer has been disposed.</exception>
    public void Begin(Camera2D camera) => Begin(camera, enableCulling: true);

    /// <summary>
    /// Begins a draw pass for one frame. When <paramref name="enableCulling"/> is true, sprites whose
    /// transformed world-space AABB does not intersect the camera's visible world bounds are skipped.
    /// Must be paired with <see cref="End"/>.
    /// </summary>
    /// <param name="camera">The camera used to compute the view-projection matrix and visible bounds.</param>
    /// <param name="enableCulling">Whether to cull sprites outside the camera view.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="camera"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">Thrown when a draw pass is already active.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the renderer has been disposed.</exception>
    public void Begin(Camera2D camera, bool enableCulling)
    {
        ArgumentNullException.ThrowIfNull(camera);
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (_isDrawing)
        {
            throw new InvalidOperationException("Begin has already been called; call End before starting a new frame.");
        }

        _isDrawing = true;
        _quadCount = 0;
        _currentTexture = null;
        _blendMode = BlendMode.Alpha;
        _cullingEnabled = false;
        _visibleBounds = default;
        _statsQuadCount = 0;
        _statsDrawCallCount = 0;
        _statsMaxQuadsInBatch = 0;
        _statsCulledQuadCount = 0;
        _statsTextureSwitchCount = 0;
        Stats = default;

        var width = _device.FramebufferWidth;
        var height = _device.FramebufferHeight;

        if (width <= 0 || height <= 0)
        {
            // Minimized / zero-sized framebuffer: skip drawing this frame.
            _skipFrame = true;
            return;
        }

        try
        {
            _skipFrame = false;
            _device.EnableDepthTest(false);
            _device.EnableCulling(false);
            _device.SetBlendMode(BlendMode.Alpha);

            var aspectRatio = (float)width / height;
            var viewProjection = camera.GetViewProjectionMatrix(aspectRatio);

            if (enableCulling)
            {
                _visibleBounds = camera.GetVisibleWorldBounds(aspectRatio);
                _cullingEnabled = true;
            }

            _shader.Bind();
            _shader.SetUniform("uViewProjection", viewProjection);
            _shader.SetUniform("uTexture", 0);
        }
        catch
        {
            _isDrawing = false;
            _skipFrame = false;
            _currentTexture = null;
            _cullingEnabled = false;
            _visibleBounds = default;
            _quadCount = 0;
            throw;
        }
    }

    /// <summary>
    /// Begins a screen-space draw pass using logical pixel coordinates (origin at the bottom-left,
    /// +Y up, 1 unit = 1 logical pixel). Used by UI/text rendering; pair with <see cref="End"/>.
    /// </summary>
    /// <param name="viewportWidth">Logical viewport width in pixels; must be finite and positive.</param>
    /// <param name="viewportHeight">Logical viewport height in pixels; must be finite and positive.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when a viewport dimension is not finite or not positive.</exception>
    /// <exception cref="InvalidOperationException">Thrown when a draw pass is already active.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the renderer has been disposed.</exception>
    public void BeginScreen(float viewportWidth, float viewportHeight)
    {
        if (!float.IsFinite(viewportWidth) || viewportWidth <= 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(viewportWidth), viewportWidth, "Viewport width must be finite and positive.");
        }

        if (!float.IsFinite(viewportHeight) || viewportHeight <= 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(viewportHeight), viewportHeight, "Viewport height must be finite and positive.");
        }

        ObjectDisposedException.ThrowIf(_disposed, this);

        if (_isDrawing)
        {
            throw new InvalidOperationException("Begin has already been called; call End before starting a new frame.");
        }

        _isDrawing = true;
        _quadCount = 0;
        _currentTexture = null;
        _blendMode = BlendMode.Alpha;
        _cullingEnabled = false;
        _visibleBounds = default;
        _statsQuadCount = 0;
        _statsDrawCallCount = 0;
        _statsMaxQuadsInBatch = 0;
        _statsCulledQuadCount = 0;
        _statsTextureSwitchCount = 0;
        Stats = default;

        if (_device.FramebufferWidth <= 0 || _device.FramebufferHeight <= 0)
        {
            _skipFrame = true;
            return;
        }

        try
        {
            _skipFrame = false;
            _device.EnableDepthTest(false);
            _device.EnableCulling(false);
            _device.SetBlendMode(BlendMode.Alpha);

            // Row-vector pixel projection: x in [0,width] -> [-1,1], y in [0,height] -> [-1,1], z preserved.
            var projection = new Matrix4x4(
                2f / viewportWidth, 0f, 0f, 0f,
                0f, 2f / viewportHeight, 0f, 0f,
                0f, 0f, 1f, 0f,
                -1f, -1f, 0f, 1f);

            _shader.Bind();
            _shader.SetUniform("uViewProjection", projection);
            _shader.SetUniform("uTexture", 0);
        }
        catch
        {
            _isDrawing = false;
            _skipFrame = false;
            _currentTexture = null;
            _cullingEnabled = false;
            _visibleBounds = default;
            _quadCount = 0;
            throw;
        }
    }

    /// <summary>
    /// Queues a textured (or solid-color) quad centered on the world transform origin, using the
    /// full texture.
    /// </summary>
    /// <param name="worldTransform">World transform applied to the quad corners.</param>
    /// <param name="size">Quad size in local world units.</param>
    /// <param name="texture">Optional texture; <see langword="null"/> draws a solid color.</param>
    /// <param name="color">Tint color multiplied with the texture.</param>
    /// <exception cref="InvalidOperationException">Thrown when called outside <see cref="Begin"/> / <see cref="End"/>.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the renderer has been disposed.</exception>
    public void DrawSprite(in Matrix4x4 worldTransform, Vector2 size, ITexture? texture, Color color)
    {
        DrawSprite(worldTransform, size, texture, color, null, false, false);
    }

    /// <summary>
    /// Queues a textured (or solid-color) quad centered on the world transform origin, optionally
    /// sampling a pixel-space sub-region of the texture.
    /// </summary>
    /// <param name="worldTransform">World transform applied to the quad corners.</param>
    /// <param name="size">Quad size in local world units.</param>
    /// <param name="texture">Optional texture; <see langword="null"/> draws a solid color and ignores the region.</param>
    /// <param name="color">Tint color multiplied with the texture.</param>
    /// <param name="region">Optional pixel-space texture region; <see langword="null"/> uses the full texture.</param>
    /// <exception cref="InvalidOperationException">Thrown when called outside <see cref="Begin"/> / <see cref="End"/>.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the renderer has been disposed.</exception>
    /// <exception cref="ArgumentException">Thrown when <paramref name="region"/> exceeds the texture bounds.</exception>
    public void DrawSprite(
        in Matrix4x4 worldTransform,
        Vector2 size,
        ITexture? texture,
        Color color,
        TextureRegion? region) =>
        DrawSprite(worldTransform, size, texture, color, region, false, false);

    /// <summary>
    /// Queues a textured (or solid-color) quad with optional texture-region sampling and UV flip flags.
    /// </summary>
    /// <param name="worldTransform">World transform applied to the quad corners.</param>
    /// <param name="size">Quad size in local world units.</param>
    /// <param name="texture">Optional texture; <see langword="null"/> draws a solid color and ignores the region.</param>
    /// <param name="color">Tint color multiplied with the texture.</param>
    /// <param name="region">Optional pixel-space texture region; <see langword="null"/> uses the full texture.</param>
    /// <param name="flipX">Whether to mirror texture coordinates horizontally.</param>
    /// <param name="flipY">Whether to mirror texture coordinates vertically.</param>
    /// <exception cref="InvalidOperationException">Thrown when called outside <see cref="Begin"/> / <see cref="End"/>.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the renderer has been disposed.</exception>
    /// <exception cref="ArgumentException">Thrown when <paramref name="region"/> exceeds the texture bounds.</exception>
    public void DrawSprite(
        in Matrix4x4 worldTransform,
        Vector2 size,
        ITexture? texture,
        Color color,
        TextureRegion? region,
        bool flipX,
        bool flipY)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (!_isDrawing)
        {
            throw new InvalidOperationException("Begin must be called before DrawSprite.");
        }

        if (_skipFrame)
        {
            return;
        }

        var effectiveTexture = texture ?? _whiteTexture;

        // Compute and validate UVs before mutating batch state so a bad region cannot corrupt the pass.
        float u0 = 0f, v0 = 0f, u1 = 1f, v1 = 1f;

        if (texture is not null && region is { } sourceRegion)
        {
            if ((long)sourceRegion.X + sourceRegion.Width > texture.Width ||
                (long)sourceRegion.Y + sourceRegion.Height > texture.Height)
            {
                throw new ArgumentException(
                    $"Texture region ({sourceRegion.X},{sourceRegion.Y} {sourceRegion.Width}x{sourceRegion.Height}) " +
                    $"exceeds texture bounds {texture.Width}x{texture.Height}.",
                    nameof(region));
            }

            u0 = (float)sourceRegion.X / texture.Width;
            v0 = (float)sourceRegion.Y / texture.Height;
            u1 = (float)((long)sourceRegion.X + sourceRegion.Width) / texture.Width;
            v1 = (float)((long)sourceRegion.Y + sourceRegion.Height) / texture.Height;
        }

        if (flipX)
        {
            (u0, u1) = (u1, u0);
        }

        if (flipY)
        {
            (v0, v1) = (v1, v0);
        }

        var halfWidth = size.X * 0.5f;
        var halfHeight = size.Y * 0.5f;

        var topLeft = Vector3.Transform(new Vector3(-halfWidth, halfHeight, 0f), worldTransform);
        var topRight = Vector3.Transform(new Vector3(halfWidth, halfHeight, 0f), worldTransform);
        var bottomRight = Vector3.Transform(new Vector3(halfWidth, -halfHeight, 0f), worldTransform);
        var bottomLeft = Vector3.Transform(new Vector3(-halfWidth, -halfHeight, 0f), worldTransform);

        if (_cullingEnabled)
        {
            var minX = MathF.Min(MathF.Min(topLeft.X, topRight.X), MathF.Min(bottomRight.X, bottomLeft.X));
            var maxX = MathF.Max(MathF.Max(topLeft.X, topRight.X), MathF.Max(bottomRight.X, bottomLeft.X));
            var minY = MathF.Min(MathF.Min(topLeft.Y, topRight.Y), MathF.Min(bottomRight.Y, bottomLeft.Y));
            var maxY = MathF.Max(MathF.Max(topLeft.Y, topRight.Y), MathF.Max(bottomRight.Y, bottomLeft.Y));

            if (!_visibleBounds.Intersects(new WorldBounds2D(minX, minY, maxX, maxY)))
            {
                _statsCulledQuadCount++;
                return;
            }
        }

        if (_currentTexture is not null && !ReferenceEquals(_currentTexture, effectiveTexture) && _quadCount > 0)
        {
            _statsTextureSwitchCount++;
            Flush();
        }

        if (_quadCount >= MaxQuadsPerBatch)
        {
            Flush();
        }

        _currentTexture = effectiveTexture;

        var vertexStart = _quadCount * VerticesPerQuad;

        // Top-left origin UVs match the top-left-first pixel layout of decoded images.
        _vertices[vertexStart + 0] = new SpriteVertex(topLeft, color, new Vector2(u0, v0));
        _vertices[vertexStart + 1] = new SpriteVertex(topRight, color, new Vector2(u1, v0));
        _vertices[vertexStart + 2] = new SpriteVertex(bottomRight, color, new Vector2(u1, v1));
        _vertices[vertexStart + 3] = new SpriteVertex(bottomLeft, color, new Vector2(u0, v1));

        _quadCount++;
        _statsQuadCount++;
    }

    /// <summary>
    /// Queues a solid-color triangle using world (or current pass) coordinates. Internally stored as
    /// one degenerate-quad slot (four vertices; the second triangle is zero-area) so it shares
    /// batching, flushing, blend-mode and culling rules with <see cref="DrawSprite(in Matrix4x4, Vector2, ITexture?, Color)"/>.
    /// </summary>
    /// <param name="a">First triangle vertex in the current pass coordinate space.</param>
    /// <param name="b">Second triangle vertex in the current pass coordinate space.</param>
    /// <param name="c">Third triangle vertex in the current pass coordinate space.</param>
    /// <param name="color">Vertex color multiplied into the draw.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when any vertex component is not finite.</exception>
    /// <exception cref="InvalidOperationException">Thrown when called outside <see cref="Begin(Camera2D)"/> / <see cref="End"/>.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the renderer has been disposed.</exception>
    public void DrawTriangle(Vector2 a, Vector2 b, Vector2 c, Color color)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (!_isDrawing)
        {
            throw new InvalidOperationException("Begin must be called before DrawTriangle.");
        }

        if (!IsFinite(a) || !IsFinite(b) || !IsFinite(c))
        {
            throw new ArgumentOutOfRangeException(nameof(a), "Triangle vertices must be finite.");
        }

        if (_skipFrame)
        {
            return;
        }

        if (_cullingEnabled)
        {
            var minX = MathF.Min(a.X, MathF.Min(b.X, c.X));
            var maxX = MathF.Max(a.X, MathF.Max(b.X, c.X));
            var minY = MathF.Min(a.Y, MathF.Min(b.Y, c.Y));
            var maxY = MathF.Max(a.Y, MathF.Max(b.Y, c.Y));

            if (!_visibleBounds.Intersects(new WorldBounds2D(minX, minY, maxX, maxY)))
            {
                _statsCulledQuadCount++;
                return;
            }
        }

        if (_currentTexture is not null && !ReferenceEquals(_currentTexture, _whiteTexture) && _quadCount > 0)
        {
            _statsTextureSwitchCount++;
            Flush();
        }

        if (_quadCount >= MaxQuadsPerBatch)
        {
            Flush();
        }

        _currentTexture = _whiteTexture;
        var vertexStart = _quadCount * VerticesPerQuad;
        var zero = Vector2.Zero;
        _vertices[vertexStart + 0] = new SpriteVertex(new Vector3(a.X, a.Y, 0f), color, zero);
        _vertices[vertexStart + 1] = new SpriteVertex(new Vector3(b.X, b.Y, 0f), color, zero);
        _vertices[vertexStart + 2] = new SpriteVertex(new Vector3(c.X, c.Y, 0f), color, zero);
        _vertices[vertexStart + 3] = _vertices[vertexStart + 2];
        _quadCount++;
        _statsQuadCount++;
    }

    /// <summary>
    /// Switches the blend mode used for subsequent quads in the active pass. Flushes the current batch
    /// first so already queued quads keep the previous blend mode. The mode resets to
    /// <see cref="BlendMode.Alpha"/> on <see cref="Begin(Camera2D)"/>, <see cref="Begin(Camera2D, bool)"/>,
    /// <see cref="BeginScreen"/> and <see cref="End"/>.
    /// </summary>
    /// <param name="mode">Blend mode to apply.</param>
    /// <exception cref="ObjectDisposedException">Thrown when the renderer has been disposed.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the mode is not defined.</exception>
    /// <exception cref="InvalidOperationException">Thrown when called outside <see cref="Begin"/> / <see cref="End"/>.</exception>
    public void SetBlendMode(BlendMode mode)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (!Enum.IsDefined(mode))
        {
            throw new ArgumentOutOfRangeException(nameof(mode), mode, "Unknown blend mode.");
        }

        if (!_isDrawing)
        {
            throw new InvalidOperationException("Begin must be called before SetBlendMode.");
        }

        if (_skipFrame || _blendMode == mode)
        {
            _blendMode = mode;
            return;
        }

        Flush();
        _device.SetBlendMode(mode);
        _blendMode = mode;
    }

    /// <summary>
    /// Draws all live <see cref="SpriteRenderer"/> entities in <paramref name="scene"/> during the
    /// active world pass, sorted by <see cref="SpriteRenderer.SortingOrder"/> with stable scene order
    /// for ties. Offscreen culling and texture batching follow the normal <see cref="DrawSprite"/>
    /// rules.
    /// </summary>
    /// <param name="scene">Scene whose sprite entities should be drawn.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="scene"/> is null.</exception>
    /// <exception cref="InvalidOperationException">Thrown when called outside <see cref="Begin"/> / <see cref="End"/>.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the renderer has been disposed.</exception>
    public void DrawSprites(SceneType scene)
    {
        ArgumentNullException.ThrowIfNull(scene);
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (!_isDrawing)
        {
            throw new InvalidOperationException("Begin must be called before DrawSprites.");
        }

        if (_skipFrame)
        {
            return;
        }

        _sceneSprites.Clear();
        var sequence = 0;
        var entities = scene.Entities;

        for (var entityIndex = 0; entityIndex < entities.Count; entityIndex++)
        {
            var entity = entities[entityIndex];

            if (entity.IsDestroyed)
            {
                continue;
            }

            if (entity.TryGetComponent<SpriteRenderer>(out var sprite) && sprite is not null)
            {
                _sceneSprites.Add(new SpriteSortEntry(entity, sprite, sprite.SortingOrder, sequence++));
            }
        }

        if (_sceneSprites.Count > 1)
        {
            _sceneSprites.Sort(SpriteSortComparison);
        }

        for (var index = 0; index < _sceneSprites.Count; index++)
        {
            var entry = _sceneSprites[index];
            DrawSprite(
                entry.Entity.Transform.WorldMatrix,
                entry.Sprite.Size,
                entry.Sprite.Texture,
                entry.Sprite.Color,
                entry.Sprite.SourceRegion,
                entry.Sprite.FlipX,
                entry.Sprite.FlipY);
        }
    }

    /// <summary>Flushes any pending sprites and ends the draw pass.</summary>
    /// <exception cref="InvalidOperationException">Thrown when <see cref="Begin"/> was not called.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the renderer has been disposed.</exception>
    public void End()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (!_isDrawing)
        {
            throw new InvalidOperationException("Begin must be called before End.");
        }

        try
        {
            if (!_skipFrame)
            {
                Flush();
            }

            Stats = new Renderer2DStats(
                _statsQuadCount,
                _statsDrawCallCount,
                _statsMaxQuadsInBatch,
                _statsCulledQuadCount,
                _statsTextureSwitchCount);
        }
        finally
        {
            if (_blendMode != BlendMode.Alpha)
            {
                _device.SetBlendMode(BlendMode.Alpha);
            }

            _blendMode = BlendMode.Alpha;
            _isDrawing = false;
            _skipFrame = false;
            _currentTexture = null;
            _cullingEnabled = false;
            _visibleBounds = default;
            _quadCount = 0;
        }
    }

    /// <summary>
    /// Releases GPU resources owned by the renderer. Must be called while the graphics context is
    /// current, before the graphics device is disposed.
    /// </summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _isDrawing = false;
        _skipFrame = false;

        _vertexArray.Dispose();
        _indexBuffer.Dispose();
        _vertexBuffer.Dispose();
        _shader.Dispose();
        _whiteTexture.Dispose();
    }

    private readonly record struct SpriteSortEntry(Entity Entity, SpriteRenderer Sprite, int SortingOrder, int Sequence);

    private static readonly Comparison<SpriteSortEntry> SpriteSortComparison = static (left, right) =>
    {
        var order = left.SortingOrder.CompareTo(right.SortingOrder);
        return order != 0 ? order : left.Sequence.CompareTo(right.Sequence);
    };

    private static ushort[] BuildIndices()
    {
        var indices = new ushort[MaxQuadsPerBatch * IndicesPerQuad];

        for (var quad = 0; quad < MaxQuadsPerBatch; quad++)
        {
            var vertexBase = quad * VerticesPerQuad;
            var indexBase = quad * IndicesPerQuad;

            indices[indexBase + 0] = (ushort)(vertexBase + 0);
            indices[indexBase + 1] = (ushort)(vertexBase + 1);
            indices[indexBase + 2] = (ushort)(vertexBase + 2);
            indices[indexBase + 3] = (ushort)(vertexBase + 2);
            indices[indexBase + 4] = (ushort)(vertexBase + 3);
            indices[indexBase + 5] = (ushort)(vertexBase + 0);
        }

        return indices;
    }

    private static bool IsFinite(Vector2 value) =>
        float.IsFinite(value.X) && float.IsFinite(value.Y);

    private void Flush()
    {
        if (_quadCount == 0)
        {
            return;
        }

        var vertexCount = _quadCount * VerticesPerQuad;

        _shader.Bind();
        _vertexArray.Bind();
        _currentTexture!.Bind(0);
        _vertexBuffer.UpdateData(MemoryMarshal.AsBytes(_vertices.AsSpan(0, vertexCount)));
        _device.DrawIndexed(_quadCount * IndicesPerQuad);

        _statsDrawCallCount++;
        if (_quadCount > _statsMaxQuadsInBatch)
        {
            _statsMaxQuadsInBatch = _quadCount;
        }

        _quadCount = 0;
    }
}

using System.Numerics;
using Engine.Core;
using Engine.Graphics;
using Engine.Mathematics;
using Engine.Scene;
using SceneType = Engine.Scene.Scene;

namespace Engine.Rendering;

/// <summary>Per-frame diagnostics captured by <see cref="Renderer3D"/> and finalized in <see cref="Renderer3D.End"/>.</summary>
/// <param name="DrawCallCount">Number of indexed mesh draw calls issued during the frame.</param>
/// <param name="TriangleCount">Number of triangles submitted during the frame.</param>
public readonly record struct Renderer3DStats(int DrawCallCount, int TriangleCount);

/// <summary>
/// Minimal 3D renderer using depth testing, a single directional light + ambient, optional textures
/// and a default GLSL 330 core lit shader. Complements <see cref="Renderer2D"/>; Begin/End manage the
/// depth-test state so 2D/UI passes remain unaffected. Single-threaded, context-thread only.
/// </summary>
public sealed class Renderer3D : IDisposable
{
    private readonly IGraphicsDevice _device;
    private readonly IShader _shader;
    private readonly ITexture _whiteTexture;
    private Vector3 _directionalLightDirection = Vector3.Normalize(new Vector3(-0.5f, -1f, -0.3f));
    private Vector3 _directionalLightColor = Vector3.One;
    private Vector3 _ambientColor = new(0.25f, 0.25f, 0.30f);
    private int _statsDrawCalls;
    private int _statsTriangles;
    private CullMode _currentCullMode = CullMode.Back;
    private bool _hasMaterialUniforms;
    private Vector3 _lastColor;
    private float _lastAlphaCutoff;
    private Vector2 _lastTextureTiling;
    private Vector2 _lastTextureOffset;
    private ITexture? _boundTexture;
    private bool _isDrawing;
    private bool _skipFrame;
    private bool _disposed;

    /// <summary>Creates the renderer and its GPU resources (shader, white fallback texture).</summary>
    /// <param name="device">Initialized graphics device (context current).</param>
    /// <param name="logger">Logger for diagnostics.</param>
    public Renderer3D(IGraphicsDevice device, ILogger logger)
    {
        ArgumentNullException.ThrowIfNull(device);
        ArgumentNullException.ThrowIfNull(logger);

        if (!device.IsInitialized)
        {
            throw new InvalidOperationException("The graphics device must be initialized before creating the renderer.");
        }

        _device = device;

        IShader? shader = null;
        ITexture? whiteTexture = null;

        try
        {
            shader = device.CreateShader(DefaultLitShader.Description);
            whiteTexture = device.CreateTexture(new TextureDescription
            {
                Width = 1,
                Height = 1,
                Pixels = new byte[] { 255, 255, 255, 255 },
                Filter = TextureFilter.Nearest,
            });

            _shader = shader;
            _whiteTexture = whiteTexture;
        }
        catch
        {
            whiteTexture?.Dispose();
            shader?.Dispose();
            throw;
        }

        logger.LogDebug("Renderer3D created.");
    }

    /// <summary>Gets whether a 3D draw pass is active (between <see cref="Begin"/> and <see cref="End"/>).</summary>
    public bool IsDrawing => _isDrawing;

    /// <summary>Gets diagnostics for the most recently completed 3D pass (finalized in <see cref="End"/>).</summary>
    public Renderer3DStats Stats { get; private set; }

    /// <summary>Gets or sets the direction the directional light travels (finite, non-zero). Defaults to (-0.5,-1,-0.3) normalized.</summary>
    public Vector3 DirectionalLightDirection
    {
        get => _directionalLightDirection;
        set
        {
            Finite(value, nameof(value));

            if (value.LengthSquared() < 1e-12f)
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, "Light direction must not be zero.");
            }

            _directionalLightDirection = Vector3.Normalize(value);
        }
    }

    /// <summary>Gets or sets the directional light color (finite RGB). Defaults to white.</summary>
    public Vector3 DirectionalLightColor
    {
        get => _directionalLightColor;
        set
        {
            Finite(value, nameof(value));
            _directionalLightColor = value;
        }
    }

    /// <summary>Gets or sets the ambient light color (finite RGB). Defaults to (0.25,0.25,0.30).</summary>
    public Vector3 AmbientColor
    {
        get => _ambientColor;
        set
        {
            Finite(value, nameof(value));
            _ambientColor = value;
        }
    }

    /// <summary>Begins a 3D depth-tested pass for <paramref name="camera"/>.</summary>
    /// <param name="camera">Perspective camera.</param>
    public void Begin(Camera3D camera)
    {
        ArgumentNullException.ThrowIfNull(camera);
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (_isDrawing)
        {
            throw new InvalidOperationException("Begin has already been called; call End before starting a new pass.");
        }

        _isDrawing = true;
        _statsDrawCalls = 0;
        _statsTriangles = 0;
        Stats = default;

        var width = _device.FramebufferWidth;
        var height = _device.FramebufferHeight;

        if (width <= 0 || height <= 0)
        {
            _skipFrame = true;
            return;
        }

        try
        {
            _skipFrame = false;

            var viewProjection = camera.GetViewProjectionMatrix((float)width / height);
            _device.EnableDepthTest(true);
            _device.EnableCulling(true);
            _device.SetCullFace(CullFaceMode.Back);
            _currentCullMode = CullMode.Back;

            _hasMaterialUniforms = false;
            _boundTexture = null;
            _shader.Bind();
            _shader.SetUniform("uViewProjection", viewProjection);
            _shader.SetUniform("uTexture", 0);
            _shader.SetUniform("uLightDirection", _directionalLightDirection);
            _shader.SetUniform("uLightColor", _directionalLightColor);
            _shader.SetUniform("uAmbientColor", _ambientColor);
        }
        catch
        {
            _isDrawing = false;
            _skipFrame = false;

            try
            {
                _device.EnableCulling(false);
                _device.EnableDepthTest(false);
            }
            catch
            {
                // Preserve the original setup exception.
            }

            throw;
        }
    }

    /// <summary>Draws a mesh with the given world transform, optional texture and RGB tint.</summary>
    /// <param name="worldTransform">World transform (row-vector convention).</param>
    /// <param name="mesh">Mesh to draw; must not be null.</param>
    /// <param name="texture">Optional texture; null uses the shared white fallback.</param>
    /// <param name="color">RGB tint (alpha ignored for opaque draws).</param>
    public void DrawMesh(in Matrix4x4 worldTransform, Mesh mesh, ITexture? texture, Color color) =>
        DrawMesh(worldTransform, mesh, texture, color, 0f, Vector2.One, Vector2.Zero, CullMode.Back);

    /// <summary>
    /// Draws a mesh with texture transform, alpha cutout and face culling options.
    /// </summary>
    /// <param name="worldTransform">World transform (row-vector convention).</param>
    /// <param name="mesh">Mesh to draw; must not be null.</param>
    /// <param name="texture">Optional texture; null uses the shared white fallback.</param>
    /// <param name="color">RGB tint multiplied with vertex color and texture.</param>
    /// <param name="alphaCutoff">Alpha cutoff in [0, 1]; 0 disables cutout, otherwise fragments with texture alpha below it are discarded.</param>
    /// <param name="textureTiling">Positive finite UV scale.</param>
    /// <param name="textureOffset">Finite UV offset.</param>
    /// <param name="cullMode">Triangle face culling mode.</param>
    public void DrawMesh(
        in Matrix4x4 worldTransform,
        Mesh mesh,
        ITexture? texture,
        Color color,
        float alphaCutoff,
        Vector2 textureTiling,
        Vector2 textureOffset,
        CullMode cullMode = CullMode.Back)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(mesh);

        if (!float.IsFinite(alphaCutoff) || alphaCutoff is < 0f or > 1f)
        {
            throw new ArgumentOutOfRangeException(nameof(alphaCutoff), alphaCutoff, "AlphaCutoff must be finite and in [0, 1].");
        }

        if (!float.IsFinite(textureTiling.X) || !float.IsFinite(textureTiling.Y) ||
            textureTiling.X <= 0f || textureTiling.Y <= 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(textureTiling), textureTiling, "TextureTiling must be finite and positive.");
        }

        if (!float.IsFinite(textureOffset.X) || !float.IsFinite(textureOffset.Y))
        {
            throw new ArgumentOutOfRangeException(nameof(textureOffset), textureOffset, "TextureOffset must be finite.");
        }

        if (!Enum.IsDefined(cullMode))
        {
            throw new ArgumentOutOfRangeException(nameof(cullMode), cullMode, "Unknown cull mode.");
        }

        if (!_isDrawing)
        {
            throw new InvalidOperationException("Begin must be called before DrawMesh.");
        }

        if (_skipFrame)
        {
            return;
        }

        ApplyCullMode(cullMode);

        _shader.Bind();
        _shader.SetUniform("uModel", worldTransform);
        _shader.SetUniform("uNormalMatrix", ComputeNormalMatrix(worldTransform));

        var colorVector = new Vector3(color.R, color.G, color.B);

        if (!_hasMaterialUniforms || _lastColor != colorVector)
        {
            _shader.SetUniform("uColor", colorVector);
            _lastColor = colorVector;
        }

        if (!_hasMaterialUniforms || _lastAlphaCutoff != alphaCutoff)
        {
            _shader.SetUniform("uAlphaCutoff", alphaCutoff);
            _lastAlphaCutoff = alphaCutoff;
        }

        if (!_hasMaterialUniforms || _lastTextureTiling != textureTiling)
        {
            _shader.SetUniform("uTextureTiling", textureTiling);
            _lastTextureTiling = textureTiling;
        }

        if (!_hasMaterialUniforms || _lastTextureOffset != textureOffset)
        {
            _shader.SetUniform("uTextureOffset", textureOffset);
            _lastTextureOffset = textureOffset;
        }

        _hasMaterialUniforms = true;

        var effectiveTexture = texture ?? _whiteTexture;

        if (!ReferenceEquals(_boundTexture, effectiveTexture))
        {
            effectiveTexture.Bind(0);
            _boundTexture = effectiveTexture;
        }

        mesh.Bind();
        _device.DrawIndexed(mesh.IndexCount);

        _statsDrawCalls++;
        _statsTriangles += mesh.IndexCount / 3;
    }

    private static Matrix4x4 ComputeNormalMatrix(in Matrix4x4 worldTransform)
    {
        if (!Matrix4x4.Invert(worldTransform, out var inverse))
        {
            return Matrix4x4.Identity;
        }

        var transposed = Matrix4x4.Transpose(inverse);
        return new Matrix4x4(
            transposed.M11,
            transposed.M12,
            transposed.M13,
            0f,
            transposed.M21,
            transposed.M22,
            transposed.M23,
            0f,
            transposed.M31,
            transposed.M32,
            transposed.M33,
            0f,
            0f,
            0f,
            0f,
            1f);
    }

    /// <summary>Convenience pass drawing all visible <see cref="MeshRenderer"/> entities in scene order.</summary>
    /// <param name="scene">Scene to draw.</param>
    /// <param name="camera">Perspective camera.</param>
    public void DrawScene(SceneType scene, Camera3D camera)
    {
        ArgumentNullException.ThrowIfNull(scene);
        ArgumentNullException.ThrowIfNull(camera);

        Begin(camera);

        try
        {
            var entities = scene.Entities;

            for (var entityIndex = 0; entityIndex < entities.Count; entityIndex++)
            {
                var entity = entities[entityIndex];

                if (entity.IsDestroyed ||
                    !entity.TryGetComponent<MeshRenderer>(out var renderer) ||
                    renderer is null ||
                    !renderer.Visible ||
                    renderer.Mesh is null)
                {
                    continue;
                }

                DrawMesh(
                    entity.Transform.WorldMatrix,
                    renderer.Mesh,
                    renderer.Texture,
                    renderer.Color,
                    renderer.AlphaCutoff,
                    renderer.TextureTiling,
                    renderer.TextureOffset,
                    renderer.CullMode);
            }
        }
        finally
        {
            End();
        }
    }

    /// <summary>Ends the 3D pass, disables depth testing, and finalizes <see cref="Stats"/>.</summary>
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
                _device.EnableCulling(false);
                _device.EnableDepthTest(false);
                Stats = new Renderer3DStats(_statsDrawCalls, _statsTriangles);
            }
        }
        finally
        {
            _isDrawing = false;
            _skipFrame = false;
            _hasMaterialUniforms = false;
            _boundTexture = null;
        }
    }

    /// <summary>Releases shader/texture resources. Idempotent.</summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _isDrawing = false;
        _skipFrame = false;
        _shader.Dispose();
        _whiteTexture.Dispose();
    }

    private void ApplyCullMode(CullMode mode)
    {
        if (_currentCullMode == mode)
        {
            return;
        }

        if (mode == CullMode.None)
        {
            _device.EnableCulling(false);
        }
        else
        {
            _device.EnableCulling(true);
            _device.SetCullFace(mode == CullMode.Front ? CullFaceMode.Front : CullFaceMode.Back);
        }

        _currentCullMode = mode;
    }

    private static void Finite(Vector3 value, string paramName)
    {
        if (!float.IsFinite(value.X) || !float.IsFinite(value.Y) || !float.IsFinite(value.Z))
        {
            throw new ArgumentOutOfRangeException(paramName, value, "Vector components must be finite.");
        }
    }
}

internal static class DefaultLitShader
{
    public const string VertexSource = """
        #version 330 core
        layout(location = 0) in vec3 aPosition;
        layout(location = 1) in vec3 aNormal;
        layout(location = 2) in vec4 aColor;
        layout(location = 3) in vec2 aTexCoord;

        uniform mat4 uViewProjection;
        uniform mat4 uModel;
        uniform mat4 uNormalMatrix;
        uniform vec2 uTextureTiling;
        uniform vec2 uTextureOffset;

        out vec3 vNormal;
        out vec4 vColor;
        out vec2 vTexCoord;

        void main()
        {
            vec4 worldPosition = uModel * vec4(aPosition, 1.0);
            gl_Position = uViewProjection * worldPosition;
            vNormal = mat3(uNormalMatrix) * aNormal;
            vColor = aColor;
            vTexCoord = (aTexCoord * uTextureTiling) + uTextureOffset;
        }
        """;

    public const string FragmentSource = """
        #version 330 core
        in vec3 vNormal;
        in vec4 vColor;
        in vec2 vTexCoord;

        uniform sampler2D uTexture;
        uniform vec3 uColor;
        uniform vec3 uLightDirection;
        uniform vec3 uLightColor;
        uniform vec3 uAmbientColor;
        uniform float uAlphaCutoff;

        out vec4 FragColor;

        void main()
        {
            vec4 tex = texture(uTexture, vTexCoord);
            if (uAlphaCutoff > 0.0 && tex.a < uAlphaCutoff)
            {
                discard;
            }

            vec3 baseColor = vColor.rgb * tex.rgb * uColor;
            float ndl = max(dot(normalize(vNormal), normalize(-uLightDirection)), 0.0);
            vec3 lit = baseColor * (uAmbientColor + (uLightColor * ndl));
            FragColor = vec4(lit, vColor.a * tex.a);
        }
        """;

    public static ShaderDescription Description => new(VertexSource, FragmentSource);
}

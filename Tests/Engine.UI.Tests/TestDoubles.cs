using System.Numerics;
using Engine.Core;
using Engine.Graphics;
using Engine.Mathematics;

namespace Engine.UI.Tests;

internal sealed class FakeLogger : ILogger
{
    public bool IsEnabled(LogLevel level) => false;

    public void Log(LogLevel level, string message, Exception? exception = null)
    {
    }
}

internal sealed class FakeGraphicsDevice : IGraphicsDevice
{
    public bool IsInitialized { get; set; } = true;

    public GraphicsDeviceInfo Info { get; } = new()
    {
        Backend = "Fake",
        ApiVersion = new Version(3, 3),
        VersionString = "fake",
        Vendor = "fake",
        Renderer = "fake",
        ShadingLanguageVersion = "330",
    };

    public int FramebufferWidth { get; set; } = 1600;

    public int FramebufferHeight { get; set; } = 1200;

    public List<int> DrawIndexCounts { get; } = new();

    public List<ScissorOperation> ScissorOperations { get; } = new();

    public List<FakeTexture> Textures { get; } = new();

    public List<FakeShader> Shaders { get; } = new();

    public List<FakeBuffer> Buffers { get; } = new();

    public List<FakeVertexArray> VertexArrays { get; } = new();

    public void Initialize() => IsInitialized = true;

    public void SetScissor(int x, int y, int width, int height) =>
        ScissorOperations.Add(new ScissorOperation(true, x, y, width, height));

    public void ResetScissor() => ScissorOperations.Add(new ScissorOperation(false, 0, 0, 0, 0));

    public void EnableDepthTest(bool enabled)
    {
    }

    public void EnableCulling(bool enabled)
    {
    }

    public void SetCullFace(Engine.Graphics.CullFaceMode mode)
    {
    }

    public void Clear(Color color)
    {
    }

    public void Present()
    {
    }

    public IShader CreateShader(ShaderDescription description)
    {
        var shader = new FakeShader(description);
        Shaders.Add(shader);
        return shader;
    }

    public IBuffer CreateBuffer(BufferDescription description)
    {
        var buffer = new FakeBuffer(description);
        Buffers.Add(buffer);
        return buffer;
    }

    public ITexture CreateTexture(TextureDescription description)
    {
        var texture = new FakeTexture(description);
        Textures.Add(texture);
        return texture;
    }

    public IVertexArray CreateVertexArray(VertexArrayDescription description)
    {
        var vertexArray = new FakeVertexArray(description);
        VertexArrays.Add(vertexArray);
        return vertexArray;
    }

    public void DrawIndexed(int indexCount) => DrawIndexCounts.Add(indexCount);

    public void Dispose()
    {
    }
}

internal readonly record struct ScissorOperation(bool Enabled, int X, int Y, int Width, int Height);

internal sealed class FakeShader(ShaderDescription description) : IShader
{
    public ShaderDescription Description { get; } = description;

    public List<(string Name, object Value)> Uniforms { get; } = new();

    public bool IsDisposed { get; private set; }

    public void Bind()
    {
    }

    public void SetUniform(string name, int value) => Uniforms.Add((name, value));

    public void SetUniform(string name, float value) => Uniforms.Add((name, value));
        public void SetUniform(string name, Vector2 value) => Uniforms.Add((name, value));

    public void SetUniform(string name, Vector3 value) => Uniforms.Add((name, value));

    public void SetUniform(string name, Matrix4x4 value) => Uniforms.Add((name, value));

    public void Dispose() => IsDisposed = true;
}

internal sealed class FakeBuffer(BufferDescription description) : IBuffer
{
    public BufferDescription Description { get; } = description;

    public int SizeInBytes => Description.SizeInBytes;

    public List<byte[]> Updates { get; } = new();

    public bool IsDisposed { get; private set; }

    public void UpdateData(ReadOnlySpan<byte> data)
    {
        ObjectDisposedException.ThrowIf(IsDisposed, this);
        Updates.Add(data.ToArray());
    }

    public void Dispose() => IsDisposed = true;
}

internal sealed class FakeTexture(TextureDescription description) : ITexture
{
    public TextureDescription Description { get; } = description;

    public int Width => Description.Width;

    public int Height => Description.Height;

    public List<(int X, int Y, int Width, int Height)> RegionUpdates { get; } = new();

    public bool IsDisposed { get; private set; }

    public void Bind(int slot)
    {
    }

    public void UpdateRegion(int x, int y, int width, int height, ReadOnlyMemory<byte> pixels)
    {
        ObjectDisposedException.ThrowIf(IsDisposed, this);
        RegionUpdates.Add((x, y, width, height));
    }

    public void Dispose() => IsDisposed = true;
}

internal sealed class FakeVertexArray(VertexArrayDescription description) : IVertexArray
{
    public VertexArrayDescription Description { get; } = description;

    public bool IsDisposed { get; private set; }

    public void Bind()
    {
    }

    public void Dispose() => IsDisposed = true;
}

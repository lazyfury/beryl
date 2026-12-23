using Engine.Graphics;
using Silk.NET.OpenGL;

namespace Engine.Graphics.OpenGL;

internal sealed class OpenGLBuffer : IBuffer
{
    private readonly GL _gl;
    private uint _handle;

    private OpenGLBuffer(GL gl, uint handle, int sizeInBytes)
    {
        _gl = gl;
        _handle = handle;
        SizeInBytes = sizeInBytes;
    }

    public int SizeInBytes { get; }

    internal uint Handle => _handle;

    internal static OpenGLBuffer Create(GL gl, BufferDescription description)
    {
        if (description.SizeInBytes <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(description),
                description.SizeInBytes,
                "Buffer size must be greater than zero.");
        }

        var handle = gl.GenBuffer();
        if (handle == 0)
        {
            throw new GraphicsException("Failed to create an OpenGL buffer.");
        }

        var usage = description.Usage == BufferUsage.Dynamic
            ? BufferUsageARB.DynamicDraw
            : BufferUsageARB.StaticDraw;

        var buffer = new OpenGLBuffer(gl, handle, description.SizeInBytes);
        var previousBinding = (uint)gl.GetInteger(GLEnum.ArrayBufferBinding);

        try
        {
            gl.BindBuffer(BufferTargetARB.ArrayBuffer, handle);
            var initialData = new byte[description.SizeInBytes];
            gl.BufferData<byte>(BufferTargetARB.ArrayBuffer, initialData.AsSpan(), usage);
            return buffer;
        }
        catch (Exception exception)
        {
            gl.DeleteBuffer(handle);
            throw new GraphicsException("Failed to allocate the OpenGL buffer.", exception);
        }
        finally
        {
            gl.BindBuffer(BufferTargetARB.ArrayBuffer, previousBinding);
        }
    }

    public void UpdateData(ReadOnlySpan<byte> data)
    {
        ObjectDisposedException.ThrowIf(_handle == 0, this);

        if (data.Length > SizeInBytes)
        {
            throw new ArgumentException(
                $"Data length {data.Length} exceeds buffer capacity {SizeInBytes}.",
                nameof(data));
        }

        if (data.IsEmpty)
        {
            return;
        }

        // GL_ARRAY_BUFFER binding is not part of vertex array state; restore the prior binding.
        var previousBinding = (uint)_gl.GetInteger(GLEnum.ArrayBufferBinding);
        _gl.BindBuffer(BufferTargetARB.ArrayBuffer, _handle);

        try
        {
            _gl.BufferSubData<byte>(BufferTargetARB.ArrayBuffer, 0, data);
        }
        finally
        {
            _gl.BindBuffer(BufferTargetARB.ArrayBuffer, previousBinding);
        }
    }

    public void Dispose()
    {
        var handle = _handle;
        if (handle == 0)
        {
            return;
        }

        _handle = 0;
        _gl.DeleteBuffer(handle);
    }
}

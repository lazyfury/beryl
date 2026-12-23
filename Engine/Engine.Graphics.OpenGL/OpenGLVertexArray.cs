using Engine.Graphics;
using Silk.NET.OpenGL;

namespace Engine.Graphics.OpenGL;

internal sealed class OpenGLVertexArray : IVertexArray
{
    private readonly GL _gl;
    private uint _handle;

    private OpenGLVertexArray(GL gl, uint handle)
    {
        _gl = gl;
        _handle = handle;
    }

    internal static OpenGLVertexArray Create(GL gl, VertexArrayDescription description)
    {
        if (description.VertexBuffer is not OpenGLBuffer vertexBuffer)
        {
            throw new ArgumentException(
                "The vertex buffer must have been created by this OpenGL graphics device.",
                nameof(description));
        }

        OpenGLBuffer? indexBuffer = null;
        if (description.IndexBuffer is not null)
        {
            indexBuffer = description.IndexBuffer as OpenGLBuffer
                ?? throw new ArgumentException(
                    "The index buffer must have been created by this OpenGL graphics device.",
                    nameof(description));
        }

        var layout = description.Layout;
        if (layout.StrideBytes <= 0)
        {
            throw new ArgumentException("Vertex stride must be greater than zero.", nameof(description));
        }

        if (layout.Attributes.Count == 0)
        {
            throw new ArgumentException("At least one vertex attribute is required.", nameof(description));
        }

        var attributes = layout.Attributes;

        for (var attributeIndex = 0; attributeIndex < attributes.Count; attributeIndex++)
        {
            var attribute = attributes[attributeIndex];

            if (attribute.Location < 0)
            {
                throw new ArgumentException($"Vertex attribute location {attribute.Location} must not be negative.", nameof(description));
            }

            if (attribute.ComponentCount is < 1 or > 4)
            {
                throw new ArgumentException(
                    $"Vertex attribute {attribute.Location} component count {attribute.ComponentCount} must be between 1 and 4.",
                    nameof(description));
            }

            if (attribute.OffsetBytes < 0 ||
                attribute.OffsetBytes + (attribute.ComponentCount * sizeof(float)) > layout.StrideBytes)
            {
                throw new ArgumentException(
                    $"Vertex attribute {attribute.Location} does not fit within the vertex stride {layout.StrideBytes}.",
                    nameof(description));
            }
        }

        var handle = gl.GenVertexArray();
        if (handle == 0)
        {
            throw new GraphicsException("Failed to create an OpenGL vertex array.");
        }

        var vertexArray = new OpenGLVertexArray(gl, handle);
        var previousVertexArray = (uint)gl.GetInteger(GLEnum.VertexArrayBinding);
        var previousArrayBuffer = (uint)gl.GetInteger(GLEnum.ArrayBufferBinding);

        try
        {
            gl.BindVertexArray(handle);
            gl.BindBuffer(BufferTargetARB.ArrayBuffer, vertexBuffer.Handle);

            for (var attributeIndex = 0; attributeIndex < attributes.Count; attributeIndex++)
            {
                var attribute = attributes[attributeIndex];
                gl.VertexAttribPointer(
                    (uint)attribute.Location,
                    attribute.ComponentCount,
                    VertexAttribPointerType.Float,
                    normalized: false,
                    (uint)layout.StrideBytes,
                    (nint)attribute.OffsetBytes);
                gl.EnableVertexAttribArray((uint)attribute.Location);
            }

            if (indexBuffer is not null)
            {
                // The element array binding is captured by the vertex array object.
                gl.BindBuffer(BufferTargetARB.ElementArrayBuffer, indexBuffer.Handle);
            }

            return vertexArray;
        }
        catch
        {
            gl.DeleteVertexArray(handle);
            throw;
        }
        finally
        {
            gl.BindVertexArray(previousVertexArray);
            gl.BindBuffer(BufferTargetARB.ArrayBuffer, previousArrayBuffer);
        }
    }

    public void Bind()
    {
        ObjectDisposedException.ThrowIf(_handle == 0, this);
        _gl.BindVertexArray(_handle);
    }

    public void Dispose()
    {
        var handle = _handle;
        if (handle == 0)
        {
            return;
        }

        _handle = 0;
        _gl.DeleteVertexArray(handle);
    }
}

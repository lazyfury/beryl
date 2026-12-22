namespace Engine.Graphics;

/// <summary>
/// Backend-agnostic vertex array binding a vertex buffer, an interleaved layout and an optional
/// index buffer. Owned and disposed by the caller.
/// </summary>
public interface IVertexArray : IDisposable
{
    /// <summary>Binds this vertex array for subsequent draw calls.</summary>
    void Bind();
}

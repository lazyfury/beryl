namespace Engine.Graphics;

/// <summary>
/// Backend-agnostic GPU buffer. The target (vertex or index) is determined by how the buffer is
/// referenced from a <see cref="VertexArrayDescription"/>. Owned and disposed by the caller.
/// </summary>
public interface IBuffer : IDisposable
{
    /// <summary>Gets the capacity of the buffer in bytes.</summary>
    int SizeInBytes { get; }

    /// <summary>
    /// Replaces the buffer contents starting at offset zero.
    /// </summary>
    /// <param name="data">Data to upload; length must not exceed <see cref="SizeInBytes"/>.</param>
    void UpdateData(ReadOnlySpan<byte> data);
}

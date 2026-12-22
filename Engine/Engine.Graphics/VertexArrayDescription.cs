namespace Engine.Graphics;

/// <summary>CPU-side description of a vertex array.</summary>
/// <param name="VertexBuffer">Buffer providing vertex data; must belong to the same graphics device.</param>
/// <param name="Layout">Interleaved vertex layout describing the vertex buffer contents.</param>
/// <param name="IndexBuffer">
/// Optional buffer providing 16-bit unsigned indices; required for indexed draws.
/// </param>
public sealed record VertexArrayDescription(
    IBuffer VertexBuffer,
    VertexLayoutDescription Layout,
    IBuffer? IndexBuffer = null);

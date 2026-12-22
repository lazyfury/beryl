namespace Engine.Graphics;

/// <summary>Describes one floating-point vertex attribute within a vertex buffer.</summary>
/// <param name="Location">Shader attribute location (<c>layout(location = N)</c>).</param>
/// <param name="ComponentCount">Number of float components (1–4).</param>
/// <param name="OffsetBytes">Byte offset of the attribute within one vertex.</param>
public sealed record VertexAttributeDescription(int Location, int ComponentCount, int OffsetBytes);

/// <summary>Interleaved vertex layout description.</summary>
/// <param name="StrideBytes">Size of one vertex in bytes.</param>
/// <param name="Attributes">Attribute descriptions.</param>
public sealed record VertexLayoutDescription(int StrideBytes, IReadOnlyList<VertexAttributeDescription> Attributes);

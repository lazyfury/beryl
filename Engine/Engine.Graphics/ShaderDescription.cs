namespace Engine.Graphics;

/// <summary>CPU-side description of a shader program consisting of a vertex and a fragment stage.</summary>
/// <param name="VertexSource">Vertex shader source. Phase 2 uses GLSL 330 core.</param>
/// <param name="FragmentSource">Fragment shader source. Phase 2 uses GLSL 330 core.</param>
public sealed record ShaderDescription(string VertexSource, string FragmentSource);

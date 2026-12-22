using System.Runtime.InteropServices;
using Engine.Graphics;
using Engine.Mathematics;
using System.Numerics;

namespace Engine.Rendering;

/// <summary>Interleaved sprite vertex: position (3 floats), color (4 floats), texture coordinate (2 floats).</summary>
[StructLayout(LayoutKind.Sequential)]
internal readonly struct SpriteVertex
{
    /// <summary>Size of one vertex in bytes.</summary>
    public const int SizeInBytes = 36;

    /// <summary>Vertex layout matching the attribute locations of the default sprite shader.</summary>
    public static readonly VertexLayoutDescription Layout = new(
        SizeInBytes,
        [
            new VertexAttributeDescription(0, 3, 0),
            new VertexAttributeDescription(1, 4, 12),
            new VertexAttributeDescription(2, 2, 28),
        ]);

    public readonly Vector3 Position;
    public readonly Color Color;
    public readonly Vector2 TexCoord;

    public SpriteVertex(Vector3 position, Color color, Vector2 texCoord)
    {
        Position = position;
        Color = color;
        TexCoord = texCoord;
    }
}

/// <summary>Default GLSL 330 core sprite shader: textured/colored quads with view-projection transform.</summary>
internal static class DefaultSpriteShader
{
    public const string VertexSource = """
        #version 330 core
        layout(location = 0) in vec3 aPosition;
        layout(location = 1) in vec4 aColor;
        layout(location = 2) in vec2 aTexCoord;

        uniform mat4 uViewProjection;

        out vec4 vColor;
        out vec2 vTexCoord;

        void main()
        {
            vColor = aColor;
            vTexCoord = aTexCoord;
            gl_Position = uViewProjection * vec4(aPosition, 1.0);
        }
        """;

    public const string FragmentSource = """
        #version 330 core
        in vec4 vColor;
        in vec2 vTexCoord;

        uniform sampler2D uTexture;

        out vec4 FragColor;

        void main()
        {
            FragColor = texture(uTexture, vTexCoord) * vColor;
        }
        """;

    public static ShaderDescription Description => new(VertexSource, FragmentSource);
}

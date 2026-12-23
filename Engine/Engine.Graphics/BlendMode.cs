namespace Engine.Graphics;

/// <summary>Blend modes supported by the graphics device for 2D/3D drawing.</summary>
public enum BlendMode
{
    /// <summary>Standard alpha blending: <c>src * src.a + dst * (1 - src.a)</c>.</summary>
    Alpha,

    /// <summary>Additive blending: <c>src * src.a + dst</c> (used for 2D light overlays).</summary>
    Additive,

    /// <summary>Multiplicative blending: <c>src.rgb * dst.rgb</c> (used for 2D lightmap composition).</summary>
    Multiply,
}

namespace Engine.Procedural.Textures;

/// <summary>Kind of procedural test/prototype texture produced by <see cref="ProceduralTextures"/>.</summary>
public enum ProceduralTextureKind
{
    /// <summary>Uniform solid color.</summary>
    SolidColor,

    /// <summary>Checkerboard cells alternating primary/secondary colors.</summary>
    Checker,

    /// <summary>Base color with grid lines every cell size.</summary>
    Grid,

    /// <summary>Grid with center axis lines in the accent color.</summary>
    UvGrid,

    /// <summary>Deterministic seeded value noise blended between primary and secondary colors.</summary>
    Noise,

    /// <summary>Linear gradient between primary and secondary colors at the configured angle.</summary>
    Gradient,

    /// <summary>Transparent background with a crosshair centered marker.</summary>
    MarkerCrosshair,

    /// <summary>Transparent background with an upward-pointing arrow marker.</summary>
    MarkerArrow,

    /// <summary>Transparent background with a filled circle marker.</summary>
    MarkerCircle,

    /// <summary>Transparent background with an outlined box marker.</summary>
    MarkerBox,
}

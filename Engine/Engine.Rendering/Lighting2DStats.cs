namespace Engine.Rendering;

/// <summary>Diagnostics for the most recent <see cref="Lighting2DRenderer.Render"/> lightmap bake.</summary>
/// <param name="VisibleLightCount">Point lights intersecting the camera bounds and baked.</param>
/// <param name="CulledLightCount">Point lights skipped by camera-bounds culling.</param>
/// <param name="VisibleOccluderCount">Box occluders intersecting the camera bounds.</param>
/// <param name="CulledOccluderCount">Box occluders skipped by camera-bounds culling.</param>
/// <param name="ShadowRayTests">Number of light-to-pixel edge segment intersection tests performed.</param>
/// <param name="LightmapWidth">Width of the baked lightmap texture in pixels.</param>
/// <param name="LightmapHeight">Height of the baked lightmap texture in pixels.</param>
public readonly record struct Lighting2DStats(
    int VisibleLightCount,
    int CulledLightCount,
    int VisibleOccluderCount,
    int CulledOccluderCount,
    long ShadowRayTests,
    int LightmapWidth,
    int LightmapHeight);

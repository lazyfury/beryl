namespace Engine.Rendering;

/// <summary>Per-frame diagnostics captured by <see cref="Renderer2D"/> and finalized in <see cref="Renderer2D.End"/>.</summary>
/// <param name="QuadCount">Number of quads drawn during the frame (excluding culled quads).</param>
/// <param name="DrawCallCount">Number of indexed draw calls (flushes) issued during the frame.</param>
/// <param name="MaxQuadsInBatch">Largest number of quads contained in a single draw call during the frame.</param>
/// <param name="CulledQuadCount">Number of offscreen quads skipped by camera culling during the frame.</param>
/// <param name="TextureSwitchCount">Number of non-empty batch flushes caused by a texture change during the frame.</param>
public readonly record struct Renderer2DStats(
    int QuadCount,
    int DrawCallCount,
    int MaxQuadsInBatch,
    int CulledQuadCount = 0,
    int TextureSwitchCount = 0);

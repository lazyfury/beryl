namespace Engine.Rendering;

/// <summary>Per-frame diagnostics captured by <see cref="Renderer2D"/> and finalized in <see cref="Renderer2D.End"/>.</summary>
/// <param name="QuadCount">Number of quads submitted during the frame.</param>
/// <param name="DrawCallCount">Number of indexed draw calls (flushes) issued during the frame.</param>
/// <param name="MaxQuadsInBatch">Largest number of quads contained in a single draw call during the frame.</param>
public readonly record struct Renderer2DStats(int QuadCount, int DrawCallCount, int MaxQuadsInBatch);

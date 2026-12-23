namespace Engine.Text;

/// <summary>
/// Diagnostics for the most recent <see cref="TextRenderer.DrawWorldLabels"/> call: how many label
/// layouts were recomputed versus served from per-label caches.
/// </summary>
/// <param name="WorldLayoutBuildCount">Number of world label layouts recomputed.</param>
/// <param name="WorldLayoutCacheHitCount">Number of world label layouts served from cache.</param>
public readonly record struct TextRendererStats(int WorldLayoutBuildCount, int WorldLayoutCacheHitCount);

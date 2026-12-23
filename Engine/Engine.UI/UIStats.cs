namespace Engine.UI;

/// <summary>
/// Snapshot of UI system diagnostics for the most recent <see cref="UISystem.Update"/> /
/// <see cref="UISystem.Draw"/> cycle. Layout/input counters are filled by <c>Update</c> (and by
/// <c>Draw</c> when called without a preceding <c>Update</c>); draw counters are filled by <c>Draw</c>.
/// </summary>
/// <param name="ViewportCount">Number of registered viewports.</param>
/// <param name="VisibleViewportCount">Number of registered viewports with <c>Visible</c> set.</param>
/// <param name="ButtonCount">Number of visible button elements collected during the last update.</param>
/// <param name="LayoutResolveCount">
/// Number of viewports whose layout tree was actually re-resolved during the current cycle
/// (0 on cache hits).
/// </param>
/// <param name="DrawPassCount">Number of screen-space draw passes (visible viewports drawn).</param>
/// <param name="DrawnElementCount">Number of elements with a positive rect whose draw handler ran.</param>
/// <param name="NineSliceQuadCount">Number of quads emitted by nine-slice elements, including solid fallback quads.</param>
/// <param name="TextLayoutBuildCount">Number of text layouts recomputed during the last draw.</param>
/// <param name="TextLayoutCacheHitCount">Number of text layouts served from per-widget caches during the last draw.</param>
public readonly record struct UIStats(
    int ViewportCount,
    int VisibleViewportCount,
    int ButtonCount,
    int LayoutResolveCount,
    int DrawPassCount,
    int DrawnElementCount,
    int NineSliceQuadCount,
    int TextLayoutBuildCount,
    int TextLayoutCacheHitCount);

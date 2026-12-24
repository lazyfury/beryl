using System.Numerics;
using Engine.Graphics;
using Engine.Mathematics;
using Engine.Rendering;
using Engine.Text;

namespace Sandbox.Game.Demos;

/// <summary>Small screen-space drawing/text helpers shared by the arcade grid demos.</summary>
internal static class ArcadeScreen
{
    /// <summary>Draws a solid-color rectangle using top-left logical pixel coordinates and +Y down.</summary>
    public static void FillRect(
        Renderer2D renderer,
        float screenHeight,
        float x,
        float y,
        float width,
        float height,
        Color color)
    {
        if (width <= 0f || height <= 0f)
        {
            return;
        }

        var center = new Vector2(x + (width * 0.5f), screenHeight - (y + (height * 0.5f)));
        renderer.DrawSprite(
            Matrix4x4.CreateTranslation(center.X, center.Y, 0f),
            new Vector2(width, height),
            null,
            color);
    }

    /// <summary>Draws a rectangle border of the given thickness inside the supplied top-left rect.</summary>
    public static void StrokeRect(
        Renderer2D renderer,
        float screenHeight,
        float x,
        float y,
        float width,
        float height,
        float thickness,
        Color color)
    {
        FillRect(renderer, screenHeight, x, y, width, thickness, color);
        FillRect(renderer, screenHeight, x, y + height - thickness, width, thickness, color);
        FillRect(renderer, screenHeight, x, y, thickness, height, color);
        FillRect(renderer, screenHeight, x + width - thickness, y, thickness, height, color);
    }

    /// <summary>Blends two colors by <paramref name="t"/> in [0, 1].</summary>
    public static Color Lerp(Color from, Color to, float t)
    {
        t = Math.Clamp(t, 0f, 1f);
        return new Color(
            from.R + ((to.R - from.R) * t),
            from.G + ((to.G - from.G) * t),
            from.B + ((to.B - from.B) * t),
            from.A + ((to.A - from.A) * t));
    }
}

/// <summary>
/// Caches <see cref="TextLayoutResult"/> instances and draws screen-space text with top-left
/// logical pixel coordinates inside an active <see cref="Renderer2D.BeginScreen"/> pass.
/// </summary>
internal sealed class ScreenTextCache
{
    private const int MaxCachedLayouts = 128;
    private readonly FontFace _font;
    private readonly Dictionary<(string Text, float FontSize, float RasterScale), TextLayoutResult> _layouts = [];

    public ScreenTextCache(FontFace font)
    {
        ArgumentNullException.ThrowIfNull(font);
        _font = font;
    }

    public TextLayoutResult GetLayout(string text, float fontSize, float rasterScale)
    {
        var key = (text, fontSize, rasterScale);

        if (_layouts.TryGetValue(key, out var layout))
        {
            return layout;
        }

        if (_layouts.Count >= MaxCachedLayouts)
        {
            _layouts.Clear();
        }

        layout = TextLayoutEngine.Layout(
            _font,
            text,
            new TextLayoutOptions
            {
                FontSize = fontSize,
                RasterScale = rasterScale,
            });
        _layouts[key] = layout;
        return layout;
    }

    public float DrawLeft(
        TextRenderer textRenderer,
        Renderer2D renderer,
        string text,
        float x,
        float y,
        float fontSize,
        float rasterScale,
        float screenHeight,
        Color color)
    {
        var layout = GetLayout(text, fontSize, rasterScale);
        textRenderer.DrawScreenLayout(renderer, _font, layout, new Vector2(x, y), color, screenHeight);
        return layout.Size.X;
    }

    public float DrawRight(
        TextRenderer textRenderer,
        Renderer2D renderer,
        string text,
        float rightX,
        float y,
        float fontSize,
        float rasterScale,
        float screenHeight,
        Color color)
    {
        var layout = GetLayout(text, fontSize, rasterScale);
        textRenderer.DrawScreenLayout(renderer, _font, layout, new Vector2(rightX - layout.Size.X, y), color, screenHeight);
        return layout.Size.X;
    }

    public float DrawCentered(
        TextRenderer textRenderer,
        Renderer2D renderer,
        string text,
        float centerX,
        float y,
        float fontSize,
        float rasterScale,
        float screenHeight,
        Color color)
    {
        var layout = GetLayout(text, fontSize, rasterScale);
        textRenderer.DrawScreenLayout(renderer, _font, layout, new Vector2(centerX - (layout.Size.X * 0.5f), y), color, screenHeight);
        return layout.Size.X;
    }
}

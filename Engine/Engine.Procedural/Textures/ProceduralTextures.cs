using System.Numerics;
using Engine.Assets;
using Engine.Graphics;
using Engine.Mathematics;

namespace Engine.Procedural.Textures;

/// <summary>
/// Deterministic procedural texture generators for prototyping/grayboxing. CPU generation returns
/// RGBA8 <see cref="ImageData"/>; GPU creation wraps an <see cref="ITexture"/> in a
/// <see cref="TextureAsset"/> owned by the caller (dispose on the context thread).
/// </summary>
public static class ProceduralTextures
{
    private const int MaxDimension = 4096;

    /// <summary>Generates RGBA8 pixels for the requested pattern. Same inputs produce identical output.</summary>
    /// <param name="kind">Pattern kind.</param>
    /// <param name="options">Generation options; defaults are used when null.</param>
    /// <returns>The generated image data.</returns>
    /// <exception cref="ArgumentException">Thrown when options are invalid or the kind is unknown.</exception>
    public static ImageData CreateImage(ProceduralTextureKind kind, ProceduralTextureOptions? options = null)
    {
        var opts = options ?? new ProceduralTextureOptions();
        ValidateOptions(opts);

        var pixels = new byte[checked(opts.Width * opts.Height * 4)];

        switch (kind)
        {
            case ProceduralTextureKind.SolidColor:
                Fill(pixels, opts.Width, opts.Height, (_, _) => opts.PrimaryColor);
                break;

            case ProceduralTextureKind.Checker:
                Fill(pixels, opts.Width, opts.Height, (x, y) =>
                    (((x / opts.CellSize) + (y / opts.CellSize)) & 1) == 0 ? opts.PrimaryColor : opts.SecondaryColor);
                break;

            case ProceduralTextureKind.Grid:
                Fill(pixels, opts.Width, opts.Height, (x, y) =>
                    IsGridLine(x, y, opts) ? opts.SecondaryColor : opts.PrimaryColor);
                break;

            case ProceduralTextureKind.UvGrid:
                Fill(pixels, opts.Width, opts.Height, (x, y) =>
                    opts.DrawAxisLines && IsAxisLine(x, y, opts) ? opts.AccentColor
                    : IsGridLine(x, y, opts) ? opts.SecondaryColor
                    : opts.PrimaryColor);
                break;

            case ProceduralTextureKind.Noise:
                GenerateNoise(pixels, opts);
                break;

            case ProceduralTextureKind.Gradient:
                GenerateGradient(pixels, opts);
                break;

            case ProceduralTextureKind.MarkerCrosshair:
                DrawCrosshair(pixels, opts);
                break;

            case ProceduralTextureKind.MarkerArrow:
                DrawArrow(pixels, opts);
                break;

            case ProceduralTextureKind.MarkerCircle:
                DrawCircle(pixels, opts);
                break;

            case ProceduralTextureKind.MarkerBox:
                DrawBoxMarker(pixels, opts);
                break;

            default:
                throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown procedural texture kind.");
        }

        return new ImageData(opts.Width, opts.Height, pixels);
    }

    /// <summary>Generates the pattern and uploads it as a GPU texture asset owned by the caller.</summary>
    /// <param name="device">Initialized graphics device (context current on the calling thread).</param>
    /// <param name="kind">Pattern kind.</param>
    /// <param name="options">Generation options; defaults are used when null.</param>
    /// <returns>A texture asset that must be disposed before the device.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="device"/> is null.</exception>
    /// <exception cref="InvalidOperationException">Thrown when the device is not initialized.</exception>
    public static TextureAsset CreateTexture(
        IGraphicsDevice device,
        ProceduralTextureKind kind,
        ProceduralTextureOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(device);

        if (!device.IsInitialized)
        {
            throw new InvalidOperationException("The graphics device must be initialized before creating textures.");
        }

        var opts = options ?? new ProceduralTextureOptions();
        var image = CreateImage(kind, opts);
        ITexture? texture = null;

        try
        {
            texture = device.CreateTexture(new TextureDescription
            {
                Width = image.Width,
                Height = image.Height,
                Pixels = image.RgbaPixels,
                Filter = opts.Filter,
                Wrap = opts.Wrap,
            });

            return new TextureAsset(texture);
        }
        catch
        {
            texture?.Dispose();
            throw;
        }
    }

    private static void ValidateOptions(ProceduralTextureOptions options)
    {
        if (options.Width is <= 0 or > MaxDimension)
        {
            throw new ArgumentOutOfRangeException(nameof(options), options.Width, $"Width must be between 1 and {MaxDimension}.");
        }

        if (options.Height is <= 0 or > MaxDimension)
        {
            throw new ArgumentOutOfRangeException(nameof(options), options.Height, $"Height must be between 1 and {MaxDimension}.");
        }

        if (options.CellSize <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(options), options.CellSize, "CellSize must be greater than zero.");
        }

        if (options.LineWidth <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(options), options.LineWidth, "LineWidth must be greater than zero.");
        }

        if (!float.IsFinite(options.GradientAngleDegrees))
        {
            throw new ArgumentOutOfRangeException(nameof(options), options.GradientAngleDegrees, "Gradient angle must be finite.");
        }

        ValidateColor(options.PrimaryColor, nameof(options.PrimaryColor));
        ValidateColor(options.SecondaryColor, nameof(options.SecondaryColor));
        ValidateColor(options.AccentColor, nameof(options.AccentColor));
    }

    private static void ValidateColor(Color color, string paramName)
    {
        if (!float.IsFinite(color.R) || !float.IsFinite(color.G) ||
            !float.IsFinite(color.B) || !float.IsFinite(color.A))
        {
            throw new ArgumentOutOfRangeException(paramName, color, "Color components must be finite.");
        }
    }

    private static void Fill(byte[] pixels, int width, int height, Func<int, int, Color> colorAt)
    {
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                WritePixel(pixels, width, x, y, colorAt(x, y));
            }
        }
    }

    private static bool IsGridLine(int x, int y, ProceduralTextureOptions options) =>
        (x % options.CellSize) < options.LineWidth || (y % options.CellSize) < options.LineWidth;

    private static bool IsAxisLine(int x, int y, ProceduralTextureOptions options)
    {
        var halfWidth = options.Width / 2;
        var halfHeight = options.Height / 2;
        return Math.Abs(x - halfWidth) < options.LineWidth || Math.Abs(y - halfHeight) < options.LineWidth;
    }

    private static void GenerateNoise(byte[] pixels, ProceduralTextureOptions options)
    {
        var cell = (float)options.CellSize;
        var seed = options.Seed;

        for (var y = 0; y < options.Height; y++)
        {
            for (var x = 0; x < options.Width; x++)
            {
                var fx = x / cell;
                var fy = y / cell;
                var x0 = (int)MathF.Floor(fx);
                var y0 = (int)MathF.Floor(fy);
                var tx = Smooth(fx - x0);
                var ty = Smooth(fy - y0);
                var v00 = Hash01(x0, y0, seed);
                var v10 = Hash01(x0 + 1, y0, seed);
                var v01 = Hash01(x0, y0 + 1, seed);
                var v11 = Hash01(x0 + 1, y0 + 1, seed);
                var top = v00 + ((v10 - v00) * tx);
                var bottom = v01 + ((v11 - v01) * tx);
                var value = top + ((bottom - top) * ty);
                WritePixel(pixels, options.Width, x, y, Lerp(options.PrimaryColor, options.SecondaryColor, value));
            }
        }
    }

    private static void GenerateGradient(byte[] pixels, ProceduralTextureOptions options)
    {
        var angle = options.GradientAngleDegrees * (MathF.PI / 180f);
        var direction = new Vector2(MathF.Cos(angle), MathF.Sin(angle));
        var invWidth = options.Width > 1 ? 1f / (options.Width - 1) : 0f;
        var invHeight = options.Height > 1 ? 1f / (options.Height - 1) : 0f;
        var corners = new[]
        {
            Vector2.Dot(new Vector2(0f, 0f), direction),
            Vector2.Dot(new Vector2(1f, 0f), direction),
            Vector2.Dot(new Vector2(0f, 1f), direction),
            Vector2.Dot(new Vector2(1f, 1f), direction),
        };
        var min = corners.Min();
        var max = corners.Max();
        var range = max - min;

        for (var y = 0; y < options.Height; y++)
        {
            for (var x = 0; x < options.Width; x++)
            {
                var nx = x * invWidth;
                var ny = y * invHeight;
                var t = range > 1e-6f ? (Vector2.Dot(new Vector2(nx, ny), direction) - min) / range : 0f;
                WritePixel(pixels, options.Width, x, y, Lerp(options.PrimaryColor, options.SecondaryColor, Math.Clamp(t, 0f, 1f)));
            }
        }
    }

    private const int MarkerSupersample = 4;

    private enum MarkerLayer
    {
        None,
        Primary,
        Accent,
    }

    private static void DrawCrosshair(byte[] pixels, ProceduralTextureOptions options)
    {
        var cx = options.Width * 0.5f;
        var cy = options.Height * 0.5f;
        var armHalf = options.LineWidth * 0.5f;
        var centerHalf = options.LineWidth;

        RenderMarker(pixels, options, (px, py) =>
        {
            if (MathF.Abs(px - cx) <= centerHalf && MathF.Abs(py - cy) <= centerHalf)
            {
                return MarkerLayer.Accent;
            }

            return MathF.Abs(px - cx) <= armHalf || MathF.Abs(py - cy) <= armHalf
                ? MarkerLayer.Primary
                : MarkerLayer.None;
        });
    }

    private static void DrawArrow(byte[] pixels, ProceduralTextureOptions options)
    {
        var margin = MathF.Max(options.LineWidth, options.Width * 0.12f);
        var width = (float)options.Width;
        var height = (float)options.Height;
        var tipX = width * 0.5f;
        var tipY = margin;
        var baseY = height - margin;
        var halfBase = MathF.Min(width * 0.35f, (width * 0.5f) - margin);
        var span = MathF.Max(baseY - tipY, 1e-4f);

        RenderMarker(pixels, options, (px, py) =>
        {
            var t = (py - tipY) / span;
            return t is >= 0f and <= 1f && MathF.Abs(px - tipX) <= halfBase * t
                ? MarkerLayer.Primary
                : MarkerLayer.None;
        });
    }

    private static void DrawCircle(byte[] pixels, ProceduralTextureOptions options)
    {
        var cx = options.Width * 0.5f;
        var cy = options.Height * 0.5f;
        var radius = MathF.Min(options.Width, options.Height) * 0.42f;
        var innerRadius = MathF.Max(radius - (options.LineWidth * 2f), 0f);

        RenderMarker(pixels, options, (px, py) =>
        {
            var dx = px - cx;
            var dy = py - cy;
            var distance = MathF.Sqrt((dx * dx) + (dy * dy));

            if (distance > radius)
            {
                return MarkerLayer.None;
            }

            return distance >= innerRadius ? MarkerLayer.Accent : MarkerLayer.Primary;
        });
    }

    private static void DrawBoxMarker(byte[] pixels, ProceduralTextureOptions options)
    {
        var margin = MathF.Max(options.LineWidth, MathF.Round(MathF.Min(options.Width, options.Height) * 0.1f));
        var outerMinX = margin;
        var outerMinY = margin;
        var outerMaxX = options.Width - margin;
        var outerMaxY = options.Height - margin;
        var innerMinX = outerMinX + options.LineWidth;
        var innerMinY = outerMinY + options.LineWidth;
        var innerMaxX = outerMaxX - options.LineWidth;
        var innerMaxY = outerMaxY - options.LineWidth;

        RenderMarker(pixels, options, (px, py) =>
        {
            var insideOuter = px >= outerMinX && px < outerMaxX && py >= outerMinY && py < outerMaxY;
            var insideInner = px >= innerMinX && px < innerMaxX && py >= innerMinY && py < innerMaxY;
            return insideOuter && !insideInner ? MarkerLayer.Primary : MarkerLayer.None;
        });
    }

    /// <summary>
    /// Rasterizes a marker shape with a 4x4 subpixel coverage grid so diagonal/curved silhouettes
    /// get smooth anti-aliased alpha instead of binary stair-steps.
    /// </summary>
    private static void RenderMarker(
        byte[] pixels,
        ProceduralTextureOptions options,
        Func<float, float, MarkerLayer> classify)
    {
        const int samples = MarkerSupersample;
        const float sampleStep = 1f / samples;
        const float invSamples = 1f / (samples * samples);

        for (var y = 0; y < options.Height; y++)
        {
            for (var x = 0; x < options.Width; x++)
            {
                var primary = 0;
                var accent = 0;

                for (var sy = 0; sy < samples; sy++)
                {
                    var py = y + ((sy + 0.5f) * sampleStep);
                    for (var sx = 0; sx < samples; sx++)
                    {
                        var px = x + ((sx + 0.5f) * sampleStep);
                        switch (classify(px, py))
                        {
                            case MarkerLayer.Primary:
                                primary++;
                                break;
                            case MarkerLayer.Accent:
                                accent++;
                                break;
                        }
                    }
                }

                var active = primary + accent;
                if (active == 0)
                {
                    WritePixel(pixels, options.Width, x, y, Color.Transparent);
                    continue;
                }

                var coverage = active * invSamples;
                Color source;
                if (accent == 0)
                {
                    source = options.PrimaryColor;
                }
                else if (primary == 0)
                {
                    source = options.AccentColor;
                }
                else
                {
                    var invActive = 1f / active;
                    var tp = primary * invActive;
                    var ta = accent * invActive;
                    var p = options.PrimaryColor;
                    var a = options.AccentColor;
                    source = new Color(
                        (p.R * tp) + (a.R * ta),
                        (p.G * tp) + (a.G * ta),
                        (p.B * tp) + (a.B * ta),
                        (p.A * tp) + (a.A * ta));
                }

                WritePixel(pixels, options.Width, x, y, new Color(source.R, source.G, source.B, source.A * coverage));
            }
        }
    }

    private static float Hash01(int x, int y, int seed)
    {
        unchecked
        {
            var h = (uint)((x * 374761393) + (y * 668265263) + (seed * 1442695041));
            h = (h ^ (h >> 13)) * 1274126177u;
            h ^= h >> 16;
            return (h & 0xFFFFFFu) / 16777215f;
        }
    }

    private static float Smooth(float t) => t * t * (3f - (2f * t));

    private static Color Lerp(Color a, Color b, float t) => new(
        a.R + ((b.R - a.R) * t),
        a.G + ((b.G - a.G) * t),
        a.B + ((b.B - a.B) * t),
        a.A + ((b.A - a.A) * t));

    private static void WritePixel(byte[] pixels, int width, int x, int y, Color color)
    {
        var index = ((y * width) + x) * 4;
        pixels[index] = ToByte(color.R);
        pixels[index + 1] = ToByte(color.G);
        pixels[index + 2] = ToByte(color.B);
        pixels[index + 3] = ToByte(color.A);
    }

    private static byte ToByte(float component) =>
        (byte)Math.Clamp((int)MathF.Round(component * 255f), 0, 255);
}

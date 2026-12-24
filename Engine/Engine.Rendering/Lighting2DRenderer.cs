using System.Numerics;
using Engine.Graphics;
using Engine.Mathematics;
using Engine.Scene;
using SceneType = Engine.Scene.Scene;

namespace Engine.Rendering;

/// <summary>
/// 2D lighting compositor: bakes a low-resolution ambient + point-light lightmap for the camera's
/// visible world bounds on the CPU (with hard shadows from <see cref="BoxOccluder2D"/> and
/// <see cref="PolygonOccluder2D"/> occluders), uploads it as a texture and draws a world-space
/// quad with <see cref="BlendMode.Multiply"/> over sprites. Culls lights outside the camera bounds
/// and occluders that intersect neither the camera bounds nor any visible shadow-casting light's
/// radius AABB, restricts each light's pixel loop to its AABB and culls occluders per light.
/// Single-threaded, context-thread only; call inside an active <see cref="Renderer2D"/> world pass
/// after sprites are drawn. The composite resets blend mode to <see cref="BlendMode.Alpha"/> before
/// returning.
/// </summary>
public sealed class Lighting2DRenderer : IDisposable
{
    /// <summary>Default maximum lightmap texture dimension in pixels.</summary>
    public const int DefaultMaxLightmapDimension = 256;

    /// <summary>Hard upper bound for <c>maxLightmapDimension</c>.</summary>
    public const int MaxAllowedLightmapDimension = 1024;

    private readonly IGraphicsDevice _device;
    private readonly int _maxLightmapDimension;
    private readonly List<LightData> _lights = [];
    private readonly List<OccluderData> _occluders = [];
    private readonly List<Vector2> _occluderPoints = [];
    private readonly Vector2[] _boxPoints = new Vector2[4];
    private readonly List<int> _candidateOccluders = [];

    private ITexture? _texture;
    private byte[] _pixels = [];
    private float[] _accumulator = [];
    private int _lightmapWidth;
    private int _lightmapHeight;
    private Color _ambientColor = Color.FromBytes(22, 28, 52);
    private bool _disposed;

    /// <summary>Creates a 2D lighting renderer bound to an initialized graphics device.</summary>
    /// <param name="device">Initialized graphics device (context current).</param>
    /// <param name="maxLightmapDimension">Maximum lightmap texture dimension in pixels (1–1024, default 256).</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="device"/> is null.</exception>
    /// <exception cref="InvalidOperationException">Thrown when the device is not initialized.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the dimension is out of range.</exception>
    public Lighting2DRenderer(IGraphicsDevice device, int maxLightmapDimension = DefaultMaxLightmapDimension)
    {
        ArgumentNullException.ThrowIfNull(device);

        if (!device.IsInitialized)
        {
            throw new InvalidOperationException(
                "The graphics device must be initialized before creating a Lighting2DRenderer.");
        }

        if (maxLightmapDimension is < 1 or > MaxAllowedLightmapDimension)
        {
            throw new ArgumentOutOfRangeException(
                nameof(maxLightmapDimension),
                maxLightmapDimension,
                $"Max lightmap dimension must be between 1 and {MaxAllowedLightmapDimension}.");
        }

        _device = device;
        _maxLightmapDimension = maxLightmapDimension;
    }

    /// <summary>Gets the configured maximum lightmap dimension in pixels.</summary>
    public int MaxLightmapDimension => _maxLightmapDimension;

    /// <summary>Gets or sets the ambient RGB light color multiplied into unlit areas. Defaults to dark navy.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when a component is not finite or negative.</exception>
    public Color AmbientColor
    {
        get => _ambientColor;
        set
        {
            if (!float.IsFinite(value.R) || !float.IsFinite(value.G) || !float.IsFinite(value.B) ||
                value.R < 0f || value.G < 0f || value.B < 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, "Ambient color components must be finite and non-negative.");
            }

            _ambientColor = value;
        }
    }

    /// <summary>Gets diagnostics from the most recent <see cref="Render"/> call.</summary>
    public Lighting2DStats Stats { get; private set; }

    /// <summary>
    /// Bakes the lightmap for the camera's visible world bounds and composites it over the active 2D
    /// world pass with multiply blending (then restores alpha blending).
    /// </summary>
    /// <param name="renderer">Renderer inside an active world pass (after scene sprites are queued).</param>
    /// <param name="scene">Scene containing <see cref="PointLight2D"/>, <see cref="BoxOccluder2D"/> and <see cref="PolygonOccluder2D"/> entities.</param>
    /// <param name="camera">Camera defining visible world bounds.</param>
    /// <param name="aspectRatio">Viewport width divided by height (finite and positive).</param>
    /// <exception cref="ObjectDisposedException">Thrown when this renderer has been disposed.</exception>
    /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
    /// <exception cref="InvalidOperationException">Thrown when the renderer is not inside a world pass.</exception>
    public void Render(Renderer2D renderer, SceneType scene, Camera2D camera, float aspectRatio)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(renderer);
        ArgumentNullException.ThrowIfNull(scene);
        ArgumentNullException.ThrowIfNull(camera);

        if (!renderer.IsDrawing)
        {
            throw new InvalidOperationException("Lighting2DRenderer.Render must be called inside an active Renderer2D pass.");
        }

        var bounds = camera.GetVisibleWorldBounds(aspectRatio);
        EnsureLightmapSize(aspectRatio);

        _lights.Clear();
        _occluders.Clear();
        _occluderPoints.Clear();
        var culledLights = 0;
        var culledOccluders = 0;

        var entities = scene.Entities;

        // Pass 1: collect lights that intersect the visible world bounds (offscreen culled).
        for (var entityIndex = 0; entityIndex < entities.Count; entityIndex++)
        {
            var entity = entities[entityIndex];

            if (entity.IsDestroyed)
            {
                continue;
            }

            var light = entity.GetComponent<PointLight2D>();

            if (light is not null && light.Enabled && light.Intensity > 0f)
            {
                var worldPosition = Vector3.Transform(Vector3.Zero, entity.Transform.WorldMatrix);
                var center = new Vector2(worldPosition.X, worldPosition.Y);
                var radius = light.Radius;

                if (center.X + radius < bounds.MinX || center.X - radius > bounds.MaxX ||
                    center.Y + radius < bounds.MinY || center.Y - radius > bounds.MaxY)
                {
                    culledLights++;
                }
                else
                {
                    _lights.Add(new LightData(center, radius, light.Color, light.Intensity, light.CastShadows));
                }
            }
        }

        // Pass 2: collect occluders relevant to the visible bounds or any visible shadow-casting
        // light. An occluder outside the camera can still shadow visible pixels lit by an offscreen
        // light whose radius overlaps the view.
        for (var entityIndex = 0; entityIndex < entities.Count; entityIndex++)
        {
            var entity = entities[entityIndex];

            if (entity.IsDestroyed)
            {
                continue;
            }

            var boxOccluder = entity.GetComponent<BoxOccluder2D>();

            if (boxOccluder is not null)
            {
                var halfX = boxOccluder.Size.X * 0.5f;
                var halfY = boxOccluder.Size.Y * 0.5f;
                var offset = boxOccluder.Offset;
                _boxPoints[0] = new Vector2(offset.X - halfX, offset.Y - halfY);
                _boxPoints[1] = new Vector2(offset.X + halfX, offset.Y - halfY);
                _boxPoints[2] = new Vector2(offset.X + halfX, offset.Y + halfY);
                _boxPoints[3] = new Vector2(offset.X - halfX, offset.Y + halfY);
                AppendOccluder(entity, _boxPoints, bounds, ref culledOccluders);
            }

            var polygonOccluder = entity.GetComponent<PolygonOccluder2D>();

            if (polygonOccluder is not null)
            {
                AppendOccluder(entity, polygonOccluder.LocalPointSpan, bounds, ref culledOccluders);
            }
        }

        var shadowRayTests = BakeLightmap(bounds);

        _texture!.UpdateRegion(0, 0, _lightmapWidth, _lightmapHeight, _pixels);

        renderer.SetBlendMode(BlendMode.Multiply);

        try
        {
            renderer.DrawSprite(
                Matrix4x4.CreateTranslation(bounds.MinX + (bounds.Size.X * 0.5f), bounds.MinY + (bounds.Size.Y * 0.5f), 0f),
                bounds.Size,
                _texture,
                Color.White);
        }
        finally
        {
            renderer.SetBlendMode(BlendMode.Alpha);
        }

        Stats = new Lighting2DStats(
            _lights.Count,
            culledLights,
            _occluders.Count,
            culledOccluders,
            shadowRayTests,
            _lightmapWidth,
            _lightmapHeight);
    }

    /// <summary>Gets a baked lightmap pixel for diagnostics/tests (row 0 is the top/world-max-Y row).</summary>
    /// <param name="x">Pixel X in [0, LightmapWidth).</param>
    /// <param name="y">Pixel Y in [0, LightmapHeight).</param>
    /// <returns>The baked RGB/A color.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when this renderer has been disposed.</exception>
    /// <exception cref="InvalidOperationException">Thrown before the first <see cref="Render"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when coordinates are out of bounds.</exception>
    public Color GetLightmapPixel(int x, int y)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (_lightmapWidth <= 0 || _lightmapHeight <= 0 || _pixels.Length == 0)
        {
            throw new InvalidOperationException("The lightmap has not been baked yet.");
        }

        if (x < 0 || x >= _lightmapWidth)
        {
            throw new ArgumentOutOfRangeException(nameof(x), x, "Pixel X is outside the lightmap.");
        }

        if (y < 0 || y >= _lightmapHeight)
        {
            throw new ArgumentOutOfRangeException(nameof(y), y, "Pixel Y is outside the lightmap.");
        }

        var index = ((y * _lightmapWidth) + x) * 4;
        return Color.FromBytes(_pixels[index], _pixels[index + 1], _pixels[index + 2], _pixels[index + 3]);
    }

    /// <summary>Releases the lightmap texture. Idempotent.</summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _texture?.Dispose();
        _texture = null;
        _pixels = [];
        _accumulator = [];
        _lights.Clear();
        _occluders.Clear();
        _occluderPoints.Clear();
        _candidateOccluders.Clear();
    }

    private void EnsureLightmapSize(float aspectRatio)
    {
        int width;
        int height;

        if (aspectRatio >= 1f)
        {
            width = _maxLightmapDimension;
            height = Math.Max(1, (int)MathF.Round(_maxLightmapDimension / aspectRatio));
        }
        else
        {
            height = _maxLightmapDimension;
            width = Math.Max(1, (int)MathF.Round(_maxLightmapDimension * aspectRatio));
        }

        if (_texture is not null && width == _lightmapWidth && height == _lightmapHeight)
        {
            return;
        }

        var pixelCount = checked(width * height);
        var pixels = new byte[pixelCount * 4];
        var accumulator = new float[pixelCount * 3];
        var texture = _device.CreateTexture(new TextureDescription
        {
            Width = width,
            Height = height,
            Pixels = pixels,
            Filter = TextureFilter.Linear,
            Wrap = TextureWrap.ClampToEdge,
        });

        _texture?.Dispose();
        _texture = texture;
        _lightmapWidth = width;
        _lightmapHeight = height;
        _pixels = pixels;
        _accumulator = accumulator;
    }

    private long BakeLightmap(WorldBounds2D bounds)
    {
        var ambientR = Math.Clamp(_ambientColor.R, 0f, 1f);
        var ambientG = Math.Clamp(_ambientColor.G, 0f, 1f);
        var ambientB = Math.Clamp(_ambientColor.B, 0f, 1f);
        var accumulator = _accumulator;

        for (var index = 0; index < accumulator.Length; index += 3)
        {
            accumulator[index] = ambientR;
            accumulator[index + 1] = ambientG;
            accumulator[index + 2] = ambientB;
        }

        var width = _lightmapWidth;
        var height = _lightmapHeight;
        var worldWidth = bounds.MaxX - bounds.MinX;
        var worldHeight = bounds.MaxY - bounds.MinY;
        long shadowRayTests = 0;

        for (var lightIndex = 0; lightIndex < _lights.Count; lightIndex++)
        {
            var light = _lights[lightIndex];
            var lightMinX = light.Position.X - light.Radius;
            var lightMaxX = light.Position.X + light.Radius;
            var lightMinY = light.Position.Y - light.Radius;
            var lightMaxY = light.Position.Y + light.Radius;

            var pxMin = Math.Clamp((int)MathF.Floor(((lightMinX - bounds.MinX) / worldWidth) * width), 0, width - 1);
            var pxMax = Math.Clamp((int)MathF.Ceiling(((lightMaxX - bounds.MinX) / worldWidth) * width), 0, width - 1);
            var pyMin = Math.Clamp((int)MathF.Floor(((bounds.MaxY - lightMaxY) / worldHeight) * height), 0, height - 1);
            var pyMax = Math.Clamp((int)MathF.Ceiling(((bounds.MaxY - lightMinY) / worldHeight) * height), 0, height - 1);

            _candidateOccluders.Clear();

            if (light.CastShadows)
            {
                for (var occluderIndex = 0; occluderIndex < _occluders.Count; occluderIndex++)
                {
                    var occluder = _occluders[occluderIndex];

                    if (occluder.MaxX < lightMinX || occluder.MinX > lightMaxX ||
                        occluder.MaxY < lightMinY || occluder.MinY > lightMaxY)
                    {
                        continue;
                    }

                    _candidateOccluders.Add(occluderIndex);
                }
            }

            var radiusSquared = light.Radius * light.Radius;
            var lightR = light.Color.R * light.Intensity;
            var lightG = light.Color.G * light.Intensity;
            var lightB = light.Color.B * light.Intensity;

            for (var py = pyMin; py <= pyMax; py++)
            {
                var worldY = bounds.MaxY - (((py + 0.5f) / height) * worldHeight);

                for (var px = pxMin; px <= pxMax; px++)
                {
                    var worldX = bounds.MinX + (((px + 0.5f) / width) * worldWidth);
                    var dx = worldX - light.Position.X;
                    var dy = worldY - light.Position.Y;
                    var distanceSquared = (dx * dx) + (dy * dy);

                    if (distanceSquared >= radiusSquared)
                    {
                        continue;
                    }

                    var distance = MathF.Sqrt(distanceSquared);
                    var t = 1f - (distance / light.Radius);
                    var falloff = t * t * (3f - (2f * t));

                    if (light.CastShadows && _candidateOccluders.Count > 0)
                    {
                        var pixel = new Vector2(worldX, worldY);
                        var blocked = false;

                        for (var candidateIndex = 0; candidateIndex < _candidateOccluders.Count; candidateIndex++)
                        {
                            var occluder = _occluders[_candidateOccluders[candidateIndex]];

                            if (!RayIntersectsAabb(light.Position, pixel, occluder.MinX, occluder.MinY, occluder.MaxX, occluder.MaxY))
                            {
                                continue;
                            }

                            for (var edgeIndex = 0; edgeIndex < occluder.PointCount; edgeIndex++)
                            {
                                var start = _occluderPoints[occluder.PointStart + edgeIndex];
                                var end = _occluderPoints[occluder.PointStart + ((edgeIndex + 1) % occluder.PointCount)];
                                shadowRayTests++;

                                if (SegmentsIntersect(light.Position, pixel, start, end))
                                {
                                    blocked = true;
                                    break;
                                }
                            }

                            if (blocked)
                            {
                                break;
                            }
                        }

                        if (blocked)
                        {
                            continue;
                        }
                    }

                    var accumulatorIndex = ((py * width) + px) * 3;
                    accumulator[accumulatorIndex] += lightR * falloff;
                    accumulator[accumulatorIndex + 1] += lightG * falloff;
                    accumulator[accumulatorIndex + 2] += lightB * falloff;
                }
            }
        }

        var pixels = _pixels;

        for (int accumulatorIndex = 0, pixelIndex = 0;
             accumulatorIndex < accumulator.Length;
             accumulatorIndex += 3, pixelIndex += 4)
        {
            pixels[pixelIndex] = ToByte(accumulator[accumulatorIndex]);
            pixels[pixelIndex + 1] = ToByte(accumulator[accumulatorIndex + 1]);
            pixels[pixelIndex + 2] = ToByte(accumulator[accumulatorIndex + 2]);
            pixels[pixelIndex + 3] = 255;
        }

        return shadowRayTests;
    }

    private static byte ToByte(float value)
    {
        if (float.IsNaN(value) || value <= 0f)
        {
            return 0;
        }

        if (value >= 1f)
        {
            return 255;
        }

        return (byte)MathF.Round(value * 255f);
    }

    private void AppendOccluder(
        Entity entity,
        ReadOnlySpan<Vector2> localPoints,
        WorldBounds2D bounds,
        ref int culledOccluders)
    {
        var matrix = entity.Transform.WorldMatrix;
        var start = _occluderPoints.Count;
        var minX = float.PositiveInfinity;
        var minY = float.PositiveInfinity;
        var maxX = float.NegativeInfinity;
        var maxY = float.NegativeInfinity;

        for (var index = 0; index < localPoints.Length; index++)
        {
            var world = TransformCorner(localPoints[index], matrix);
            _occluderPoints.Add(world);
            minX = MathF.Min(minX, world.X);
            minY = MathF.Min(minY, world.Y);
            maxX = MathF.Max(maxX, world.X);
            maxY = MathF.Max(maxY, world.Y);
        }

        if (!IsOccluderRelevant(minX, minY, maxX, maxY, bounds))
        {
            culledOccluders++;
            _occluderPoints.RemoveRange(start, localPoints.Length);
            return;
        }

        _occluders.Add(new OccluderData(start, localPoints.Length, minX, minY, maxX, maxY));
    }

    private bool IsOccluderRelevant(float minX, float minY, float maxX, float maxY, WorldBounds2D bounds)
    {
        if (!(maxX < bounds.MinX || minX > bounds.MaxX || maxY < bounds.MinY || minY > bounds.MaxY))
        {
            return true;
        }

        for (var index = 0; index < _lights.Count; index++)
        {
            var light = _lights[index];

            if (!light.CastShadows)
            {
                continue;
            }

            var lightMinX = light.Position.X - light.Radius;
            var lightMaxX = light.Position.X + light.Radius;
            var lightMinY = light.Position.Y - light.Radius;
            var lightMaxY = light.Position.Y + light.Radius;

            if (!(maxX < lightMinX || minX > lightMaxX || maxY < lightMinY || minY > lightMaxY))
            {
                return true;
            }
        }

        return false;
    }

    private static Vector2 TransformCorner(Vector2 local, in Matrix4x4 matrix)
    {
        var world = Vector3.Transform(new Vector3(local.X, local.Y, 0f), matrix);
        return new Vector2(world.X, world.Y);
    }

    private static bool RayIntersectsAabb(Vector2 origin, Vector2 target, float minX, float minY, float maxX, float maxY)
    {
        var direction = target - origin;
        var tMin = 0f;
        var tMax = 1f;
        return ClipAxis(origin.X, direction.X, minX, maxX, ref tMin, ref tMax) &&
               ClipAxis(origin.Y, direction.Y, minY, maxY, ref tMin, ref tMax);
    }

    private static bool ClipAxis(float origin, float direction, float min, float max, ref float tMin, ref float tMax)
    {
        if (MathF.Abs(direction) < 1e-8f)
        {
            return origin >= min && origin <= max;
        }

        var inverse = 1f / direction;
        var t1 = (min - origin) * inverse;
        var t2 = (max - origin) * inverse;

        if (t1 > t2)
        {
            (t1, t2) = (t2, t1);
        }

        tMin = MathF.Max(tMin, t1);
        tMax = MathF.Min(tMax, t2);
        return tMin <= tMax;
    }

    private static bool SegmentsIntersect(Vector2 a, Vector2 b, Vector2 c, Vector2 d)
    {
        var ab = b - a;
        var cd = d - c;
        var denominator = (ab.X * cd.Y) - (ab.Y * cd.X);

        if (MathF.Abs(denominator) < 1e-8f)
        {
            return false;
        }

        var ac = c - a;
        var t = ((ac.X * cd.Y) - (ac.Y * cd.X)) / denominator;

        if (t is < 0f or > 1f)
        {
            return false;
        }

        var u = ((ac.X * ab.Y) - (ac.Y * ab.X)) / denominator;
        return u is >= 0f and <= 1f;
    }

    private readonly record struct LightData(
        Vector2 Position,
        float Radius,
        Color Color,
        float Intensity,
        bool CastShadows);

    private readonly record struct OccluderData(
        int PointStart,
        int PointCount,
        float MinX,
        float MinY,
        float MaxX,
        float MaxY);
}
